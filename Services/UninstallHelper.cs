
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;
using SoleipharmaWin.Database;

namespace SoleipharmaWin.Services
{
    public static class UninstallHelper
    {
        private const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SoleipharmaWin";

        public static void EnsureWindowsUninstallEntry()
        {
            try
            {
                string baseDir = AppContext.BaseDirectory.TrimEnd('\\', '/');
                // No ensuciar el registro de Windows si se está ejecutando desde carpetas de compilación
                if (baseDir.Contains(@"\bin\Debug", StringComparison.OrdinalIgnoreCase) ||
                    baseDir.Contains(@"\bin\Release", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                string exePath = Path.Combine(baseDir, "SoleipharmaWin.exe");
                if (!File.Exists(exePath)) return;

                string dedicatedUninstaller = Path.Combine(baseDir, "Desinstalar_Soleipharma.exe");
                string uninstallCmd = File.Exists(dedicatedUninstaller)
                    ? $"\"{dedicatedUninstaller}\" --uninstall"
                    : $"\"{exePath}\" --uninstall";
                string quietCmd = File.Exists(dedicatedUninstaller)
                    ? $"\"{dedicatedUninstaller}\" --uninstall --quiet"
                    : $"\"{exePath}\" --uninstall --quiet";

                string brandName = string.IsNullOrWhiteSpace(AppConfig.Current.BusinessName)
                    ? "Soleipharma"
                    : AppConfig.Current.BusinessName.Trim();

                var ver = Assembly.GetExecutingAssembly().GetName().Version;
                string verStr = ver != null ? $"{ver.Major}.{ver.Minor}.{Math.Max(0, ver.Build)}" : "1.0.0";

                long totalBytes = Directory.GetFiles(baseDir, "*", SearchOption.AllDirectories)
                    .Sum(f => new FileInfo(f).Length);
                int sizeKb = (int)Math.Max(1, totalBytes / 1024);

                using var key = Registry.CurrentUser.CreateSubKey(UninstallRegPath);
                if (key == null) return;

                key.SetValue("DisplayName", $"{brandName} - Trastienda e Inventario", RegistryValueKind.String);
                key.SetValue("DisplayVersion", verStr, RegistryValueKind.String);
                key.SetValue("Publisher", brandName, RegistryValueKind.String);
                key.SetValue("InstallLocation", baseDir, RegistryValueKind.String);
                key.SetValue("DisplayIcon", exePath, RegistryValueKind.String);
                key.SetValue("UninstallString", uninstallCmd, RegistryValueKind.String);
                key.SetValue("QuietUninstallString", quietCmd, RegistryValueKind.String);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("EstimatedSize", sizeKb, RegistryValueKind.DWord);
            }
            catch
            {
                // Ignorar si no hay permisos de registro
            }
        }

        public static void RunUninstall(bool quiet = false)
        {
            string brandName = string.IsNullOrWhiteSpace(AppConfig.Current.BusinessName)
                ? "Soleipharma"
                : AppConfig.Current.BusinessName.Trim();

            if (!quiet)
            {
                var confirm = MessageBox.Show(
                    $"¿Está seguro que desea desinstalar {brandName} de este equipo?\n\n" +
                    "Se eliminarán los archivos del programa, accesos directos y el registro en Windows.",
                    $"Desinstalar {brandName}",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (confirm != DialogResult.Yes)
                    return;
            }

            bool removeConfig = false;
            if (!quiet && Directory.Exists(AppConfig.ConfigDirectory))
            {
                var cfgConfirm = MessageBox.Show(
                    "¿Desea eliminar también la configuración local (conexión MySQL, sucursal y moneda)?\n\n" +
                    "Seleccione 'No' si planea reinstalar la aplicación conservando sus ajustes.",
                    $"Configuración Local - {brandName}",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2);
                removeConfig = (cfgConfirm == DialogResult.Yes);
            }

            try
            {
                int currentPid = Environment.ProcessId;
                foreach (var p in Process.GetProcessesByName("SoleipharmaWin"))
                {
                    if (p.Id == currentPid) continue;
                    try { p.Kill(); p.WaitForExit(2000); } catch { }
                }

                // Eliminar accesos directos
                try
                {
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
                }
                catch { }

                // Eliminar entrada de Windows Uninstall
                try
                {
                    Registry.CurrentUser.DeleteSubKeyTree(UninstallRegPath, throwOnMissingSubKey: false);
                }
                catch { }

                if (removeConfig && Directory.Exists(AppConfig.ConfigDirectory))
                {
                    try { Directory.Delete(AppConfig.ConfigDirectory, recursive: true); } catch { }
                }

                string installDir = AppContext.BaseDirectory.TrimEnd('\\', '/');
                if (Directory.Exists(installDir))
                {
                    // Borrar primero archivos que no estén bloqueados por este proceso
                    foreach (var file in Directory.GetFiles(installDir, "*", SearchOption.AllDirectories))
                    {
                        try { File.Delete(file); } catch { }
                    }

                    // Programar eliminación completa del directorio tras cerrar el proceso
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
                        $"{brandName} ha sido desinstalado correctamente de este equipo.",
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
                        $"Ocurrió un problema durante la desinstalación:\n{ex.Message}",
                        "Error al Desinstalar",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            }
        }
    }
}
