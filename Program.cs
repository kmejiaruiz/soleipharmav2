using System;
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
    static void Main()
    {
        // Capturar excepciones no controladas para evitar cierres silenciosos
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (s, e) =>
        {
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

        ApplicationConfiguration.Initialize();

        while (true)
        {
            using var loginForm = new LoginForm();
            if (loginForm.ShowDialog() != DialogResult.OK || loginForm.AuthenticatedUser == null)
            {
                break; // El usuario cerró el login
            }

            using var mainForm = SyncProgressDialog.RunSyncAndCreateMainForm(loginForm.AuthenticatedUser);
            Application.Run(mainForm);

            if (!mainForm.UserRequestedLogout)
            {
                break; // Se cerró la app normalmente
            }
            // Si solicitó cerrar sesión, el bucle repite y vuelve a mostrar LoginForm
        }
    }    
}
