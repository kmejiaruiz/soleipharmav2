using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SoleipharmaPOS.Forms;
using SoleipharmaPOS.Services;
using SoleipharmaWin.Database;
using SoleipharmaWin.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaPOS
{
    internal static class Program
    {
        private static Mutex? _instanceMutex;

        [STAThread]
        private static void Main()
        {
            ApplicationConfiguration.Initialize();

            // Carpeta de configuración aislada para el POS (mantiene la sucursal bloqueada)
            AppConfig.AppFolderName = "SoleipharmaPOS";
            AppConfig.Load();
            AppConfig.ApplyToDbConfig();

            if (!AppConfig.Current.IsConfigured ||
                !AppConfig.Current.IsBranchLocked ||
                string.IsNullOrWhiteSpace(AppConfig.Current.BranchName))
            {
                using var setup = new PosSetupDialog(reassignMode: false);
                if (setup.ShowDialog() != DialogResult.OK)
                    return;

                AppConfig.Load();
                AppConfig.ApplyToDbConfig();
            }

            var safeBranch = AppConfig.Current.BranchName.Trim().Replace(" ", "_");
            _instanceMutex = new Mutex(true, $@"Global\SoleipharmaPOS_{safeBranch}", out var createdNew);
            if (!createdNew)
            {
                MessageBox.Show(
                    $"Ya existe una instancia del POS abierta en este equipo para la sucursal \"{AppConfig.Current.BranchName}\".\n\nCierre la instancia anterior antes de abrir una nueva.",
                    "Instancia ya abierta", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                if (AppConfig.Current.AutoCheckUpdates)
                    CheckStartupUpdate();

                RunPosLoop();
            }
            finally
            {
                _instanceMutex?.ReleaseMutex();
                _instanceMutex?.Dispose();
            }
        }

        private static void RunPosLoop()
        {
            var posService = new PosService();

            while (true)
            {
                var branch = AppConfig.Current.BranchName;

                using var login = new LoginForm();
                if (login.ShowDialog() != DialogResult.OK || login.AuthenticatedUser == null)
                    break;

                var user = login.AuthenticatedUser;
                bool isSuperAdmin = user.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;
                if (!isSuperAdmin &&
                    !string.IsNullOrWhiteSpace(user.Branch) &&
                    !user.Branch.Trim().Equals("Todas", StringComparison.OrdinalIgnoreCase) &&
                    !user.Branch.Trim().Equals(branch.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(
                        $"No tiene permisos en la sucursal \"{branch}\".\n\nSu usuario está asignado en Trastienda a la sucursal \"{user.Branch.Trim()}\".",
                        "Sin Permisos de Sucursal",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    continue;
                }

                if (login.AdminModeRequested)
                {
                    CashSessionDto? currentOpen = null;
                    try { currentOpen = posService.GetOpenSessionForBranch(branch); } catch { }

                    using var adminMain = new PosMainForm(user, currentOpen, branch, isAdminMode: true);
                    var adminRes = adminMain.ShowDialog();
                    if (adminRes != DialogResult.Retry)
                        break;
                    continue;
                }

                CashSessionDto? openSession;

                try
                {
                    openSession = posService.GetOpenSessionForBranch(branch);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error al verificar sesión de caja en {branch}:\n{ex.Message}",
                        "Error de Conexión", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    continue;
                }

                if (openSession != null)
                {
                    // Bloquear si la caja abierta pertenece a otro usuario
                    if (openSession.OpenedById != user.Id)
                    {
                        MessageBox.Show(
                            $"Ya existe una instancia / caja abierta en la sucursal \"{branch}\" con el usuario:\n\n" +
                            $"• {openSession.OpenedByName} ({openSession.OpenedByUsername})\n" +
                            $"• Caja #CS-{openSession.Id:D4} abierta desde {openSession.OpenedAt:dd/MM/yyyy HH:mm}\n\n" +
                            $"Para evitar confusión de caja o usuarios, debe iniciar sesión ese mismo usuario o un administrador debe cerrar la caja actual.",
                            "Caja Activa con Otro Usuario",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                        continue;
                    }
                }
                else
                {
                    using var openDlg = new PosOpenRegisterDialog(branch, user.DisplayName);
                    if (openDlg.ShowDialog() != DialogResult.OK)
                        continue;

                    var (ok, _, msg) = posService.OpenSession(user.Id, branch, openDlg.OpeningAmount);
                    if (!ok)
                    {
                        MessageBox.Show(msg, "No se pudo abrir caja",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        continue;
                    }

                    openSession = posService.GetOpenSessionForBranch(branch);
                    if (openSession == null)
                    {
                        MessageBox.Show("No se pudo recuperar la sesión recién abierta.",
                            "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        continue;
                    }
                }

                using var mainForm = new PosMainForm(user, openSession, branch);
                var result = mainForm.ShowDialog();
                if (result != DialogResult.Retry)
                    break;
            }
        }

        private static void CheckStartupUpdate()
        {
            try
            {
                var svc = new UpdateService();
                var res = Task.Run(() => svc.CheckForUpdatesAsync(AppConfig.Current.PosUpdateSourceUrl)).GetAwaiter().GetResult();
                if (res.UpdateAvailable)
                {
                    using var dlg = new UpdateDialog(res);
                    dlg.ShowDialog();
                }
            }
            catch
            {
                // Ignorar si no hay conexión a internet al iniciar
            }
        }
    }
}
