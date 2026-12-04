using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SoleipharmaInstaller
{
    internal static class Program
    {
        private const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SoleipharmaWin";

        [STAThread]
        static void Main(string[] args)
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
                "¿Desea instalar Soleipharma en este equipo y ejecutar la configuración inicial (sucursal, moneda y base de datos)?",
                "Instalador de Soleipharma",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes)
                return;

            try
            {
                foreach (var p in Process.GetProcessesByName("SoleipharmaWin"))
                {
                    try { p.Kill(); p.WaitForExit(2000); } catch { }
                }

                string installDir = GetInstallDirectory();
                Directory.CreateDirectory(installDir);

                var asm = Assembly.GetExecutingAssembly();
                using Stream? zipStream = asm.GetManifestResourceStream("SoleipharmaInstaller.app_payload.zip");
                if (zipStream == null)
                {
                    MessageBox.Show("No se encontró el paquete interno de instalación.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Read))
                {
                    foreach (var entry in archive.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name)) continue;
                        string destPath = Path.Combine(installDir, entry.FullName);
                        string? destDir = Path.GetDirectoryName(destPath);
                        if (!string.IsNullOrEmpty(destDir))
                            Directory.CreateDirectory(destDir);
                        entry.ExtractToFile(destPath, overwrite: true);
                    }
                }

                string exePath = Path.Combine(installDir, "SoleipharmaWin.exe");
                if (!File.Exists(exePath))
                {
                    MessageBox.Show("No se pudo extraer SoleipharmaWin.exe.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                // Copiar este mismo ejecutable como desinstalador dedicado
                string uninstallerPath = Path.Combine(installDir, "Desinstalar_Soleipharma.exe");
                string? selfPath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(selfPath) && File.Exists(selfPath) &&
                    !selfPath.Equals(uninstallerPath, StringComparison.OrdinalIgnoreCase))
                {
                    try { File.Copy(selfPath, uninstallerPath, overwrite: true); } catch { }
                }

                // Registrar en Panel de Control / Configuración de Aplicaciones de Windows
                RegisterWindowsUninstaller(installDir, exePath, uninstallerPath);

                // Crear accesos directos con WScript.Shell
                CreateShortcuts(exePath, uninstallerPath, installDir);

                // Lanzar el asistente de configuración inicial (--setup)
                Process.Start(new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = "--setup",
                    WorkingDirectory = installDir,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error durante la instalación:\n" + ex.Message, "Error de Instalación", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string GetInstallDirectory() =>
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs",
                "Soleipharma");

        private static void RegisterWindowsUninstaller(string installDir, string exePath, string uninstallerPath)
        {
            try
            {
                string cmdTarget = File.Exists(uninstallerPath) ? uninstallerPath : exePath;
                long totalBytes = Directory.GetFiles(installDir, "*", SearchOption.AllDirectories)
                    .Sum(f => new FileInfo(f).Length);
                int sizeKb = (int)Math.Max(1, totalBytes / 1024);

                var ver = Assembly.GetExecutingAssembly().GetName().Version;
                string verStr = ver != null ? $"{ver.Major}.{ver.Minor}.{Math.Max(0, ver.Build)}" : "1.1.10";

                using var key = Registry.CurrentUser.CreateSubKey(UninstallRegPath);
                if (key == null) return;

                key.SetValue("DisplayName", "Soleipharma - Trastienda e Inventario", RegistryValueKind.String);
                key.SetValue("DisplayVersion", verStr, RegistryValueKind.String);
                key.SetValue("Publisher", "Soleipharma", RegistryValueKind.String);
                key.SetValue("InstallLocation", installDir, RegistryValueKind.String);
                key.SetValue("DisplayIcon", exePath, RegistryValueKind.String);
                key.SetValue("UninstallString", $"\"{cmdTarget}\" --uninstall", RegistryValueKind.String);
                key.SetValue("QuietUninstallString", $"\"{cmdTarget}\" --uninstall --quiet", RegistryValueKind.String);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("EstimatedSize", sizeKb, RegistryValueKind.DWord);
            }
            catch
            {
                // Si falla el registro, la app igualmente funciona
            }
        }

        private static void RunUninstall(bool quiet)
        {
            if (!quiet)
            {
                var confirm = MessageBox.Show(
                    "¿Está seguro que desea desinstalar Soleipharma de este equipo?\n\n" +
                    "Se eliminarán los archivos del programa, accesos directos y la entrada en Aplicaciones de Windows.",
                    "Desinstalar Soleipharma",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (confirm != DialogResult.Yes)
                    return;
            }

            string configDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SoleipharmaWin");

            bool removeConfig = false;
            if (!quiet && Directory.Exists(configDir))
            {
                var cfgConfirm = MessageBox.Show(
                    "¿Desea eliminar también la configuración local (conexión MySQL, sucursal y moneda)?\n\n" +
                    "Seleccione 'No' si planea reinstalar conservando sus ajustes.",
                    "Configuración Local",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2);
                removeConfig = (cfgConfirm == DialogResult.Yes);
            }

            try
            {
                foreach (var p in Process.GetProcessesByName("SoleipharmaWin"))
                {
                    try { p.Kill(); p.WaitForExit(2000); } catch { }
                }

                string desktopLnk = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    "Soleipharma.lnk");
                if (File.Exists(desktopLnk)) File.Delete(desktopLnk);

                string startMenuDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                    "Programs",
                    "Soleipharma");
                if (Directory.Exists(startMenuDir))
                    Directory.Delete(startMenuDir, recursive: true);

                try
                {
                    Registry.CurrentUser.DeleteSubKeyTree(UninstallRegPath, throwOnMissingSubKey: false);
                }
                catch { }

                if (removeConfig && Directory.Exists(configDir))
                {
                    try { Directory.Delete(configDir, recursive: true); } catch { }
                }

                string installDir = GetInstallDirectory();
                if (Directory.Exists(installDir))
                {
                    foreach (var file in Directory.GetFiles(installDir, "*", SearchOption.AllDirectories))
                    {
                        try { File.Delete(file); } catch { }
                    }

                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = $"/c ping 127.0.0.1 -n 3 > nul & rd /s /q \"{installDir}\"",
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        WindowStyle = ProcessWindowStyle.Hidden
                    });
                }

                if (!quiet)
                {
                    MessageBox.Show(
                        "Soleipharma ha sido desinstalado correctamente de este equipo.",
                        "Desinstalación Completa",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                if (!quiet)
                {
                    MessageBox.Show(
                        "Error durante la desinstalación:\n" + ex.Message,
                        "Error al Desinstalar",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            }
        }

        private static void CreateShortcuts(string exePath, string uninstallerPath, string installDir)
        {
            try
            {
                Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                dynamic shell = Activator.CreateInstance(shellType)!;

                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string startMenu = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                    "Programs",
                    "Soleipharma");
                Directory.CreateDirectory(startMenu);

                dynamic lnk1 = shell.CreateShortcut(Path.Combine(desktop, "Soleipharma.lnk"));
                lnk1.TargetPath = exePath;
                lnk1.WorkingDirectory = installDir;
                lnk1.Description = "Soleipharma - Trastienda e Inventario";
                lnk1.Save();

                dynamic lnk2 = shell.CreateShortcut(Path.Combine(startMenu, "Soleipharma.lnk"));
                lnk2.TargetPath = exePath;
                lnk2.WorkingDirectory = installDir;
                lnk2.Description = "Soleipharma - Trastienda e Inventario";
                lnk2.Save();

                if (File.Exists(uninstallerPath))
                {
                    dynamic lnkUninst = shell.CreateShortcut(Path.Combine(startMenu, "Desinstalar Soleipharma.lnk"));
                    lnkUninst.TargetPath = uninstallerPath;
                    lnkUninst.Arguments = "--uninstall";
                    lnkUninst.WorkingDirectory = installDir;
                    lnkUninst.IconLocation = exePath;
                    lnkUninst.Description = "Desinstalar Soleipharma de este equipo";
                    lnkUninst.Save();
                }
            }
            catch
            {
                // Si falla creación de acceso directo, continuar con la apertura
            }
        }
    }
}
