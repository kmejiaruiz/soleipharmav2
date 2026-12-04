using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace SoleipharmaInstaller
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();

            var confirm = MessageBox.Show(
                "¿Desea instalar Soleipharma en este equipo y ejecutar la configuración inicial (sucursal, moneda y base de datos)?",
                "Instalador de Soleipharma",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes)
                return;

            try
            {
                // Cerrar instancias previas si existen
                foreach (var p in Process.GetProcessesByName("SoleipharmaWin"))
                {
                    try { p.Kill(); p.WaitForExit(2000); } catch { }
                }

                string installDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs",
                    "Soleipharma");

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

                // Crear accesos directos con WScript.Shell
                CreateShortcuts(exePath, installDir);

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

        private static void CreateShortcuts(string exePath, string installDir)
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
            }
            catch
            {
                // Si falla creación de acceso directo, continuar con la apertura
            }
        }
    }
}
