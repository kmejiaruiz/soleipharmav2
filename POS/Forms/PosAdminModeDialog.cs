using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;
using SoleipharmaPOS.Services;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaPOS.Forms
{
    public class PosAdminModeDialog : Form
    {
        private readonly User _authorizedAdmin;
        private readonly CashSessionDto _session;
        private readonly string _branch;
        private readonly PosService _posService = new();
        private readonly PosOfflineService _offlineService = new();

        private NumericUpDown? nudCashLimit;
        private ComboBox? cboPrinters;
        private CheckBox? chkAutoDrawer;
        private Label lblSessionStats = null!;

        public bool BranchChanged { get; private set; }
        public bool CloseRegisterRequested { get; private set; }

        public PosAdminModeDialog(User authorizedAdmin, CashSessionDto session, string branch)
        {
            _authorizedAdmin = authorizedAdmin;
            _session = session;
            _branch = branch;
            InitializeComponent();
            LoadStats();
        }

        private bool IsSuperAdmin =>
            _authorizedAdmin.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;

        private void InitializeComponent()
        {
            Text = $"Modo Administrativo POS — {_authorizedAdmin.DisplayName} ({_authorizedAdmin.Role?.ToUpper()})";
            ClientSize = new Size(560, IsSuperAdmin ? 485 : 395);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(18, 10, 18, 10)
            };
            pnlTop.Controls.Add(new Label
            {
                Text = "Panel Administrativo del POS",
                Location = new Point(18, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = Color.White
            });
            pnlTop.Controls.Add(new Label
            {
                Text = $"Sesión Admin: {_authorizedAdmin.DisplayName} ({_authorizedAdmin.Role?.ToUpper()})  •  Sucursal: {_branch}",
                Location = new Point(18, 38),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(125, 211, 252)
            });

            lblSessionStats = new Label
            {
                Location = new Point(20, 82),
                Size = new Size(520, 48),
                BackColor = Color.FromArgb(248, 250, 252),
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(10, 6, 10, 6),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                TextAlign = ContentAlignment.MiddleLeft
            };

            int y = 144;

            // Configuración de Impresora y Gaveta
            var lblPrint = new Label
            {
                Text = "Impresora de Tickets / Gaveta:",
                Location = new Point(20, y),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };
            y += 22;

            cboPrinters = new ComboBox
            {
                Location = new Point(20, y),
                Width = 360,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cboPrinters.Items.Add("(Predeterminada de Windows)");
            foreach (string pName in PrinterSettings.InstalledPrinters)
                cboPrinters.Items.Add(pName);

            int selIdx = 0;
            if (!string.IsNullOrWhiteSpace(AppConfig.Current.PosPrinterName))
            {
                int found = cboPrinters.Items.IndexOf(AppConfig.Current.PosPrinterName);
                if (found >= 0) selIdx = found;
            }
            cboPrinters.SelectedIndex = selIdx;

            var btnTestDrawer = new Button
            {
                Text = "Abrir Gaveta",
                Location = new Point(392, y - 1),
                Size = new Size(148, 28),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnTestDrawer.FlatAppearance.BorderSize = 0;
            btnTestDrawer.Click += (_, _) =>
            {
                string? target = cboPrinters.SelectedIndex > 0 ? cboPrinters.SelectedItem?.ToString() : null;
                bool prevAuto = AppConfig.Current.AutoOpenCashDrawer;
                AppConfig.Current.AutoOpenCashDrawer = true;
                bool ok = PosPrintService.OpenCashDrawer(target);
                AppConfig.Current.AutoOpenCashDrawer = prevAuto;
                MessageBox.Show(ok ? "Pulso de apertura enviado a la gaveta." : "No se pudo abrir la gaveta en la impresora seleccionada.",
                    "Gaveta de Efectivo", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            };
            y += 32;

            chkAutoDrawer = new CheckBox
            {
                Text = "Abrir gaveta automáticamente al cobrar en efectivo o pago mixto",
                Location = new Point(20, y),
                AutoSize = true,
                Checked = AppConfig.Current.AutoOpenCashDrawer
            };
            y += 32;

            if (IsSuperAdmin)
            {
                var lblLimit = new Label
                {
                    Text = $"Límite Máximo de Efectivo en Caja POS ({DbConfig.CurrencySymbol}) — 0 = Sin límite:",
                    Location = new Point(20, y),
                    AutoSize = true,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(185, 28, 28)
                };
                y += 22;

                decimal curLimit = CashService.GetPosMaxCashLimit();
                nudCashLimit = new NumericUpDown
                {
                    Location = new Point(20, y),
                    Width = 240,
                    DecimalPlaces = 2,
                    ThousandsSeparator = true,
                    Minimum = 0m,
                    Maximum = 10000000m,
                    Increment = 500m,
                    Value = Math.Clamp(curLimit, 0m, 10000000m),
                    Font = new Font("Segoe UI", 10.5f, FontStyle.Bold)
                };

                var btnChangeBranch = new Button
                {
                    Text = "Cambiar Sucursal de Terminal",
                    Location = new Point(276, y - 1),
                    Size = new Size(264, 30),
                    BackColor = Color.FromArgb(71, 85, 105),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnChangeBranch.FlatAppearance.BorderSize = 0;
                btnChangeBranch.Click += (_, _) =>
                {
                    using var setup = new PosSetupDialog(reassignMode: true);
                    if (setup.ShowDialog(this) == DialogResult.OK)
                    {
                        BranchChanged = true;
                        DialogResult = DialogResult.OK;
                        Close();
                    }
                };

                Controls.AddRange(new Control[] { lblLimit, nudCashLimit, btnChangeBranch });
                y += 44;
            }

            var btnSyncOffline = new Button
            {
                Text = "Sincronizar Ventas Offline Pendientes",
                Location = new Point(20, y),
                Size = new Size(265, 36),
                BackColor = Color.FromArgb(14, 116, 144),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSyncOffline.FlatAppearance.BorderSize = 0;
            btnSyncOffline.Click += (_, _) =>
            {
                if (!DbConfig.TestConnection(out string err))
                {
                    MessageBox.Show($"Sin conexión a BD: {err}", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                var (synced, failed, lastErr) = _offlineService.SyncPendingOrders(_posService, _branch);
                _offlineService.RefreshLocalCache(_posService, _branch);
                LoadStats();
                MessageBox.Show($"Sincronización completada.\nEnviadas: {synced}\nCon error: {failed}" + (failed > 0 ? $"\n{lastErr}" : ""),
                    "Sincronización", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            var btnForceClose = new Button
            {
                Text = "Enviar Caja a Cierre (Trastienda)",
                Location = new Point(296, y),
                Size = new Size(244, 36),
                BackColor = Color.FromArgb(217, 119, 6),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnForceClose.FlatAppearance.BorderSize = 0;
            btnForceClose.Click += (_, _) =>
            {
                CloseRegisterRequested = true;
                DialogResult = DialogResult.OK;
                Close();
            };
            y += 54;

            var btnCancel = new Button
            {
                Text = "Cerrar",
                Location = new Point(20, y),
                Size = new Size(140, 42),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel
            };
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

            var btnSave = new Button
            {
                Text = "✔ Guardar Cambios y Volver al POS",
                Location = new Point(172, y),
                Size = new Size(368, 42),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += (_, _) =>
            {
                AppConfig.Current.PosPrinterName = cboPrinters.SelectedIndex > 0
                    ? (cboPrinters.SelectedItem?.ToString() ?? "")
                    : "";
                AppConfig.Current.AutoOpenCashDrawer = chkAutoDrawer.Checked;
                AppConfig.Save();

                if (IsSuperAdmin && nudCashLimit != null)
                    CashService.SavePosMaxCashLimit(nudCashLimit.Value);

                DialogResult = DialogResult.OK;
                Close();
            };

            Controls.AddRange(new Control[]
            {
                pnlTop, lblSessionStats, lblPrint, cboPrinters, btnTestDrawer, chkAutoDrawer,
                btnSyncOffline, btnForceClose, btnCancel, btnSave
            });
            AcceptButton = btnSave;
            CancelButton = btnCancel;
        }

        private void LoadStats()
        {
            int offlinePend = _offlineService.GetPendingOrdersCount(_branch);
            decimal expectedCash = _posService.GetSessionExpectedCash(_session.Id);
            decimal limit = CashService.GetPosMaxCashLimit();
            string limitTxt = limit > 0 ? $"{DbConfig.CurrencySymbol} {limit:N2}" : "Sin límite";
            lblSessionStats.Text =
                $"Caja activa: #CS-{_session.Id:D4} ({_session.OpenedByName})\n" +
                $"Efectivo esperado: {DbConfig.CurrencySymbol} {expectedCash:N2}   •   Límite: {limitTxt}   •   Cola Offline: {offlinePend}";
        }
    }
}
