using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using SoleipharmaWin.Forms;
using SoleipharmaWin.Services;

namespace SoleipharmaWin;

static class Program
{
    /// <summary>
    ///  Punto de entrada principal para la aplicación.
    /// </summary>
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Database.AppConfig.Load();

        if (args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase)))
        {
            bool quiet = args.Any(a => a.Equals("--quiet", StringComparison.OrdinalIgnoreCase));
            UninstallHelper.RunUninstall(quiet);
            return;
        }

        UninstallHelper.EnsureWindowsUninstallEntry();

        using var instanceMutex = new Mutex(true, "SoleipharmaWin_SingleInstance_Mutex", out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show(
                "Ya existe una instancia del sistema en ejecución.\nNo es posible abrir otra ventana de inicio de sesión.",
                "Instancia Activa - Soleipharma",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        // Capturar excepciones no controladas para evitar cierres silenciosos
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (s, e) =>
        {
            if (Database.DbConfig.IsConnectionException(e.Exception))
            {
                MessageBox.Show(
                    Database.DbConfig.ConnectionErrorMessage,
                    "Conexión a Base de Datos",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            MessageBox.Show(
                $"Error inesperado:\n\n{e.Exception.Message}\n\n{e.Exception.StackTrace}",
                "Error - Soleipharma",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        };
        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
        {
            if (e.ExceptionObject is Exception ex)
            {
                MessageBox.Show(
                    $"Error crítico:\n\n{ex.Message}\n\n{ex.StackTrace}",
                    "Error Crítico - Soleipharma",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        };

        try
        {
            bool forceSetup = args.Any(a => a.Equals("--setup", StringComparison.OrdinalIgnoreCase));
            if (forceSetup || !Database.AppConfig.Current.IsConfigured)
            {
                using var setupForm = new SetupWizardForm();
                if (setupForm.ShowDialog() != DialogResult.OK && !Database.AppConfig.Current.IsConfigured)
                {
                    return; // Canceló la configuración inicial obligatoria
                }
            }

            // Verificar actualizaciones ANTES de mostrar el LoginForm
            if (Database.AppConfig.Current.AutoCheckUpdates &&
                !string.IsNullOrWhiteSpace(Database.AppConfig.Current.UpdateSourceUrl))
            {
                try
                {
                    var updSvc = new UpdateService();
                    var updRes = updSvc.CheckForUpdatesAsync(Database.AppConfig.Current.UpdateSourceUrl)
                        .GetAwaiter()
                        .GetResult();
                    if (updRes.UpdateAvailable)
                    {
                        using var updDlg = new UpdateDialog(updRes);
                        updDlg.ShowDialog();
                    }
                }
                catch
                {
                    // Si el servidor de actualizaciones no responde, continuar al login
                }
            }

            // Banner de cargando antes del Login (único punto de carga inicial de conexión a BD)
            LoadingBannerForm.RunInitialLoad();

            while (true)
            {
                using var loginForm = new LoginForm();
                if (loginForm.ShowDialog() != DialogResult.OK || loginForm.AuthenticatedUser == null)
                {
                    break; // El usuario cerró el login
                }

                using var mainForm = new MainForm(loginForm.AuthenticatedUser);
                Application.Run(mainForm);

                AuthService.Logout();

                if (!mainForm.UserRequestedLogout)
                {
                    break; // Se cerró la app normalmente
                }
                // Si solicitó cerrar sesión, el bucle repite y vuelve a mostrar LoginForm
            }
        }
        finally
        {
            AuthService.Logout();
            GC.KeepAlive(instanceMutex);
        }
    }    
}
