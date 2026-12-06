
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using SoleipharmaWin.Database;
using SoleipharmaWin.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Views
{
    public class SupplierPayablesControl : UserControl
    {
        private readonly BranchService _branchService = new();
        private readonly PayablesService _payablesService = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

        private ComboBox cboSupplier = null!;
        private ComboBox cboStatus = null!;
        private Label lblKpiDebt = null!;
        private Label lblKpiOverdue = null!;
        private Label lblKpiCount = null!;
        private DataGridView dgv = null!;
        private Button btnPay = null!;
        private Button btnApplyReturn = null!;
        private Button btnHistory = null!;
        private List<SupplierPayableDto> _rows = new();

        public SupplierPayablesControl()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 52,
                BackColor = Color.White,
                Padding = new Padding(12, 10, 12, 8),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };

            var lblTitle = new Label
            {
                Text = "Cuentas por Pagar",
                AutoSize = true,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Margin = new Padding(0, 4, 16, 0)
            };

            cboSupplier = new ComboBox { Width = 190, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 2, 8, 0) };
            cboStatus = new ComboBox { Width = 130, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 2, 8, 0) };
            cboStatus.Items.AddRange(new object[] { "Pendientes", "Vencidas", "Pagadas", "Todas" });
            cboStatus.SelectedIndex = 0;

            var btnRefresh = CreateBtn("Consultar", Color.FromArgb(37, 99, 235), 100);
            btnRefresh.Click += (s, e) => LoadPayables();

            btnPay = CreateBtn("Registrar Abono", Color.FromArgb(16, 185, 129), 130);
            btnPay.Enabled = false;
            btnPay.Click += (s, e) => OpenPaymentDialog();

            btnApplyReturn = CreateBtn("Aplicar Devolución", Color.FromArgb(124, 58, 237), 140);
            btnApplyReturn.Enabled = false;
            btnApplyReturn.Click += (s, e) => OpenApplyReturnDialog();

            btnHistory = CreateBtn("Ver Abonos", Color.FromArgb(14, 165, 233), 105);
            btnHistory.Enabled = false;
            btnHistory.Click += (s, e) => ShowPaymentHistory();

            var btnExport = CreateBtn("Excel (CSV)", Color.FromArgb(15, 23, 42), 100);
            btnExport.Click += (s, e) => CsvExporter.ExportDataGridView(dgv, $"CuentasPorPagar_{CurrentBranch}");

            var btnPdf = CreateBtn("PDF", Color.FromArgb(220, 38, 38), 75);
            btnPdf.Click += (s, e) => PdfReportExporter.ExportPdf(dgv, "Reporte de Cuentas por Pagar", CurrentBranch, $"CuentasPorPagar_{CurrentBranch}", $"{lblKpiDebt.Text} pendiente | {lblKpiOverdue.Text} vencido");

            pnlTop.Controls.AddRange(new Control[] { lblTitle, cboSupplier, cboStatus, btnRefresh, btnPay, btnApplyReturn, btnHistory, btnExport, btnPdf });

            var pnlKpi = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 76,
                ColumnCount = 3,
                RowCount = 1,
                Padding = new Padding(12, 8, 12, 4),
                BackColor = Color.FromArgb(245, 247, 250)
            };
            pnlKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            pnlKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            pnlKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34f));
            pnlKpi.Controls.Add(CreateCard("SALDO PENDIENTE TOTAL", out lblKpiDebt, Color.FromArgb(37, 99, 235)), 0, 0);
            pnlKpi.Controls.Add(CreateCard("SALDO VENCIDO", out lblKpiOverdue, Color.FromArgb(220, 38, 38)), 1, 0);
            pnlKpi.Controls.Add(CreateCard("FACTURAS EN VISTA", out lblKpiCount, Color.FromArgb(15, 23, 42)), 2, 0);

            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 12) };
            dgv = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 28 },
                Font = new Font("Segoe UI", 9f)
            };
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgv.EnableHeadersVisualStyles = false;

            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Entrada #", FillWeight = 8 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Factura", FillWeight = 12 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Proveedor", FillWeight = 22 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Emisión", FillWeight = 11 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Vencimiento", FillWeight = 11 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Total Fact.", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Abonado", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Saldo", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Estado", Name = "colStatus", FillWeight = 11 });

            dgv.SelectionChanged += (s, e) =>
            {
                bool hasSel = dgv.SelectedRows.Count > 0;
                bool hasBal = hasSel && GetSelected()?.Balance > 0;
                btnHistory.Enabled = hasSel;
                btnPay.Enabled = hasBal;
                btnApplyReturn.Enabled = hasBal;
            };
            dgv.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0 && btnPay.Enabled) OpenPaymentDialog(); };

            pnlCenter.Controls.Add(dgv);
            this.Controls.Add(pnlCenter);
            this.Controls.Add(pnlKpi);
            this.Controls.Add(pnlTop);
        }

        private static Button CreateBtn(string text, Color bg, int w)
        {
            var b = new Button
            {
                Text = text,
                Size = new Size(w, 30),
                BackColor = bg,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 8, 0)
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        private static Panel CreateCard(string title, out Label lblVal, Color accent)
        {
            var card = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(4, 0, 4, 0), Padding = new Padding(12, 6, 12, 6) };
            var bar = new Panel { Dock = DockStyle.Left, Width = 4, BackColor = accent };
            var lblT = new Label { Text = title, Location = new Point(14, 8), AutoSize = true, Font = new Font("Segoe UI", 8f, FontStyle.Bold), ForeColor = Color.FromArgb(100, 116, 139) };
            lblVal = new Label { Text = "0", Location = new Point(14, 26), AutoSize = true, Font = new Font("Segoe UI", 13f, FontStyle.Bold), ForeColor = accent };
            card.Controls.AddRange(new Control[] { bar, lblT, lblVal });
            return card;
        }

        public void LoadSuppliersAndData()
        {
            try
            {
                var sups = _branchService.GetAllSuppliers();
                cboSupplier.Items.Clear();
                cboSupplier.Items.Add(new Supplier { Id = 0, Name = "Todos los proveedores" });
                foreach (var s in sups) cboSupplier.Items.Add(s);
                cboSupplier.SelectedIndex = 0;
            }
            catch { }
            LoadPayables();
        }

        public void LoadPayables()
        {
            try
            {
                long? supId = (cboSupplier.SelectedItem as Supplier)?.Id;
                if (supId <= 0) supId = null;
                string status = cboStatus.SelectedItem?.ToString() ?? "Pendientes";
                _rows = _payablesService.GetPayables(CurrentBranch, supId, status);

                dgv.Rows.Clear();
                decimal totalDebt = 0m;
                decimal overdueDebt = 0m;

                foreach (var r in _rows)
                {
                    string stText = r.IsOverdue ? "Vencida" : r.PaymentStatus;
                    int idx = dgv.Rows.Add(
                        r.EntryId,
                        string.IsNullOrWhiteSpace(r.InvoiceNumber) ? "—" : r.InvoiceNumber,
                        r.SupplierName,
                        r.EntryDate.ToString("dd/MM/yyyy"),
                        r.DueDate?.ToString("dd/MM/yyyy") ?? "—",
                        $"{DbConfig.CurrencySymbol} {r.TotalAmount:N2}",
                        $"{DbConfig.CurrencySymbol} {r.PaidAmount:N2}",
                        $"{DbConfig.CurrencySymbol} {r.Balance:N2}",
                        stText
                    );

                    var cell = dgv.Rows[idx].Cells["colStatus"];
                    if (r.IsOverdue) cell.Style.ForeColor = Color.FromArgb(220, 38, 38);
                    else if (r.PaymentStatus == "Pagada") cell.Style.ForeColor = Color.FromArgb(5, 150, 105);
                    else cell.Style.ForeColor = Color.FromArgb(217, 119, 6);

                    totalDebt += r.Balance;
                    if (r.IsOverdue) overdueDebt += r.Balance;
                }

                lblKpiDebt.Text = $"{DbConfig.CurrencySymbol} {totalDebt:N2}";
                lblKpiOverdue.Text = $"{DbConfig.CurrencySymbol} {overdueDebt:N2}";
                lblKpiCount.Text = _rows.Count.ToString("N0");
            }
            catch (Exception ex)
            {
                MessageBox.Show(DbConfig.FormatError(ex, "Error al cargar cuentas por pagar"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private SupplierPayableDto? GetSelected()
        {
            if (dgv.SelectedRows.Count == 0) return null;
            int idx = dgv.SelectedRows[0].Index;
            return (idx >= 0 && idx < _rows.Count) ? _rows[idx] : null;
        }

        private void OpenPaymentDialog()
        {
            var sel = GetSelected();
            if (sel == null || sel.Balance <= 0) return;

            using var dlg = new Form
            {
                Text = $"Registrar Abono — Factura {sel.InvoiceNumber}",
                ClientSize = new Size(420, 355),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };

            var lblInfo = new Label
            {
                Text = $"Proveedor: {sel.SupplierName}\nSaldo pendiente: {DbConfig.CurrencySymbol} {sel.Balance:N2}",
                Location = new Point(20, 14),
                Size = new Size(380, 42),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };

            var lblAmt = new Label { Text = $"Monto a Abonar ({DbConfig.CurrencySymbol}):", Location = new Point(20, 66), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var txtAmt = new TextBox { Location = new Point(20, 88), Width = 180, Text = sel.Balance.ToString("0.00", CultureInfo.InvariantCulture) };

            var lblMet = new Label { Text = "Método de Pago:", Location = new Point(220, 66), AutoSize = true };
            var cboMet = new ComboBox { Location = new Point(220, 88), Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
            cboMet.Items.AddRange(new object[] { "Efectivo", "Transferencia", "Cheque", "Depósito Bancario" });
            cboMet.SelectedIndex = 0;

            var lblRef = new Label { Text = "Referencia / Nº Transferencia / Cheque:", Location = new Point(20, 126), AutoSize = true };
            var txtRef = new TextBox { Location = new Point(20, 148), Width = 380 };

            var lblNotes = new Label { Text = "Observaciones:", Location = new Point(20, 186), AutoSize = true };
            var txtNotes = new TextBox { Location = new Point(20, 208), Width = 380 };

            var btnSave = new Button
            {
                Text = "Confirmar Abono",
                Location = new Point(20, 290),
                Size = new Size(380, 40),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += (s, e) =>
            {
                if (!decimal.TryParse(txtAmt.Text.Trim().Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal amt) || amt <= 0)
                {
                    MessageBox.Show("Ingrese un monto válido.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                using var auth = new AdminAuthorizationDialog(requireSuperAdmin: false);
                if (auth.ShowDialog() != DialogResult.OK || auth.AuthorizedAdmin == null) return;

                var res = _payablesService.RegisterPayment(sel.EntryId, amt, cboMet.SelectedItem?.ToString() ?? "Efectivo", txtRef.Text, txtNotes.Text, auth.AuthorizedAdmin);
                if (res.success)
                {
                    MessageBox.Show(res.message, "Éxito", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(res.message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            dlg.Controls.AddRange(new Control[] { lblInfo, lblAmt, txtAmt, lblMet, cboMet, lblRef, txtRef, lblNotes, txtNotes, btnSave });
            if (dlg.ShowDialog() == DialogResult.OK)
                LoadPayables();
        }

        private void ShowPaymentHistory()
        {
            var sel = GetSelected();
            if (sel == null) return;

            var list = _payablesService.GetPaymentsForEntry(sel.EntryId);
            using var dlg = new Form
            {
                Text = $"Abonos — Factura {sel.InvoiceNumber} ({sel.SupplierName})",
                ClientSize = new Size(680, 360),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.White
            };

            var g = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Color.White
            };
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha", FillWeight = 18 });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Monto", FillWeight = 14 });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Método", FillWeight = 16 });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Referencia", FillWeight = 18 });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Autorizó", FillWeight = 16 });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Notas", FillWeight = 18 });

            foreach (var p in list)
                g.Rows.Add(p.PaymentDate.ToString("dd/MM/yyyy HH:mm"), $"{DbConfig.CurrencySymbol} {p.Amount:N2}", p.PaymentMethod, p.Reference, p.PaidByName, p.Notes);

            dlg.Controls.Add(g);
            dlg.ShowDialog();
        }

        private void OpenApplyReturnDialog()
        {
            var sel = GetSelected();
            if (sel == null || sel.Balance <= 0) return;

            var returns = _payablesService.GetAvailableReturnCredits(sel.SupplierId, CurrentBranch);
            if (returns.Count == 0)
            {
                MessageBox.Show($"No hay devoluciones disponibles sin aplicar para \"{sel.SupplierName}\" en {CurrentBranch}.",
                    "Sin Devoluciones", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var dlg = new Form
            {
                Text = $"Aplicar Devolución como Nota de Crédito — Factura {sel.InvoiceNumber}",
                ClientSize = new Size(640, 360),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };

            var lblInfo = new Label
            {
                Text = $"Seleccione una devolución de \"{sel.SupplierName}\" para descontar del saldo ({DbConfig.CurrencySymbol} {sel.Balance:N2}):",
                Location = new Point(14, 12),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };

            var grid = new DataGridView
            {
                Location = new Point(14, 42),
                Size = new Size(612, 250),
                ReadOnly = true,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Color.White
            };
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Devolución #", FillWeight = 18 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha", FillWeight = 18 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Motivo", FillWeight = 44 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Monto", FillWeight = 20 });

            foreach (var ret in returns)
                grid.Rows.Add(ret.ReturnNumber, ret.Date.ToString("dd/MM/yyyy"), ret.Reason, $"{DbConfig.CurrencySymbol} {ret.TotalAmount:N2}");

            var btnApply = new Button
            {
                Text = "Aplicar Nota de Crédito",
                Location = new Point(426, 306),
                Size = new Size(200, 38),
                BackColor = Color.FromArgb(124, 58, 237),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnApply.FlatAppearance.BorderSize = 0;
            btnApply.Click += (s, e) =>
            {
                if (grid.SelectedRows.Count == 0) return;
                var chosen = returns[grid.SelectedRows[0].Index];

                using var auth = new AdminAuthorizationDialog(requireSuperAdmin: false);
                if (auth.ShowDialog() != DialogResult.OK || auth.AuthorizedAdmin == null) return;

                var res = _payablesService.ApplyReturnCredit(sel.EntryId, chosen.ReturnId, chosen.ReturnNumber, chosen.TotalAmount, auth.AuthorizedAdmin);
                if (res.success)
                {
                    MessageBox.Show(res.message, "Nota de Crédito Aplicada", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(res.message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            dlg.Controls.AddRange(new Control[] { lblInfo, grid, btnApply });
            if (dlg.ShowDialog() == DialogResult.OK)
                LoadPayables();
        }
    }
}
