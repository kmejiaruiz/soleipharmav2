using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SoleipharmaPosInstaller
{
    internal static class Program
    {
        private const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SoleipharmaPOS";

        [STAThread]
        private static void Main(string[] args)
        {
            ApplicationConfiguration.Initialize();

            string currentExeName = Path.GetFileName(Environment.ProcessPath ?? string.Empty);
            bool isUninstallMode =
                args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase)) ||
                currentExeName.StartsWith("Desinstalar", StringComparison.OrdinalIgnoreCase);

            if (isUninstallMode)
            {
                bool quiet = args.Any(a => a.Equals("--quiet", StringComparison.OrdinalIgnoreCase));
                RunUninstall(quiet);
                return;
            }

            var confirm = MessageBox.Show(
                "¿Desea instalar Soleipharma POS (Punto de Venta) en este equipo y ejecutar la configuración inicial (base de datos y sucursal fija)?",
                "Instalador de Soleipharma POS",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes)
                return;

            try
            {
                foreach (var p in Process.GetProcessesByName("SoleipharmaPOS"))
                {
                    try { p.Kill(); p.WaitForExit(2000); } catch { }
                }

                string installDir = GetInstallDirectory();
                Directory.CreateDirectory(installDir);

                var asm = Assembly.GetExecutingAssembly();
                using Stream? zipStream = asm.GetManifestResourceStream("SoleipharmaPosInstaller.pos_payload.zip");
                if (zipStream == null)
                {
                    MessageBox.Show("No se encontró el paquete interno del POS en el instalador.", "Error",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                string tempZip = Path.Combine(Path.GetTempPath(), $"soleipharmapos_install_{Guid.NewGuid():N}.zip");
                using (var fs = File.Create(tempZip))
                    zipStream.CopyTo(fs);

                ZipFile.ExtractToDirectory(tempZip, installDir, overwriteFiles: true);
                try { File.Delete(tempZip); } catch { }

                string exePath = Path.Combine(installDir, "SoleipharmaPOS.exe");
                if (!File.Exists(exePath))
                {
                    MessageBox.Show($"No se encontró SoleipharmaPOS.exe en:\n{installDir}", "Error de Instalación",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                string uninstallerPath = Path.Combine(installDir, "Desinstalar_SoleipharmaPOS.exe");
                string? currentInstallerPath = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(currentInstallerPath) && File.Exists(currentInstallerPath))
                {
                    try { File.Copy(currentInstallerPath, uninstallerPath, true); } catch { }
                }

                CreateShortcut(
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Soleipharma POS.lnk"),
                    exePath, installDir, "Punto de Venta Soleipharma POS");

                string startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Soleipharma POS");
                Directory.CreateDirectory(startMenuDir);
                CreateShortcut(Path.Combine(startMenuDir, "Soleipharma POS.lnk"), exePath, installDir, "Punto de Venta Soleipharma POS");
                if (File.Exists(uninstallerPath))
                    CreateShortcut(Path.Combine(startMenuDir, "Desinstalar Soleipharma POS.lnk"), uninstallerPath, installDir, "Desinstalar Soleipharma POS", "--uninstall");

                RegisterUninstallEntry(installDir, exePath, uninstallerPath);

                MessageBox.Show(
                    $"Soleipharma POS se instaló correctamente en:\n{installDir}\n\nSe iniciará ahora para vincular la sucursal de esta caja.",
                    "Instalación Completada",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                Process.Start(new ProcessStartInfo
                {
                    FileName = exePath,
                    WorkingDirectory = installDir,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error durante la instalación de Soleipharma POS:\n{ex.Message}",
                    "Error de Instalación", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string GetInstallDirectory()
            => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SoleipharmaPOS");

        private static void CreateShortcut(string lnkPath, string targetPath, string workingDir, string description, string? arguments = null)
        {
            try
            {
                var shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                dynamic shell = Activator.CreateInstance(shellType)!;
                dynamic shortcut = shell.CreateShortcut(lnkPath);
                shortcut.TargetPath = targetPath;
                shortcut.WorkingDirectory = workingDir;
                shortcut.Description = description;
                if (!string.IsNullOrWhiteSpace(arguments))
                    shortcut.Arguments = arguments;
                shortcut.IconLocation = $"{targetPath},0";
                shortcut.Save();
            }
            catch { }
        }

        private static void RegisterUninstallEntry(string installDir, string exePath, string uninstallerPath)
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(UninstallRegPath);
                if (key == null) return;
                key.SetValue("DisplayName", "Soleipharma POS — Punto de Venta");
                key.SetValue("DisplayVersion", "1.0.0");
                key.SetValue("Publisher", "Soleipharma");
                key.SetValue("InstallLocation", installDir);
                key.SetValue("DisplayIcon", exePath);
                key.SetValue("UninstallString", $"\"{uninstallerPath}\" --uninstall");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
            catch { }
        }

        private static void RunUninstall(bool quiet)
        {
            if (!quiet)
            {
                var res = MessageBox.Show(
                    "¿Está seguro que desea desinstalar Soleipharma POS de este equipo?",
                    "Desinstalar Soleipharma POS",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (res != DialogResult.Yes) return;
            }

            foreach (var p in Process.GetProcessesByName("SoleipharmaPOS"))
            {
                try { p.Kill(); p.WaitForExit(2000); } catch { }
            }

            string installDir = GetInstallDirectory();
            try
            {
                string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Soleipharma POS.lnk");
                if (File.Exists(desktopLnk)) File.Delete(desktopLnk);

                string startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Soleipharma POS");
                if (Directory.Exists(startMenuDir)) Directory.Delete(startMenuDir, true);

                Registry.CurrentUser.DeleteSubKeyTree(UninstallRegPath, false);
            }
            catch { }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c timeout /t 2 /nobreak >nul & rmdir /s /q \"{installDir}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
            }
            catch { }

            if (!quiet)
            {
                MessageBox.Show("Soleipharma POS fue desinstalado correctamente.", "Desinstalación Completada",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }
}
