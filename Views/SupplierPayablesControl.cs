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
        private static readonly CultureInfo EsCulture = CultureInfo.GetCultureInfo("es-ES");

        private readonly BranchService _branchService = new();
        private readonly PayablesService _payablesService = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

        private ComboBox cboSupplier = null!;
        private ComboBox cboStatus = null!;
        private CheckBox chkDateFilter = null!;
        private DateTimePicker dtpFrom = null!;
        private DateTimePicker dtpTo = null!;
        private Label lblKpiDebt = null!;
        private Label lblKpiOverdue = null!;
        private Label lblKpiCount = null!;
        private TabControl tabMain = null!;
        private TabPage tabPayables = null!;
        private TabPage tabPaymentsHistory = null!;
        private DataGridView dgv = null!;
        private DataGridView dgvPayments = null!;
        private Label lblPaymentsTotal = null!;
        private Button btnPay = null!;
        private Button btnApplyReturn = null!;
        private Button btnPrintReceipt = null!;
        private bool _suppressAutoRefresh = false;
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

            var pnlTopContainer = new Panel
            {
                Dock = DockStyle.Top,
                Height = 96,
                BackColor = Color.White
            };

            // Fila 1: Filtros (Proveedor, Estado, Fechas, Consultar)
            var flpFilters = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 48,
                BackColor = Color.White,
                Padding = new Padding(12, 10, 12, 4),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };

            var lblTitle = new Label
            {
                Text = "Cuentas por Pagar",
                AutoSize = true,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Margin = new Padding(0, 4, 14, 0)
            };

            cboSupplier = new ComboBox
            {
                Width = 195,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 2, 8, 0)
            };
            cboSupplier.SelectedIndexChanged += (s, e) => { if (!_suppressAutoRefresh) RefreshCurrentTab(); };

            cboStatus = new ComboBox
            {
                Width = 175,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 2, 10, 0)
            };
            cboStatus.Items.AddRange(new object[]
            {
                "Pendiente / Abonado",
                "Pendiente",
                "Abonado",
                "Liquidado",
                "Vencidas",
                "Todos"
            });
            cboStatus.SelectedIndex = 0;
            cboStatus.SelectedIndexChanged += (s, e) => { if (!_suppressAutoRefresh) RefreshCurrentTab(); };

            chkDateFilter = new CheckBox
            {
                Text = "Fechas:",
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Margin = new Padding(0, 5, 6, 0),
                Checked = false
            };
            chkDateFilter.CheckedChanged += (s, e) => { if (!_suppressAutoRefresh) RefreshCurrentTab(); };

            dtpFrom = new DateTimePicker
            {
                Width = 112,
                Format = DateTimePickerFormat.Short,
                Value = DateTime.Today.AddMonths(-1),
                Margin = new Padding(0, 2, 6, 0)
            };
            dtpFrom.ValueChanged += (s, e) =>
            {
                if (_suppressAutoRefresh) return;
                if (!chkDateFilter.Checked) chkDateFilter.Checked = true;
                else RefreshCurrentTab();
            };

            var lblTo = new Label
            {
                Text = "a",
                AutoSize = true,
                Margin = new Padding(0, 6, 6, 0)
            };

            dtpTo = new DateTimePicker
            {
                Width = 112,
                Format = DateTimePickerFormat.Short,
                Value = DateTime.Today,
                Margin = new Padding(0, 2, 10, 0)
            };
            dtpTo.ValueChanged += (s, e) =>
            {
                if (_suppressAutoRefresh) return;
                if (!chkDateFilter.Checked) chkDateFilter.Checked = true;
                else RefreshCurrentTab();
            };

            var btnRefresh = CreateBtn("Consultar", Color.FromArgb(37, 99, 235), 100);
            btnRefresh.Click += (s, e) => RefreshCurrentTab();

            flpFilters.Controls.AddRange(new Control[]
            {
                lblTitle, cboSupplier, cboStatus, chkDateFilter, dtpFrom, lblTo, dtpTo, btnRefresh
            });

            // Fila 2: Acciones
            var flpActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(12, 6, 12, 6),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };

            btnPay = CreateBtn("Registrar Abono", Color.FromArgb(16, 185, 129), 130);
            btnPay.Enabled = false;
            btnPay.Click += (s, e) => OpenPaymentDialog();

            btnApplyReturn = CreateBtn("Aplicar Devolución", Color.FromArgb(124, 58, 237), 140);
            btnApplyReturn.Enabled = false;
            btnApplyReturn.Click += (s, e) => OpenApplyReturnDialog();

            btnPrintReceipt = CreateBtn("🖨️ Imprimir Comprobante", Color.FromArgb(14, 165, 233), 165);
            btnPrintReceipt.Enabled = false;
            btnPrintReceipt.Click += (s, e) =>
            {
                var sel = GetSelected();
                if (sel != null) PrintPayableReceiptById(sel.EntryId, sel);
            };

            var btnStatement = CreateBtn("🖨️ Estado de Cuenta", Color.FromArgb(51, 65, 85), 145);
            btnStatement.Click += (s, e) =>
            {
                if (_rows.Count == 0)
                {
                    MessageBox.Show("No hay facturas en la consulta actual para generar el estado de cuenta.", "Sin Datos", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                string supName = (cboSupplier.SelectedItem as Supplier)?.Name ?? "Todos los proveedores";
                string status = cboStatus.SelectedItem?.ToString() ?? "Todos";
                ReportPrinter.PreviewSupplierStatement(supName, CurrentBranch, status, _rows);
            };

            var btnExport = CreateBtn("Excel (CSV)", Color.FromArgb(15, 23, 42), 105);
            btnExport.Click += (s, e) =>
            {
                if (tabMain.SelectedTab == tabPaymentsHistory)
                    CsvExporter.ExportDataGridView(dgvPayments, $"HistorialPagosProveedores_{CurrentBranch}");
                else
                    CsvExporter.ExportDataGridView(dgv, $"CuentasPorPagar_{CurrentBranch}");
            };

            var btnPdf = CreateBtn("PDF", Color.FromArgb(220, 38, 38), 80);
            btnPdf.Click += (s, e) =>
            {
                if (tabMain.SelectedTab == tabPaymentsHistory)
                    PdfReportExporter.ExportPdf(dgvPayments, "Historial de Pagos y Abonos a Proveedores", CurrentBranch, $"HistorialPagos_{CurrentBranch}", lblPaymentsTotal.Text);
                else
                    PdfReportExporter.ExportPdf(dgv, "Reporte de Cuentas por Pagar", CurrentBranch, $"CuentasPorPagar_{CurrentBranch}", $"{lblKpiDebt.Text} pendiente | {lblKpiOverdue.Text} vencido");
            };

            flpActions.Controls.AddRange(new Control[]
            {
                btnPay, btnApplyReturn, btnPrintReceipt, btnStatement, btnExport, btnPdf
            });

            pnlTopContainer.Controls.Add(flpActions);
            pnlTopContainer.Controls.Add(flpFilters);

            // Tabs
            tabMain = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };

            tabPayables = new TabPage("📋 Cuentas por Pagar") { BackColor = Color.FromArgb(245, 247, 250) };
            tabPaymentsHistory = new TabPage("💳 Historial de Pagos y Abonos") { BackColor = Color.FromArgb(245, 247, 250) };

            BuildPayablesTab();
            BuildPaymentsHistoryTab();

            tabMain.TabPages.Add(tabPayables);
            tabMain.TabPages.Add(tabPaymentsHistory);
            tabMain.SelectedIndexChanged += (s, e) => RefreshCurrentTab();

            this.Controls.Add(tabMain);
            this.Controls.Add(pnlTopContainer);
        }

        private void BuildPayablesTab()
        {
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

            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Entrada #", FillWeight = 7 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Factura", FillWeight = 11 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Proveedor", FillWeight = 19 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Día / Fecha y Hora", FillWeight = 15 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Vencimiento", FillWeight = 9 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Autorizó", FillWeight = 12 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Total Fact.", FillWeight = 10, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Abonado", FillWeight = 10, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Saldo", FillWeight = 10, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Estado", Name = "colStatus", FillWeight = 9 });

            dgv.SelectionChanged += (s, e) =>
            {
                bool hasSel = dgv.SelectedRows.Count > 0;
                bool hasBal = hasSel && GetSelected()?.Balance > 0;
                btnPrintReceipt.Enabled = hasSel;
                btnPay.Enabled = hasBal;
                btnApplyReturn.Enabled = hasBal;
            };
            dgv.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0)
                    ShowPayableDetailModal();
            };

            pnlCenter.Controls.Add(dgv);
            tabPayables.Controls.Add(pnlCenter);
            tabPayables.Controls.Add(pnlKpi);
        }

        private void BuildPaymentsHistoryTab()
        {
            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 40,
                BackColor = Color.White,
                Padding = new Padding(12, 8, 12, 8)
            };
            lblPaymentsTotal = new Label
            {
                Text = "Total abonado en consulta: C$ 0.00 (0 movimientos)",
                AutoSize = true,
                Location = new Point(12, 10),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42)
            };
            pnlBottom.Controls.Add(lblPaymentsTotal);

            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 8, 12, 8) };
            dgvPayments = new DataGridView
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
            dgvPayments.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvPayments.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvPayments.EnableHeadersVisualStyles = false;

            dgvPayments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Día / Fecha y Hora", FillWeight = 16 });
            dgvPayments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Entrada #", FillWeight = 7 });
            dgvPayments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Factura", FillWeight = 11 });
            dgvPayments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Proveedor", FillWeight = 18 });
            dgvPayments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Monto", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvPayments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Método", FillWeight = 11 });
            dgvPayments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Referencia", FillWeight = 11 });
            dgvPayments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Autorizó", FillWeight = 13 });
            dgvPayments.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Notas", FillWeight = 16 });

            pnlCenter.Controls.Add(dgvPayments);
            tabPaymentsHistory.Controls.Add(pnlCenter);
            tabPaymentsHistory.Controls.Add(pnlBottom);
        }

        private static Button CreateBtn(string text, Color bg, int w)
        {
            var b = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(w, 30),
                Padding = new Padding(10, 0, 10, 0),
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
            _suppressAutoRefresh = true;
            try
            {
                var sups = _branchService.GetAllSuppliers();
                cboSupplier.Items.Clear();
                cboSupplier.Items.Add(new Supplier { Id = 0, Name = "Todos los proveedores" });
                foreach (var s in sups) cboSupplier.Items.Add(s);
                cboSupplier.SelectedIndex = 0;
            }
            catch { }
            finally
            {
                _suppressAutoRefresh = false;
            }
            RefreshCurrentTab();
        }

        private void RefreshCurrentTab()
        {
            if (tabMain != null && tabMain.SelectedTab == tabPaymentsHistory)
                LoadPaymentsHistory();
            else
                LoadPayables();
        }

        public void LoadPayables()
        {
            try
            {
                if (chkDateFilter.Checked && dtpTo.Value.Date < dtpFrom.Value.Date)
                {
                    MessageBox.Show("La fecha 'Hasta' no puede ser menor que 'Desde'.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                long? supId = (cboSupplier.SelectedItem as Supplier)?.Id;
                if (supId <= 0) supId = null;
                string status = cboStatus.SelectedItem?.ToString() ?? "Todos";
                DateTime? fDate = chkDateFilter.Checked ? dtpFrom.Value.Date : null;
                DateTime? tDate = chkDateFilter.Checked ? dtpTo.Value.Date : null;

                _rows = _payablesService.GetPayables(CurrentBranch, supId, status, fDate, tDate);

                dgv.Rows.Clear();
                decimal totalDebt = 0m;
                decimal overdueDebt = 0m;

                foreach (var r in _rows)
                {
                    string stText = r.IsOverdue ? "Vencida" : r.DisplayStatus;
                    int idx = dgv.Rows.Add(
                        r.EntryId,
                        string.IsNullOrWhiteSpace(r.InvoiceNumber) ? "—" : r.InvoiceNumber,
                        r.SupplierName,
                        r.EntryDate.ToString("ddd dd/MM/yyyy HH:mm", EsCulture),
                        r.DueDate?.ToString("dd/MM/yyyy") ?? "—",
                        r.AuthorizedByName,
                        $"{DbConfig.CurrencySymbol} {r.TotalAmount:N2}",
                        $"{DbConfig.CurrencySymbol} {r.PaidAmount:N2}",
                        $"{DbConfig.CurrencySymbol} {r.Balance:N2}",
                        stText
                    );

                    var cell = dgv.Rows[idx].Cells["colStatus"];
                    cell.Style.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                    if (r.IsOverdue) cell.Style.ForeColor = Color.FromArgb(220, 38, 38);
                    else if (r.PaymentStatus == "Pagada") cell.Style.ForeColor = Color.FromArgb(5, 150, 105);
                    else if (r.PaymentStatus == "Parcial") cell.Style.ForeColor = Color.FromArgb(37, 99, 235);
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

        private void LoadPaymentsHistory()
        {
            try
            {
                if (chkDateFilter.Checked && dtpTo.Value.Date < dtpFrom.Value.Date)
                {
                    MessageBox.Show("La fecha 'Hasta' no puede ser menor que 'Desde'.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                long? supId = (cboSupplier.SelectedItem as Supplier)?.Id;
                if (supId <= 0) supId = null;
                DateTime? fDate = chkDateFilter.Checked ? dtpFrom.Value.Date : null;
                DateTime? tDate = chkDateFilter.Checked ? dtpTo.Value.Date : null;

                var list = _payablesService.GetAllPaymentsHistory(CurrentBranch, supId, fDate, tDate);
                dgvPayments.Rows.Clear();
                decimal sum = 0m;
                foreach (var p in list)
                {
                    dgvPayments.Rows.Add(
                        p.PaymentDate.ToString("ddd dd/MM/yyyy HH:mm:ss", EsCulture),
                        p.EntryId,
                        string.IsNullOrWhiteSpace(p.InvoiceNumber) ? "—" : p.InvoiceNumber,
                        p.SupplierName,
                        $"{DbConfig.CurrencySymbol} {p.Amount:N2}",
                        p.Method,
                        p.Reference,
                        p.PaidByName,
                        p.Notes
                    );
                    sum += p.Amount;
                }
                lblPaymentsTotal.Text = $"Total abonado en consulta: {DbConfig.CurrencySymbol} {sum:N2} ({list.Count} movimiento(s))";
            }
            catch (Exception ex)
            {
                MessageBox.Show(DbConfig.FormatError(ex, "Error al cargar historial de pagos"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();

                    if (res.message.Contains("liquidada", StringComparison.OrdinalIgnoreCase))
                    {
                        if (MessageBox.Show($"{res.message}\n\n¿Desea imprimir o previsualizar el Comprobante de Liquidación?",
                            "Factura Liquidada", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                        {
                            PrintPayableReceiptById(sel.EntryId);
                        }
                    }
                    else
                    {
                        MessageBox.Show(res.message, "Éxito", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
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

        private void ShowPayableDetailModal()
        {
            var sel = GetSelected();
            if (sel == null) return;

            var list = _payablesService.GetPaymentsForEntry(sel.EntryId);
            string stText = sel.IsOverdue ? "VENCIDA" : sel.DisplayStatus.ToUpperInvariant();
            Color stColor = sel.IsOverdue
                ? Color.FromArgb(220, 38, 38)
                : (sel.PaymentStatus == "Pagada" ? Color.FromArgb(5, 150, 105)
                : (sel.PaymentStatus == "Parcial" ? Color.FromArgb(37, 99, 235) : Color.FromArgb(217, 119, 6)));

            using var dlg = new Form
            {
                Text = $"Detalle de Cuenta — Factura {(string.IsNullOrWhiteSpace(sel.InvoiceNumber) ? $"#{sel.EntryId}" : sel.InvoiceNumber)}",
                ClientSize = new Size(790, 540),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.FromArgb(248, 250, 252),
                Font = new Font("Segoe UI", 9.5f)
            };

            var pnlInfo = new Panel
            {
                Dock = DockStyle.Top,
                Height = 185,
                BackColor = Color.White,
                Padding = new Padding(16, 12, 16, 12)
            };

            var lblHeader = new Label
            {
                Text = $"Factura: {(string.IsNullOrWhiteSpace(sel.InvoiceNumber) ? "—" : sel.InvoiceNumber)}   |   Entrada #{sel.EntryId}   |   Pedido #{sel.OrderId}",
                Location = new Point(16, 12),
                AutoSize = true,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42)
            };

            var lblBadge = new Label
            {
                Text = stText,
                Location = new Point(650, 12),
                Size = new Size(120, 26),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = stColor,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };

            string detailText =
                $"Proveedor: {sel.SupplierName}   |   Sucursal: {sel.Branch}\n" +
                $"Día, Fecha y Hora de Entrada: {sel.EntryDate.ToString("dddd dd 'de' MMMM 'de' yyyy, hh:mm:ss tt", EsCulture)}\n" +
                $"Vencimiento: {(sel.DueDate.HasValue ? sel.DueDate.Value.ToString("dddd dd/MM/yyyy", EsCulture) : "—")} ({sel.CreditDays} días de crédito)\n" +
                $"Autorizó la Entrada: {sel.AuthorizedByName}   |   Recibió: {sel.ReceivedByName}\n" +
                $"Notas: {(string.IsNullOrWhiteSpace(sel.Notes) ? "Sin observaciones" : sel.Notes)}";

            var lblDetails = new Label
            {
                Text = detailText,
                Location = new Point(16, 44),
                Size = new Size(754, 96),
                Font = new Font("Segoe UI", 9.2f),
                ForeColor = Color.FromArgb(51, 65, 85)
            };

            var lblMoney = new Label
            {
                Text = $"Total Factura: {DbConfig.CurrencySymbol} {sel.TotalAmount:N2}     |     Total Abonado: {DbConfig.CurrencySymbol} {sel.PaidAmount:N2}     |     Saldo Pendiente: {DbConfig.CurrencySymbol} {sel.Balance:N2}",
                Location = new Point(16, 148),
                Size = new Size(754, 26),
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = sel.Balance > 0 ? Color.FromArgb(30, 58, 138) : Color.FromArgb(5, 150, 105)
            };

            pnlInfo.Controls.AddRange(new Control[] { lblHeader, lblBadge, lblDetails, lblMoney });

            var pnlGrid = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 8, 12, 8) };
            var lblGridTitle = new Label
            {
                Text = $"Historial de Abonos / Pagos / Notas de Crédito ({list.Count})",
                Dock = DockStyle.Top,
                Height = 26,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };

            var g = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Color.White,
                RowTemplate = { Height = 28 },
                Font = new Font("Segoe UI", 9f)
            };
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            g.EnableHeadersVisualStyles = false;
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Día / Fecha y Hora", FillWeight = 22 });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Monto", FillWeight = 13, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Método", FillWeight = 15 });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Referencia", FillWeight = 16 });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Autorizó", FillWeight = 16 });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Notas", FillWeight = 18 });

            foreach (var p in list)
            {
                g.Rows.Add(
                    p.PaymentDate.ToString("ddd dd/MM/yyyy HH:mm:ss", EsCulture),
                    $"{DbConfig.CurrencySymbol} {p.Amount:N2}",
                    p.PaymentMethod,
                    p.Reference,
                    p.PaidByName,
                    p.Notes
                );
            }

            pnlGrid.Controls.Add(g);
            pnlGrid.Controls.Add(lblGridTitle);

            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 52,
                BackColor = Color.White,
                Padding = new Padding(12, 8, 12, 8)
            };

            var btnClose = new Button
            {
                Text = "Cerrar",
                Location = new Point(660, 8),
                Size = new Size(110, 34),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                DialogResult = DialogResult.Cancel
            };
            btnClose.FlatAppearance.BorderSize = 0;

            var btnDlgPrint = new Button
            {
                Text = "🖨️ Imprimir / Reimprimir Comprobante",
                Location = new Point(380, 8),
                Size = new Size(265, 34),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnDlgPrint.FlatAppearance.BorderSize = 0;
            btnDlgPrint.Click += (s, e) => PrintPayableReceiptById(sel.EntryId, sel);

            pnlBottom.Controls.Add(btnDlgPrint);
            pnlBottom.Controls.Add(btnClose);

            if (sel.Balance > 0)
            {
                var btnDlgPay = new Button
                {
                    Text = "Registrar Abono",
                    Location = new Point(16, 8),
                    Size = new Size(145, 34),
                    BackColor = Color.FromArgb(16, 185, 129),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnDlgPay.FlatAppearance.BorderSize = 0;
                btnDlgPay.Click += (s, e) =>
                {
                    dlg.Close();
                    OpenPaymentDialog();
                };
                pnlBottom.Controls.Add(btnDlgPay);
            }

            dlg.Controls.Add(pnlGrid);
            dlg.Controls.Add(pnlBottom);
            dlg.Controls.Add(pnlInfo);
            dlg.CancelButton = btnClose;
            dlg.ShowDialog(this);
        }

        private void PrintPayableReceiptById(long entryId, SupplierPayableDto? fallback = null)
        {
            try
            {
                var updated = _payablesService.GetPayables(CurrentBranch, null, "Todos")
                    .FirstOrDefault(x => x.EntryId == entryId) ?? fallback;
                if (updated == null)
                {
                    MessageBox.Show("No se encontró la cuenta por pagar para imprimir.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                var payments = _payablesService.GetPaymentsForEntry(entryId);
                ReportPrinter.PreviewPayableLiquidation(updated, payments);
            }
            catch (Exception ex)
            {
                MessageBox.Show(DbConfig.FormatError(ex, "Error al generar comprobante"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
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
                Text = $"Devolución para \"{sel.SupplierName}\" (Debe coincidir exactamente con el saldo: {DbConfig.CurrencySymbol} {sel.Balance:N2}):",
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
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();

                    if (res.message.Contains("liquidada", StringComparison.OrdinalIgnoreCase))
                    {
                        if (MessageBox.Show($"{res.message}\n\n¿Desea imprimir o previsualizar el Comprobante de Liquidación?",
                            "Nota de Crédito Aplicada", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                        {
                            PrintPayableReceiptById(sel.EntryId);
                        }
                    }
                    else
                    {
                        MessageBox.Show(res.message, "Nota de Crédito Aplicada", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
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
