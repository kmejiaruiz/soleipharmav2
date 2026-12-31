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
        private readonly CashSessionDto? _session;
        private readonly string _branch;
        private readonly PosService _posService = new();
        private readonly PosOfflineService _offlineService = new();

        private NumericUpDown? nudCashLimit;
        private ComboBox cboPrinters = null!;
        private CheckBox chkAutoDrawer = null!;
        private Label lblSessionStats = null!;

        public bool BranchChanged { get; private set; }

        public PosAdminModeDialog(User authorizedAdmin, CashSessionDto? session, string branch)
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
            Text = $"Panel Administrativo POS — {_authorizedAdmin.DisplayName}";
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            MinimumSize = new Size(580, 320);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(18, 12, 18, 12)
            };

            var tlpTop = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.FromArgb(15, 23, 42)
            };
            tlpTop.Controls.Add(new Label
            {
                Text = "Panel Administrativo del POS",
                AutoSize = true,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = Color.White,
                Margin = new Padding(0, 0, 0, 2)
            }, 0, 0);
            tlpTop.Controls.Add(new Label
            {
                Text = $"Admin: {_authorizedAdmin.DisplayName} ({_authorizedAdmin.Role?.ToUpper()})  •  Sucursal: {_branch}",
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(125, 211, 252),
                Margin = new Padding(0)
            }, 0, 1);
            pnlTop.Controls.Add(tlpTop);

            var tlpBody = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                Padding = new Padding(18, 14, 18, 16),
                BackColor = Color.White
            };
            tlpBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            lblSessionStats = new Label
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                MinimumSize = new Size(540, 44),
                BackColor = Color.FromArgb(248, 250, 252),
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(10, 8, 10, 8),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Margin = new Padding(0, 0, 0, 12)
            };
            tlpBody.Controls.Add(lblSessionStats);

            // Impresora y gaveta
            tlpBody.Controls.Add(new Label
            {
                Text = "Impresora de Tickets / Gaveta:",
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Margin = new Padding(0, 0, 0, 4)
            });

            var tlpPrinter = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, 6)
            };
            tlpPrinter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tlpPrinter.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            cboPrinters = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 2, 10, 0)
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
                AutoSize = true,
                MinimumSize = new Size(135, 30),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0)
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

            tlpPrinter.Controls.Add(cboPrinters, 0, 0);
            tlpPrinter.Controls.Add(btnTestDrawer, 1, 0);
            tlpBody.Controls.Add(tlpPrinter);

            chkAutoDrawer = new CheckBox
            {
                Text = "Abrir gaveta automáticamente al cobrar en efectivo o pago mixto",
                AutoSize = true,
                Checked = AppConfig.Current.AutoOpenCashDrawer,
                Margin = new Padding(0, 2, 0, 12)
            };
            tlpBody.Controls.Add(chkAutoDrawer);

            if (IsSuperAdmin)
            {
                tlpBody.Controls.Add(new Label
                {
                    Text = $"Límite Máximo de Efectivo en Caja POS ({DbConfig.CurrencySymbol}) — 0 = Sin límite:",
                    AutoSize = true,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(185, 28, 28),
                    Margin = new Padding(0, 0, 0, 4)
                });

                var tlpLimit = new TableLayoutPanel
                {
                    Dock = DockStyle.Top,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    ColumnCount = 2,
                    RowCount = 1,
                    Margin = new Padding(0, 0, 0, 12)
                };
                tlpLimit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
                tlpLimit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));

                decimal curLimit = CashService.GetPosMaxCashLimit();
                nudCashLimit = new NumericUpDown
                {
                    Dock = DockStyle.Fill,
                    DecimalPlaces = 2,
                    ThousandsSeparator = true,
                    Minimum = 0m,
                    Maximum = 10000000m,
                    Increment = 500m,
                    Value = Math.Clamp(curLimit, 0m, 10000000m),
                    Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                    Margin = new Padding(0, 2, 10, 0)
                };

                var btnChangeBranch = new Button
                {
                    Text = "Cambiar Sucursal de Terminal",
                    Dock = DockStyle.Fill,
                    Height = 32,
                    BackColor = Color.FromArgb(71, 85, 105),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    Cursor = Cursors.Hand,
                    Margin = new Padding(0)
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

                tlpLimit.Controls.Add(nudCashLimit, 0, 0);
                tlpLimit.Controls.Add(btnChangeBranch, 1, 0);
                tlpBody.Controls.Add(tlpLimit);
            }

            var btnSyncOffline = new Button
            {
                Text = "Sincronizar Ventas Offline Pendientes",
                Dock = DockStyle.Top,
                Height = 36,
                BackColor = Color.FromArgb(14, 116, 144),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 0, 14)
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
            tlpBody.Controls.Add(btnSyncOffline);

            var tlpFooter = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0)
            };
            tlpFooter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
            tlpFooter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68f));

            var btnCancel = new Button
            {
                Text = "Cerrar",
                Dock = DockStyle.Fill,
                Height = 40,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel,
                Margin = new Padding(0, 0, 10, 0)
            };
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

            var btnSave = new Button
            {
                Text = "✔ Guardar Cambios y Volver al POS",
                Dock = DockStyle.Fill,
                Height = 40,
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0)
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

            tlpFooter.Controls.Add(btnCancel, 0, 0);
            tlpFooter.Controls.Add(btnSave, 1, 0);
            tlpBody.Controls.Add(tlpFooter);

            Controls.Add(tlpBody);
            Controls.Add(pnlTop);
            AcceptButton = btnSave;
            CancelButton = btnCancel;
        }

        private void LoadStats()
        {
            int offlinePend = _offlineService.GetPendingOrdersCount(_branch);
            decimal limit = CashService.GetPosMaxCashLimit();
            string limitTxt = limit > 0 ? $"{DbConfig.CurrencySymbol} {limit:N2}" : "Sin límite";
            string boxTxt = _session != null
                ? $"Caja activa: #CS-{_session.Id:D4} ({_session.OpenedByName})"
                : "Sin caja abierta en esta sucursal";
            lblSessionStats.Text =
                $"{boxTxt}\n" +
                $"Límite configurado: {limitTxt}   •   Ventas en cola Offline: {offlinePend}";
        }
    }
}
