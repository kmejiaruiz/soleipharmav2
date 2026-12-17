using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SoleipharmaWin.Database;
using SoleipharmaWin.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Views
{
    public class GoodsEntryControl : UserControl
    {
        private readonly ProductOrderService _orderService = new();
        private readonly BranchService _branchService = new();
        private readonly ProductService _productService = new();
        private readonly GoodsEntryService _entryService = new();

        // --- Tab Control ---
        private TabControl tabMain = null!;
        private TabPage tabNueva = null!;
        private TabPage tabHistorial = null!;

        // --- Tab Nueva Entrada ---
        private Button btnOpenOrderSearch = null!;
        private Label lblSelectedOrder = null!;
        private Label lblEntryStatus = null!;
        private DateTimePicker dtpBoletaDate = null!;
        private TextBox txtOrderDate = null!;
        private TextBox txtEntryBranch = null!;
        private Button btnClearEntry = null!;

        private ComboBox cboSupplier = null!;
        private TextBox txtInvoice = null!;
        private ComboBox cboPayCondition = null!;
        private Label lblCreditDays = null!;
        private NumericUpDown nudCreditDays = null!;
        private TextBox txtNotes = null!;

        private TextBox txtSearchProd = null!;
        private TextBox txtCost = null!;
        private NumericUpDown nudQtyFact = null!;
        private NumericUpDown nudQtyRec = null!;
        private NumericUpDown nudDiscPct = null!;
        private NumericUpDown nudGlobalDisc = null!;
        private CheckBox chkByPackage = null!;
        private Button btnAddItem = null!;

        private DataGridView dgvItems = null!;

        private Label lblSubtotalVal = null!;
        private Label lblTaxVal = null!;
        private Label lblTotal = null!;
        private Button btnCostos = null!;
        private Button btnAplicar = null!;
        private Button btnVerBoleta = null!;

        // --- Tab Historial ---
        private DataGridView dgvHistory = null!;
        private Button btnRefreshHistory = null!;

        private Product? _selectedProduct = null;
        private readonly List<GoodsEntryItemDto> _items = new();
        private long _currentOrderId = 0;
        private readonly Dictionary<long, int> _originalOrderQtyByProduct = new();
        private readonly Dictionary<long, int> _previouslyReceivedByProduct = new();

        private decimal _invoiceSubtotal = 0;
        private decimal _invoiceTax = 0;
        private bool _costosVerificados = false;
        private bool _entradaGuardada = false;

        private long _lastSavedEntryId = 0;
        private long _lastSavedOrderId = 0;
        private string _lastSavedInvoice = "";
        private string _lastSavedSupplier = "";
        private DateTime _lastSavedDate;
        private string _lastSavedAdmin = "";
        private decimal _lastSavedSubtotal;
        private decimal _lastSavedTax;
        private decimal _lastSavedTotal;
        private long _lastDebitNoteId = 0;
        private string _lastDebitNoteType = "";
        private decimal _lastDebitNoteAmount = 0;
        private List<GoodsEntryItemDto> _lastSavedItems = new();

        private string _currentBranch = "Principal";
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch
        {
            get => _currentBranch;
            set
            {
                _currentBranch = string.IsNullOrWhiteSpace(value) ? "Principal" : value;
                if (txtEntryBranch != null)
                    txtEntryBranch.Text = _currentBranch;
            }
        }

        private static bool IsSuperAdmin =>
            AuthService.CurrentUser?.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;

        public GoodsEntryControl()
        {
            InitializeComponent();
            LoadSuppliers();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (tabMain.SelectedTab == tabNueva)
            {
                switch (keyData)
                {
                    case Keys.F2:
                        OpenAppliedOrderModal();
                        return true;
                    case Keys.F3:
                        if (btnCostos.Enabled) OpenCostComparisonModal();
                        return true;
                    case Keys.F4:
                        if (btnAplicar.Enabled) SaveGoodsEntry();
                        return true;
                    case Keys.F5:
                        if (btnVerBoleta.Enabled) ShowSavedReceipt();
                        return true;
                    case Keys.F6:
                        txtSearchProd.Focus();
                        return true;
                    case Keys.F9:
                        ClearForm();
                        return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            // ═══════════════════════════════════════════════════════════
            // TAB CONTROL PRINCIPAL
            // ═══════════════════════════════════════════════════════════
            tabMain = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold)
            };

            tabNueva = new TabPage("📦 Nueva Entrada");
            tabNueva.BackColor = Color.FromArgb(245, 247, 250);
            tabNueva.Padding = new Padding(0);

            tabHistorial = new TabPage("📋 Historial de Entradas");
            tabHistorial.BackColor = Color.FromArgb(245, 247, 250);
            tabHistorial.Padding = new Padding(8);

            tabMain.TabPages.Add(tabNueva);
            tabMain.TabPages.Add(tabHistorial);
            tabMain.SelectedIndexChanged += (s, e) =>
            {
                if (tabMain.SelectedTab == tabHistorial) LoadHistory();
            };

            BuildNuevaEntradaTab();
            BuildHistorialTab();

            this.Controls.Add(tabMain);
        }

        // ═══════════════════════════════════════════════════════════
        // TAB 1: NUEVA ENTRADA
        // ═══════════════════════════════════════════════════════════

        private void BuildNuevaEntradaTab()
        {
            // --- 1. Fila: Buscar Pedido + Estado + Fechas ---
            var pnlOrder = new Panel
            {
                Dock = DockStyle.Top,
                Height = 48,
                BackColor = Color.FromArgb(239, 246, 255)
            };
            pnlOrder.Paint += (s, e) =>
            {
                using var p = new Pen(Color.FromArgb(219, 234, 254));
                e.Graphics.DrawLine(p, 0, pnlOrder.Height - 1, pnlOrder.Width, pnlOrder.Height - 1);
            };

            var flpOrder = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(8, 7, 118, 4),
                BackColor = Color.Transparent
            };

            btnOpenOrderSearch = new Button
            {
                Text = "F2 Buscar Pedido",
                Size = new Size(140, 32),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 10, 0)
            };
            btnOpenOrderSearch.FlatAppearance.BorderSize = 0;
            btnOpenOrderSearch.Click += (s, e) => OpenAppliedOrderModal();

            lblSelectedOrder = new Label
            {
                Text = "Sin pedido seleccionado.",
                AutoSize = true,
                Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139),
                Margin = new Padding(0, 7, 14, 0)
            };

            var lblStTitle = new Label { Text = "Estado:", AutoSize = true, Font = new Font("Segoe UI", 8.8f), Margin = new Padding(0, 7, 4, 0) };
            lblEntryStatus = new Label
            {
                Text = "SIN PEDIDO",
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(6, 3, 6, 3),
                Margin = new Padding(0, 4, 14, 0)
            };

            var lblBolDate = new Label { Text = "Fecha Boleta:", AutoSize = true, Font = new Font("Segoe UI", 8.8f), Margin = new Padding(0, 7, 4, 0) };
            dtpBoletaDate = new DateTimePicker
            {
                Width = 104,
                Format = DateTimePickerFormat.Short,
                Value = DateTime.Today,
                Font = new Font("Segoe UI", 8.8f),
                Margin = new Padding(0, 3, 12, 0)
            };

            var lblOrdDate = new Label { Text = "Fecha Orden:", AutoSize = true, Font = new Font("Segoe UI", 8.8f), Margin = new Padding(0, 7, 4, 0) };
            txtOrderDate = new TextBox
            {
                Width = 88,
                ReadOnly = true,
                BackColor = Color.White,
                Text = "—",
                TextAlign = HorizontalAlignment.Center,
                Font = new Font("Segoe UI", 8.8f),
                Margin = new Padding(0, 3, 0, 0)
            };

            flpOrder.Controls.AddRange(new Control[]
            {
                btnOpenOrderSearch, lblSelectedOrder, lblStTitle, lblEntryStatus, lblBolDate, dtpBoletaDate, lblOrdDate, txtOrderDate
            });

            btnClearEntry = new Button
            {
                Text = "F9 Limpiar",
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Size = new Size(100, 32),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(100, 116, 139),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnClearEntry.Click += (s, e) => ClearForm();

            pnlOrder.Controls.Add(flpOrder);
            pnlOrder.Controls.Add(btnClearEntry);
            btnClearEntry.BringToFront();
            pnlOrder.Resize += (s, e) => { btnClearEntry.Location = new Point(pnlOrder.Width - 112, 8); };

            // --- 2. Fila: Sucursal + Proveedor + Factura + Pago + Observaciones ---
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.White
            };
            pnlHeader.Paint += (s, e) =>
            {
                using var p = new Pen(Color.FromArgb(226, 232, 240));
                e.Graphics.DrawLine(p, 0, pnlHeader.Height - 1, pnlHeader.Width, pnlHeader.Height - 1);
            };

            var flpHeader = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(8, 6, 8, 4),
                BackColor = Color.Transparent
            };

            var lblBranch = new Label { Text = "Sucursal:", AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Margin = new Padding(0, 5, 4, 0) };
            txtEntryBranch = new TextBox
            {
                Width = 148,
                ReadOnly = true,
                Text = _currentBranch,
                BackColor = Color.FromArgb(239, 246, 255),
                ForeColor = Color.FromArgb(30, 58, 138),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Margin = new Padding(0, 2, 12, 0)
            };

            var lblSup = new Label { Text = "Proveedor:", AutoSize = true, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 5, 4, 0) };
            cboSupplier = new ComboBox
            {
                Width = 175,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9f),
                Margin = new Padding(0, 2, 12, 0),
                Enabled = false
            };

            var lblInv = new Label { Text = "Nº Factura:", AutoSize = true, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 5, 4, 0) };
            txtInvoice = new TextBox { Width = 115, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 2, 12, 0) };

            var lblPay = new Label { Text = "Pago:", AutoSize = true, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 5, 4, 0) };
            cboPayCondition = new ComboBox { Width = 92, DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 2, 10, 0) };
            cboPayCondition.Items.AddRange(new object[] { "Contado", "Crédito" });
            cboPayCondition.SelectedIndex = 0;

            lblCreditDays = new Label { Text = "Días:", AutoSize = true, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 5, 4, 0), Visible = false };
            nudCreditDays = new NumericUpDown { Width = 58, Minimum = 1, Maximum = 365, Value = 30, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 2, 12, 0), Visible = false };
            cboPayCondition.SelectedIndexChanged += (s, e) =>
            {
                bool isCredit = cboPayCondition.SelectedItem?.ToString() == "Crédito";
                lblCreditDays.Visible = isCredit;
                nudCreditDays.Visible = isCredit;
            };

            var lblNote = new Label { Text = "Notas:", AutoSize = true, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 5, 4, 0) };
            txtNotes = new TextBox
            {
                Width = 220,
                Font = new Font("Segoe UI", 9f),
                Margin = new Padding(0, 2, 0, 0)
            };

            flpHeader.Controls.AddRange(new Control[] { lblBranch, txtEntryBranch, lblSup, cboSupplier, lblInv, txtInvoice, lblPay, cboPayCondition, lblCreditDays, nudCreditDays, lblNote, txtNotes });
            pnlHeader.Controls.Add(flpHeader);

            // --- 3. Fila: Producto Extra (F6) ---
            var pnlAdd = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.FromArgb(248, 250, 252)
            };
            pnlAdd.Paint += (s, e) =>
            {
                using var p = new Pen(Color.FromArgb(226, 232, 240));
                e.Graphics.DrawLine(p, 0, pnlAdd.Height - 1, pnlAdd.Width, pnlAdd.Height - 1);
            };

            var flpAdd = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(8, 6, 8, 4),
                BackColor = Color.Transparent
            };

            var lblP = new Label { Text = "Producto (F6):", AutoSize = true, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 5, 4, 0) };
            txtSearchProd = new TextBox { Width = 185, Font = new Font("Segoe UI", 9f), PlaceholderText = "Código o nombre...", Margin = new Padding(0, 2, 4, 0) };
            txtSearchProd.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SearchProduct(); } };

            var btnFind = new Button { Text = "🔍", Size = new Size(30, 26), FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 1, 10, 0) };
            btnFind.Click += (s, e) => SearchProduct();

            var lblC = new Label { Text = "Costo:", AutoSize = true, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 5, 4, 0) };
            txtCost = new TextBox
            {
                Width = 72,
                Font = new Font("Segoe UI", 9f),
                ReadOnly = true,
                BackColor = Color.FromArgb(241, 245, 249),
                Margin = new Padding(0, 2, 10, 0)
            };

            var lblF = new Label { Text = "Fact:", AutoSize = true, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 5, 4, 0) };
            nudQtyFact = new NumericUpDown { Width = 58, Minimum = 1, Maximum = 99999, Value = 1, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 2, 10, 0) };

            var lblR = new Label { Text = "Rec:", AutoSize = true, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 5, 4, 0) };
            nudQtyRec = new NumericUpDown { Width = 58, Minimum = 0, Maximum = 99999, Value = 1, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 2, 10, 0) };

            var lblDisc = new Label { Text = "Desc%:", AutoSize = true, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 5, 4, 0) };
            nudDiscPct = new NumericUpDown { Width = 58, Minimum = 0, Maximum = 100, DecimalPlaces = 1, Value = 0, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 2, 10, 0) };

            btnAddItem = new Button
            {
                Text = "+ Agregar",
                Size = new Size(90, 28),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 8, 0)
            };
            btnAddItem.FlatAppearance.BorderSize = 0;
            btnAddItem.Click += (s, e) => AddItemToList();

            chkByPackage = new CheckBox
            {
                Text = "Por empaque",
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(37, 99, 235),
                Margin = new Padding(0, 4, 0, 0),
                Visible = false
            };

            flpAdd.Controls.AddRange(new Control[] { lblP, txtSearchProd, btnFind, lblC, txtCost, lblF, nudQtyFact, lblR, nudQtyRec, lblDisc, nudDiscPct, btnAddItem, chkByPackage });
            pnlAdd.Controls.Add(flpAdd);

            // --- 4. Panel Inferior Moderno: Totales desglosados + Botones F3 / F4 / F5 ---
            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 62,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(12, 8, 12, 8)
            };

            var flpBottomLeft = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 6, 0, 0)
            };

            var lblSubTitle = new Label
            {
                Text = "Subtotal:",
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(148, 163, 184),
                Margin = new Padding(0, 7, 4, 0)
            };
            lblSubtotalVal = new Label
            {
                Text = "C$ 0.00",
                AutoSize = true,
                Font = new Font("Segoe UI", 9.8f, FontStyle.Bold),
                ForeColor = Color.White,
                Margin = new Padding(0, 5, 16, 0)
            };

            var lblGDisc = new Label
            {
                Text = "Desc.%:",
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(148, 163, 184),
                Margin = new Padding(0, 7, 4, 0)
            };
            nudGlobalDisc = new NumericUpDown
            {
                Width = 58,
                Minimum = 0,
                Maximum = 100,
                DecimalPlaces = 1,
                Value = 0,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Margin = new Padding(0, 4, 16, 0)
            };
            nudGlobalDisc.ValueChanged += (s, e) => RefreshGrid();

            var lblTaxTitle = new Label
            {
                Text = "Impuesto:",
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(148, 163, 184),
                Margin = new Padding(0, 7, 4, 0)
            };
            lblTaxVal = new Label
            {
                Text = "C$ 0.00",
                AutoSize = true,
                Font = new Font("Segoe UI", 9.8f, FontStyle.Bold),
                ForeColor = Color.White,
                Margin = new Padding(0, 5, 18, 0)
            };

            var lblTotTitle = new Label
            {
                Text = "TOTAL:",
                AutoSize = true,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.FromArgb(147, 197, 253),
                Margin = new Padding(0, 6, 6, 0)
            };
            lblTotal = new Label
            {
                Text = "C$ 0.00",
                AutoSize = true,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = Color.FromArgb(52, 211, 153),
                Margin = new Padding(0, 2, 0, 0)
            };

            flpBottomLeft.Controls.AddRange(new Control[]
            {
                lblSubTitle, lblSubtotalVal, lblGDisc, nudGlobalDisc, lblTaxTitle, lblTaxVal, lblTotTitle, lblTotal
            });

            var flpActionBtns = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            btnVerBoleta = new Button
            {
                Text = "F5 Ver Boleta",
                Size = new Size(124, 36),
                BackColor = Color.FromArgb(148, 163, 184),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Enabled = false,
                Margin = new Padding(8, 0, 0, 0)
            };
            btnVerBoleta.FlatAppearance.BorderSize = 0;
            btnVerBoleta.Click += (s, e) => ShowSavedReceipt();

            btnAplicar = new Button
            {
                Text = "F4 Aplicar",
                Size = new Size(116, 36),
                BackColor = Color.FromArgb(148, 163, 184),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Enabled = false,
                Margin = new Padding(8, 0, 0, 0)
            };
            btnAplicar.FlatAppearance.BorderSize = 0;
            btnAplicar.Click += (s, e) => SaveGoodsEntry();

            btnCostos = new Button
            {
                Text = "F3 Facturas",
                Size = new Size(116, 36),
                BackColor = Color.FromArgb(148, 163, 184),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Enabled = false,
                Margin = new Padding(0)
            };
            btnCostos.FlatAppearance.BorderSize = 0;
            btnCostos.Click += (s, e) => OpenCostComparisonModal();

            flpActionBtns.Controls.AddRange(new Control[] { btnVerBoleta, btnAplicar, btnCostos });

            pnlBottom.Controls.Add(flpBottomLeft);
            pnlBottom.Controls.Add(flpActionBtns);

            // --- 5. Grilla Central ---
            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 4, 8, 4) };

            dgvItems = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.CellSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 30 },
                Font = new Font("Segoe UI", 9f)
            };
            dgvItems.DefaultCellStyle.Padding = new Padding(2);
            dgvItems.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvItems.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvItems.ColumnHeadersHeight = 32;
            dgvItems.EnableHeadersVisualStyles = false;

            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ID", Name = "colId", FillWeight = 6, ReadOnly = true });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", Name = "colCode", FillWeight = 15, ReadOnly = true });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", Name = "colName", FillWeight = 28, ReadOnly = true });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Pedida", Name = "colQtyOrd", FillWeight = 9, ReadOnly = true });

            var colFact = new DataGridViewTextBoxColumn { HeaderText = "Facturada ✏", Name = "colQtyFact", FillWeight = 10 };
            colFact.DefaultCellStyle.BackColor = Color.FromArgb(240, 249, 255);
            dgvItems.Columns.Add(colFact);

            var colRec = new DataGridViewTextBoxColumn { HeaderText = "Recibida ✏", Name = "colQtyRec", FillWeight = 8 };
            colRec.DefaultCellStyle.BackColor = Color.FromArgb(240, 253, 244);
            dgvItems.Columns.Add(colRec);

            var colDisc = new DataGridViewTextBoxColumn { HeaderText = "Desc % ✏", Name = "colDiscPct", FillWeight = 7 };
            colDisc.DefaultCellStyle.BackColor = Color.FromArgb(254, 249, 195);
            dgvItems.Columns.Add(colDisc);

            var colBatch = new DataGridViewTextBoxColumn { HeaderText = "Lote ✏", Name = "colBatch", FillWeight = 10 };
            colBatch.DefaultCellStyle.BackColor = Color.FromArgb(254, 249, 195);
            dgvItems.Columns.Add(colBatch);

            var colExpiry = new DataGridViewTextBoxColumn { HeaderText = "Vence (dd/MM/yyyy) ✏", Name = "colExpiry", FillWeight = 13 };
            colExpiry.DefaultCellStyle.BackColor = Color.FromArgb(254, 249, 195);
            dgvItems.Columns.Add(colExpiry);

            var colCost = new DataGridViewTextBoxColumn
            {
                HeaderText = "Costo Unit. 🔒",
                Name = "colCost",
                FillWeight = 10,
                ReadOnly = true
            };
            colCost.DefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            dgvItems.Columns.Add(colCost);
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Subtotal", Name = "colSubtotal", FillWeight = 11, ReadOnly = true });

            var colDel = new DataGridViewButtonColumn { HeaderText = "", Name = "colDelete", Text = "✕", UseColumnTextForButtonValue = true, FillWeight = 5 };
            dgvItems.Columns.Add(colDel);

            dgvItems.CellEndEdit += DgvItems_CellEndEdit;
            dgvItems.CellContentClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == dgvItems.Columns["colDelete"]!.Index)
                {
                    _items.RemoveAt(e.RowIndex);
                    OnItemsChanged();
                }
            };

            pnlCenter.Controls.Add(dgvItems);

            // --- Agregar al tab en orden ---
            tabNueva.Controls.Add(pnlCenter);
            tabNueva.Controls.Add(pnlBottom);
            tabNueva.Controls.Add(pnlAdd);
            tabNueva.Controls.Add(pnlHeader);
            tabNueva.Controls.Add(pnlOrder);
        }

        // ═══════════════════════════════════════════════════════════
        // TAB 2: HISTORIAL DE ENTRADAS
        // ═══════════════════════════════════════════════════════════

        private void BuildHistorialTab()
        {
            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 42 };

            var lblTitle = new Label
            {
                Text = "📋 Entradas de Mercadería Registradas",
                Location = new Point(5, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };

            btnRefreshHistory = new Button
            {
                Text = "Actualizar",
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Size = new Size(115, 30),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnRefreshHistory.FlatAppearance.BorderSize = 0;
            btnRefreshHistory.Click += (s, e) => LoadHistory();

            pnlTop.Controls.AddRange(new Control[] { lblTitle, btnRefreshHistory });
            pnlTop.Resize += (s, e) => { btnRefreshHistory.Location = new Point(pnlTop.Width - 125, 5); };

            dgvHistory = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 30 },
                Font = new Font("Segoe UI", 9f)
            };
            dgvHistory.DefaultCellStyle.Padding = new Padding(2);
            dgvHistory.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvHistory.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvHistory.ColumnHeadersHeight = 32;
            dgvHistory.EnableHeadersVisualStyles = false;

            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ID", Name = "hId", FillWeight = 5 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Pedido #", Name = "hOrder", FillWeight = 7 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nº Factura", Name = "hInvoice", FillWeight = 10 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Proveedor", Name = "hSupplier", FillWeight = 14 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sucursal", Name = "hBranch", FillWeight = 10 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Total Sist.", Name = "hSysTotal", FillWeight = 10 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Total Fact.", Name = "hInvTotal", FillWeight = 10 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Autorizado", Name = "hAdmin", FillWeight = 11 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha", Name = "hDate", FillWeight = 11 });

            var colBtnReceipt = new DataGridViewButtonColumn
            {
                HeaderText = "Boleta",
                Name = "hBtnReceipt",
                Text = "📄 Ver Boleta",
                UseColumnTextForButtonValue = true,
                FillWeight = 9
            };
            dgvHistory.Columns.Add(colBtnReceipt);

            var colBtnDebit = new DataGridViewButtonColumn
            {
                HeaderText = "Nota Débito",
                Name = "hBtnDebit",
                UseColumnTextForButtonValue = false,
                FillWeight = 10
            };
            dgvHistory.Columns.Add(colBtnDebit);

            dgvHistory.CellContentClick += DgvHistory_CellContentClick;

            tabHistorial.Controls.Add(dgvHistory);
            tabHistorial.Controls.Add(pnlTop);
        }

        private void DgvHistory_CellContentClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            long entryId = Convert.ToInt64(dgvHistory.Rows[e.RowIndex].Cells["hId"].Value);

            if (e.ColumnIndex == dgvHistory.Columns["hBtnReceipt"]!.Index)
            {
                var data = _entryService.LoadEntryById(entryId);
                if (!data.found)
                {
                    MessageBox.Show("No se pudo cargar la boleta.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                using var dlg = new GoodsEntryReceiptDialog(
                    data.entryId, data.orderId, data.invoiceNumber, data.supplierName,
                    data.branch, data.date, data.receivedBy, data.authorizedBy,
                    data.subtotal, data.tax, data.total,
                    data.debitNoteId, data.debitNoteType, data.debitNoteAmount, data.items
                );
                dlg.ShowDialog();
            }
            else if (e.ColumnIndex == dgvHistory.Columns["hBtnDebit"]!.Index)
            {
                var dn = _entryService.LoadDebitNote(entryId);
                if (!dn.found) return; // No tiene nota de débito

                using var dlg = new DebitNoteDialog(
                    dn.id, entryId, dn.orderId, dn.supplierName, dn.branch,
                    dn.invoiceTotal, dn.systemTotal, dn.type, dn.costDiff, dn.qtyExtra,
                    dn.totalAmount, dn.details, dn.createdBy, dn.date
                );
                dlg.ShowDialog();
            }
        }

        public void LoadHistory()
        {
            dgvHistory.Rows.Clear();
            try
            {
                using var conn = Database.DbConfig.GetConnection();
                string sql = @"
                    SELECT ge.id, ge.order_id, ge.invoice_number,
                           COALESCE(s.name, 'N/A') AS supplier_name,
                           ge.branch,
                           ge.system_total,
                           ROUND(ge.invoice_subtotal + ge.invoice_tax, 2) AS invoice_total,
                           COALESCE(u.username, 'N/A') AS admin_name,
                           ge.created_at,
                           (SELECT dn.id FROM debit_notes dn WHERE dn.goods_entry_id = ge.id LIMIT 1) AS debit_note_id
                    FROM goods_entries ge
                    LEFT JOIN suppliers s ON ge.supplier_id = s.id
                    LEFT JOIN users u ON ge.created_by = u.id
                    WHERE ge.branch = @branch
                    ORDER BY ge.id DESC
                    LIMIT 100;";

                using var cmd = new MySqlConnector.MySqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@branch", CurrentBranch);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    bool hasDebit = reader["debit_note_id"] != DBNull.Value;
                    string debitLabel = hasDebit ? $"⚠️ ND #{reader["debit_note_id"]}" : "—";

                    int idx = dgvHistory.Rows.Add(
                        reader["id"],
                        $"#{reader["order_id"]}",
                        reader["invoice_number"]?.ToString() ?? "",
                        reader["supplier_name"],
                        reader["branch"]?.ToString() ?? "",
                        $"C$ {Convert.ToDecimal(reader["system_total"]):N2}",
                        $"C$ {Convert.ToDecimal(reader["invoice_total"]):N2}",
                        reader["admin_name"],
                        Convert.ToDateTime(reader["created_at"]).ToString("dd/MM/yyyy HH:mm"),
                        "📄 Ver Boleta",
                        debitLabel
                    );

                    if (hasDebit)
                    {
                        dgvHistory.Rows[idx].Cells["hBtnDebit"].Style.BackColor = Color.FromArgb(254, 226, 226);
                        dgvHistory.Rows[idx].Cells["hBtnDebit"].Style.ForeColor = Color.FromArgb(185, 28, 28);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(Database.DbConfig.FormatError(ex, "Error al cargar historial"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ═══════════════════════════════════════════════════════════
        // GESTIÓN DEL ESTADO DE LOS BOTONES
        // ═══════════════════════════════════════════════════════════

        private void OnItemsChanged()
        {
            _costosVerificados = false;
            _entradaGuardada = false;
            RefreshGrid();
            UpdateButtonStates();
        }

        private void UpdateButtonStates()
        {
            bool tieneItems = _items.Count > 0 && _currentOrderId > 0;

            btnCostos.Enabled = tieneItems;
            btnCostos.BackColor = tieneItems
                ? Color.FromArgb(14, 165, 233)
                : Color.FromArgb(148, 163, 184);

            btnAplicar.Enabled = tieneItems && _costosVerificados;
            btnAplicar.BackColor = btnAplicar.Enabled
                ? Color.FromArgb(16, 185, 129)
                : Color.FromArgb(148, 163, 184);

            btnVerBoleta.Enabled = _entradaGuardada && _lastSavedEntryId > 0;
            btnVerBoleta.BackColor = btnVerBoleta.Enabled
                ? Color.FromArgb(99, 102, 241)
                : Color.FromArgb(148, 163, 184);

            if (lblEntryStatus != null)
            {
                if (_entradaGuardada)
                {
                    lblEntryStatus.Text = "APLICADO";
                    lblEntryStatus.ForeColor = Color.FromArgb(5, 150, 105);
                }
                else if (tieneItems && _costosVerificados)
                {
                    lblEntryStatus.Text = "CALCULADO";
                    lblEntryStatus.ForeColor = Color.FromArgb(37, 99, 235);
                }
                else if (tieneItems)
                {
                    lblEntryStatus.Text = "PENDIENTE";
                    lblEntryStatus.ForeColor = Color.FromArgb(217, 119, 6);
                }
                else
                {
                    lblEntryStatus.Text = "SIN PEDIDO";
                    lblEntryStatus.ForeColor = Color.FromArgb(71, 85, 105);
                }
            }
        }

        // ═══════════════════════════════════════════════════════════
        // PROVEEDORES
        // ═══════════════════════════════════════════════════════════

        public void LoadSuppliers()
        {
            try
            {
                var suppliers = _branchService.GetAllSuppliers();
                cboSupplier.Items.Clear();
                foreach (var sup in suppliers) cboSupplier.Items.Add(sup);
            }
            catch { }
        }

        public void LoadAppliedOrders() { }

        // ═══════════════════════════════════════════════════════════
        // F2: BUSCAR PEDIDO
        // ═══════════════════════════════════════════════════════════

        private void OpenAppliedOrderModal()
        {
            using var dlg = new SelectAppliedOrderDialog(CurrentBranch);
            if (dlg.ShowDialog() == DialogResult.OK && dlg.SelectedOrder != null)
            {
                LoadOrderIntoForm(dlg.SelectedOrder);
            }
        }

        private void LoadOrderIntoForm(ProductOrderDto selectedOrder)
        {
            var order = _orderService.GetOrderWithItems(selectedOrder.Id);
            if (order == null || order.Items.Count == 0)
            {
                MessageBox.Show("El pedido no contiene ítems.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _currentOrderId = order.Id;
            _items.Clear();
            _originalOrderQtyByProduct.Clear();
            _previouslyReceivedByProduct.Clear();
            _costosVerificados = false;
            _entradaGuardada = false;

            foreach (var it in order.Items)
            {
                _originalOrderQtyByProduct[it.ProductId] = _originalOrderQtyByProduct.TryGetValue(it.ProductId, out int cur)
                    ? cur + it.Quantity
                    : it.Quantity;
            }

            try
            {
                foreach (var kv in _entryService.GetPreviouslyReceivedByOrder(order.Id))
                    _previouslyReceivedByProduct[kv.Key] = kv.Value;
            }
            catch { }

            for (int i = 0; i < cboSupplier.Items.Count; i++)
            {
                if (cboSupplier.Items[i] is Supplier s && s.Id == order.SupplierId)
                {
                    cboSupplier.SelectedIndex = i;
                    break;
                }
            }
            cboSupplier.Enabled = false;

            bool isInTransit = string.Equals(order.Status, "in_transit", StringComparison.OrdinalIgnoreCase);
            lblSelectedOrder.Text = isInTransit
                ? $"🚚 Pedido #{order.Id} (EN TRÁNSITO)"
                : $"✅ Pedido #{order.Id}";
            lblSelectedOrder.ForeColor = isInTransit
                ? Color.FromArgb(217, 119, 6)
                : Color.FromArgb(16, 185, 129);
            if (txtOrderDate != null)
                txtOrderDate.Text = order.OrderDate.ToString("dd/MM/yyyy");
            if (dtpBoletaDate != null)
                dtpBoletaDate.Value = DateTime.Today;

            txtNotes.Text = $"Entrada al Pedido #{order.Id}";

            decimal defaultSubtotal = 0;
            foreach (var it in order.Items)
            {
                int prevRec = _previouslyReceivedByProduct.TryGetValue(it.ProductId, out int pr) ? pr : 0;
                int pendingQty = Math.Max(0, it.Quantity - prevRec);

                defaultSubtotal += pendingQty * it.Price;
                _items.Add(new GoodsEntryItemDto
                {
                    ProductId = it.ProductId,
                    Barcode = it.Barcode,
                    ProductName = it.ProductName,
                    QuantityOrdered = it.Quantity,
                    PreviouslyReceived = prevRec,
                    QuantityFactured = pendingQty,
                    QuantityReceived = pendingQty,
                    UnitCost = it.Price,
                    ItemIvaRate = 0.15m,
                    IsOutsideOrder = false
                });
            }

            _invoiceSubtotal = defaultSubtotal;
            _invoiceTax = Math.Round(defaultSubtotal * 0.15m, 2);

            RefreshGrid();
            UpdateButtonStates();
            txtInvoice.Focus();
        }

        // ═══════════════════════════════════════════════════════════
        // F3: COMPARAR COSTOS
        // ═══════════════════════════════════════════════════════════

        private void OpenCostComparisonModal()
        {
            if (_items.Count == 0)
            {
                MessageBox.Show("Seleccione un pedido primero.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            decimal rawSub = _items.Sum(x => x.Subtotal);
            decimal gFactor = 1m - (nudGlobalDisc.Value / 100m);
            decimal sysDiscount = Math.Round(rawSub * (nudGlobalDisc.Value / 100m), 2);
            decimal sysSubtotal = Math.Round(rawSub * gFactor, 2);
            decimal sysTax = Math.Round(_items.Sum(x => x.Tax) * gFactor, 2);
            int qtyExcessCount = _items.Count(x =>
                (x.IsOutsideOrder && x.QuantityReceived > 0) ||
                (!x.IsOutsideOrder && x.QuantityOrdered > 0 && x.QuantityReceived > Math.Max(0, x.QuantityOrdered - x.PreviouslyReceived)));

            using var dlg = new InvoiceCostComparisonDialog(
                sysSubtotal,
                sysTax,
                qtyExcessCount,
                _invoiceSubtotal,
                _invoiceTax,
                txtInvoice.Text.Trim(),
                dtpBoletaDate?.Value ?? DateTime.Today,
                sysDiscount,
                CurrentBranch);
            if (dlg.ShowDialog() == DialogResult.OK)
            {
                _invoiceSubtotal = dlg.InvoiceSubtotal;
                _invoiceTax = dlg.InvoiceTax;
                if (!string.IsNullOrWhiteSpace(dlg.InvoiceNumber))
                    txtInvoice.Text = dlg.InvoiceNumber;
                _costosVerificados = true;
                RefreshGrid();
                UpdateButtonStates();
            }
        }

        // ═══════════════════════════════════════════════════════════
        // F4: APLICAR ENTRADA
        // ═══════════════════════════════════════════════════════════

        private void SaveGoodsEntry()
        {
            if (_currentOrderId <= 0)
            {
                MessageBox.Show("Seleccione un pedido (F2).", "Requerido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (cboSupplier.SelectedItem is not Supplier supplier)
            {
                MessageBox.Show("Proveedor no asignado.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(txtInvoice.Text))
            {
                MessageBox.Show("Ingrese el Nº de factura.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtInvoice.Focus();
                return;
            }
            if (_items.Count == 0)
            {
                MessageBox.Show("No hay productos.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!_costosVerificados)
            {
                MessageBox.Show("Compare los costos primero (F3).", "Costos Pendientes", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int outsideCount = _items.Count(x => x.IsOutsideOrder && x.QuantityReceived > 0);
            if (!ShowConfirmTransitDialog(_currentOrderId, txtInvoice.Text.Trim(), outsideCount, out bool keepInTransit))
            {
                return;
            }

            using var authDialog = new AdminAuthorizationDialog();
            if (authDialog.ShowDialog() != DialogResult.OK || authDialog.AuthorizedAdmin == null)
            {
                MessageBox.Show("Entrada no autorizada.", "Cancelado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var entryDto = new GoodsEntryDto
            {
                OrderId = _currentOrderId,
                InvoiceNumber = txtInvoice.Text.Trim(),
                SupplierId = supplier.Id,
                Branch = CurrentBranch,
                InvoiceSubtotal = _invoiceSubtotal,
                InvoiceTax = _invoiceTax,
                Notes = txtNotes.Text.Trim(),
                CreatedBy = authDialog.AuthorizedAdmin.Id,
                PaymentCondition = cboPayCondition.SelectedItem?.ToString() ?? "Contado",
                CreditDays = cboPayCondition.SelectedItem?.ToString() == "Crédito" ? (int)nudCreditDays.Value : 0,
                GlobalDiscountPercent = nudGlobalDisc.Value,
                KeepInTransit = keepInTransit,
                Items = new List<GoodsEntryItemDto>(_items)
            };

            var costIncreases = _entryService.GetCostIncreases(CurrentBranch, _items);
            var result = _entryService.ProcessGoodsEntry(entryDto, authDialog.AuthorizedAdmin);
            if (result.success)
            {
                _lastSavedEntryId = result.entryId;
                _lastSavedOrderId = _currentOrderId;
                _lastSavedInvoice = txtInvoice.Text.Trim();
                _lastSavedSupplier = supplier.Name;
                _lastSavedDate = DateTime.Now;
                _lastSavedAdmin = authDialog.AuthorizedAdmin.DisplayName;
                _lastSavedSubtotal = _items.Sum(x => x.Subtotal);
                _lastSavedTax = Math.Round(_lastSavedSubtotal * 0.15m, 2);
                _lastSavedTotal = _lastSavedSubtotal + _lastSavedTax;
                _lastDebitNoteId = result.debitNoteId;
                _lastDebitNoteType = result.debitNoteType;
                _lastDebitNoteAmount = result.debitNoteAmount;
                _lastSavedItems = new List<GoodsEntryItemDto>(_items);

                _entradaGuardada = true;
                ClearFormKeepReceipt();

                string doneMsg = keepInTransit
                    ? "✅ Entrada registrada (Pedido mantenido EN TRÁNSITO).\nPresione F5 para ver la boleta."
                    : "✅ Entrada registrada.\nPresione F5 para ver la boleta.";
                if (result.debitNoteId > 0)
                    doneMsg += $"\n\n📋 Se generó automáticamente la Nota de Débito #{result.debitNoteId} por {DbConfig.CurrencySymbol} {result.debitNoteAmount:N2}.";

                MessageBox.Show(doneMsg, "Éxito", MessageBoxButtons.OK, MessageBoxIcon.Information);

                if (costIncreases.Count > 0)
                {
                    if (MessageBox.Show(
                        $"📈 Se detectó aumento de costo en {costIncreases.Count} producto(s) respecto al costo anterior.\n\n¿Deseas revisar y ajustar opcionalmente sus precios de venta ahora?",
                        "Control Opcional de Costos",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question) == DialogResult.Yes)
                    {
                        ShowOptionalPriceAdjustmentModal(costIncreases, authDialog.AuthorizedAdmin);
                    }
                }
            }
            else
            {
                MessageBox.Show(result.message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ShowOptionalPriceAdjustmentModal(
            List<(long ProductId, string ProductName, decimal OldCost, decimal NewCostWithIva, decimal CurrentPrice, decimal TaxPercent)> increases,
            User authorizedAdmin)
        {
            using var dlg = new Form
            {
                Text = "Ajuste Opcional de Precios de Venta por Cambio de Costo",
                ClientSize = new Size(760, 420),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };

            var lblInfo = new Label
            {
                Text = "Edite la columna 'Nuevo Precio Venta ✏' si desea actualizar el precio de venta (puede omitir cerrando):",
                Location = new Point(16, 14),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };

            var grid = new DataGridView
            {
                Location = new Point(16, 44),
                Size = new Size(728, 300),
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Color.White,
                RowTemplate = { Height = 30 }
            };
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            grid.EnableHeadersVisualStyles = false;

            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 36, ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Anterior", FillWeight = 16, ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nuevo Costo c/IVA", FillWeight = 16, ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Precio Actual", FillWeight = 16, ReadOnly = true });
            var colNewPrice = new DataGridViewTextBoxColumn { HeaderText = "Nuevo Precio Venta ✏", Name = "colNewPrice", FillWeight = 16 };
            colNewPrice.DefaultCellStyle.BackColor = Color.FromArgb(254, 249, 195);
            grid.Columns.Add(colNewPrice);

            foreach (var inc in increases)
            {
                decimal suggestedPrice = inc.OldCost > 0
                    ? Math.Round(inc.CurrentPrice * (inc.NewCostWithIva / inc.OldCost), 2)
                    : inc.CurrentPrice;
                grid.Rows.Add(
                    inc.ProductName,
                    $"{DbConfig.CurrencySymbol} {inc.OldCost:N2}",
                    $"{DbConfig.CurrencySymbol} {inc.NewCostWithIva:N2}",
                    $"{DbConfig.CurrencySymbol} {inc.CurrentPrice:N2}",
                    suggestedPrice.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                );
            }

            var btnSkip = new Button
            {
                Text = "Omitir",
                Location = new Point(500, 360),
                Size = new Size(110, 38),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel
            };
            btnSkip.FlatAppearance.BorderSize = 0;

            var btnSavePrices = new Button
            {
                Text = "Actualizar Precios",
                Location = new Point(620, 360),
                Size = new Size(124, 38),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSavePrices.FlatAppearance.BorderSize = 0;
            btnSavePrices.Click += (s, e) =>
            {
                int updatedCount = 0;
                for (int i = 0; i < increases.Count; i++)
                {
                    var inc = increases[i];
                    string raw = (grid.Rows[i].Cells["colNewPrice"].Value?.ToString() ?? "").Replace(",", ".");
                    if (decimal.TryParse(raw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal newPrice)
                        && newPrice > 0 && Math.Abs(newPrice - inc.CurrentPrice) >= 0.01m)
                    {
                        var r = _productService.UpdateProductPricing(inc.ProductId, CurrentBranch, inc.NewCostWithIva, newPrice, inc.TaxPercent, authorizedAdmin.Id);
                        if (r.success) updatedCount++;
                    }
                }
                MessageBox.Show($"Se actualizaron {updatedCount} precio(s) de venta.", "Precios Actualizados", MessageBoxButtons.OK, MessageBoxIcon.Information);
                dlg.Close();
            };

            dlg.Controls.AddRange(new Control[] { lblInfo, grid, btnSkip, btnSavePrices });
            dlg.CancelButton = btnSkip;
            dlg.ShowDialog(this);
        }

        // ═══════════════════════════════════════════════════════════
        // F5: VER BOLETA
        // ═══════════════════════════════════════════════════════════

        private void ShowSavedReceipt()
        {
            if (_lastSavedEntryId <= 0)
            {
                MessageBox.Show("No hay boleta guardada.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var dlg = new GoodsEntryReceiptDialog(
                _lastSavedEntryId, _lastSavedOrderId, _lastSavedInvoice,
                _lastSavedSupplier, CurrentBranch, _lastSavedDate,
                AuthService.CurrentUser?.DisplayName ?? "Usuario",
                _lastSavedAdmin, _lastSavedSubtotal, _lastSavedTax,
                _lastSavedTotal, _lastDebitNoteId, _lastDebitNoteType,
                _lastDebitNoteAmount, _lastSavedItems
            );
            dlg.ShowDialog();
        }

        // ═══════════════════════════════════════════════════════════
        // F9: LIMPIAR
        // ═══════════════════════════════════════════════════════════

        private bool ShowConfirmTransitDialog(long orderId, string invoiceNumber, int outsideCount, out bool keepInTransit)
        {
            keepInTransit = false;
            using var dlg = new Form
            {
                Text = $"LDINV - Entrada Local de Mercadería ({CurrentBranch})",
                ClientSize = new Size(500, outsideCount > 0 ? 225 : 195),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = SystemColors.Control,
                Font = new Font("Segoe UI", 9.5f),
                Padding = new Padding(12, 10, 12, 10)
            };

            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 44,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 6, 0, 0)
            };

            var chkTransit = new CheckBox
            {
                Text = "Mantener Tránsitos",
                Dock = DockStyle.Left,
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.Black,
                Padding = new Padding(2, 6, 0, 0)
            };

            var flpBtns = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            var btnCancel = new Button
            {
                Text = "✕",
                Size = new Size(42, 36),
                BackColor = Color.FromArgb(30, 64, 175),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(6, 0, 0, 0),
                DialogResult = DialogResult.Cancel
            };
            btnCancel.FlatAppearance.BorderSize = 0;

            var btnOk = new Button
            {
                Text = "✔",
                Size = new Size(42, 36),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0),
                DialogResult = DialogResult.OK
            };
            btnOk.FlatAppearance.BorderSize = 0;

            var tip = new ToolTip();
            tip.SetToolTip(btnOk, "Aplicar boleta (Enter)");
            tip.SetToolTip(btnCancel, "Salir / Cancelar (Esc)");

            flpBtns.Controls.Add(btnCancel);
            flpBtns.Controls.Add(btnOk);

            pnlBottom.Controls.Add(flpBtns);
            pnlBottom.Controls.Add(chkTransit);

            var grpBox = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = SystemColors.ControlLight,
                BorderStyle = BorderStyle.Fixed3D,
                Padding = new Padding(10)
            };

            var picIcon = new PictureBox
            {
                Image = SystemIcons.Question.ToBitmap(),
                SizeMode = PictureBoxSizeMode.StretchImage,
                Location = new Point(8, 8),
                Size = new Size(32, 32)
            };

            var lblQuestion = new Label
            {
                Text = "¿ Desea Aplicar la Boleta Local ?",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                ForeColor = Color.Black
            };

            grpBox.Controls.Add(lblQuestion);
            grpBox.Controls.Add(picIcon);
            picIcon.BringToFront();

            if (outsideCount > 0)
            {
                var lblBlueWarn = new Label
                {
                    Text = $"ℹ️ {outsideCount} producto(s) en azul (fuera de pedido): excluidos de inventario, generan Nota de Débito.",
                    Dock = DockStyle.Bottom,
                    Height = 26,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = new Font("Segoe UI", 8.3f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(29, 78, 216)
                };
                grpBox.Controls.Add(lblBlueWarn);
            }

            dlg.Controls.Add(grpBox);
            dlg.Controls.Add(pnlBottom);
            dlg.AcceptButton = btnOk;
            dlg.CancelButton = btnCancel;

            if (dlg.ShowDialog(this) != DialogResult.OK)
                return false;

            keepInTransit = chkTransit.Checked;
            return true;
        }

        private void ClearForm()
        {
            _currentOrderId = 0;
            _items.Clear();
            _originalOrderQtyByProduct.Clear();
            _previouslyReceivedByProduct.Clear();
            cboSupplier.SelectedIndex = -1;
            txtInvoice.Clear();
            txtNotes.Clear();
            txtSearchProd.Clear();
            txtCost.Clear();
            _invoiceSubtotal = 0;
            _invoiceTax = 0;
            _costosVerificados = false;
            _entradaGuardada = false;
            _lastSavedEntryId = 0;
            lblSelectedOrder.Text = "Sin pedido seleccionado.";
            lblSelectedOrder.ForeColor = Color.FromArgb(100, 116, 139);
            if (txtOrderDate != null) txtOrderDate.Text = "—";
            if (dtpBoletaDate != null) dtpBoletaDate.Value = DateTime.Today;
            RefreshGrid();
            UpdateButtonStates();
        }

        private void ClearFormKeepReceipt()
        {
            _currentOrderId = 0;
            _items.Clear();
            _originalOrderQtyByProduct.Clear();
            _previouslyReceivedByProduct.Clear();
            cboSupplier.SelectedIndex = -1;
            txtInvoice.Clear();
            txtNotes.Clear();
            txtSearchProd.Clear();
            txtCost.Clear();
            _invoiceSubtotal = 0;
            _invoiceTax = 0;
            _costosVerificados = false;
            lblSelectedOrder.Text = "Sin pedido seleccionado.";
            lblSelectedOrder.ForeColor = Color.FromArgb(100, 116, 139);
            if (txtOrderDate != null) txtOrderDate.Text = "—";
            if (dtpBoletaDate != null) dtpBoletaDate.Value = DateTime.Today;
            RefreshGrid();
            UpdateButtonStates();
        }

        // ═══════════════════════════════════════════════════════════
        // EDICIÓN DE CELDAS
        // ═══════════════════════════════════════════════════════════

        private void DgvItems_CellEndEdit(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _items.Count) return;
            var item = _items[e.RowIndex];

            if (e.ColumnIndex == dgvItems.Columns["colQtyFact"]!.Index)
            {
                if (int.TryParse(dgvItems.Rows[e.RowIndex].Cells["colQtyFact"].Value?.ToString(), out int qf) && qf >= 0)
                    item.QuantityFactured = qf;
            }
            else if (e.ColumnIndex == dgvItems.Columns["colQtyRec"]!.Index)
            {
                if (int.TryParse(dgvItems.Rows[e.RowIndex].Cells["colQtyRec"].Value?.ToString(), out int qr) && qr >= 0)
                    item.QuantityReceived = qr;
            }
            else if (e.ColumnIndex == dgvItems.Columns["colDiscPct"]!.Index)
            {
                if (decimal.TryParse((dgvItems.Rows[e.RowIndex].Cells["colDiscPct"].Value?.ToString() ?? "0").Replace(",", "."),
                    System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal dp))
                    item.DiscountPercent = Math.Clamp(dp, 0m, 100m);
            }
            else if (e.ColumnIndex == dgvItems.Columns["colBatch"]!.Index)
            {
                item.BatchNumber = dgvItems.Rows[e.RowIndex].Cells["colBatch"].Value?.ToString()?.Trim();
            }
            else if (e.ColumnIndex == dgvItems.Columns["colExpiry"]!.Index)
            {
                string raw = dgvItems.Rows[e.RowIndex].Cells["colExpiry"].Value?.ToString()?.Trim() ?? "";
                if (string.IsNullOrEmpty(raw))
                {
                    item.ExpirationDate = null;
                }
                else if (DateTime.TryParseExact(raw, new[] { "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd" },
                    System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime dt))
                {
                    item.ExpirationDate = dt;
                }
                else
                {
                    MessageBox.Show("Formato de fecha inválido. Use dd/MM/yyyy (ej: 31/12/2027).", "Fecha de Vencimiento", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    RefreshGrid();
                    return;
                }
            }
            else if (e.ColumnIndex == dgvItems.Columns["colCost"]!.Index)
            {
                RefreshGrid();
                return;
            }

            OnItemsChanged();
        }

        // ═══════════════════════════════════════════════════════════
        // BÚSQUEDA Y AGREGADO DE PRODUCTO
        // ═══════════════════════════════════════════════════════════

        private void SearchProduct()
        {
            string term = txtSearchProd.Text.Trim();
            if (string.IsNullOrEmpty(term)) return;

            long? supId = (cboSupplier.SelectedItem as Supplier)?.Id;
            var prod = _productService.FindByBarcode(term, CurrentBranch, supId);
            if (prod == null)
            {
                var list = _productService.SearchProducts(term, CurrentBranch, supId);
                if (list.Count == 1 && !ProductService.IsWildcardAll(term)) prod = list[0];
                else if (list.Count >= 1)
                {
                    string supTitle = (cboSupplier.SelectedItem as Supplier)?.Name ?? "Proveedor";
                    prod = SoleipharmaWin.Forms.ProductPickerDialog.Pick(
                        list,
                        $"Catálogo de Productos — {supTitle} ({CurrentBranch})",
                        term);
                }
            }

            if (prod != null)
            {
                _selectedProduct = prod;
                txtSearchProd.Text = $"{prod.Barcode} - {prod.Name}";
                txtCost.Text = prod.Cost.ToString("N2");
                nudQtyFact.Value = 1;
                nudQtyRec.Value = 1;
                if (prod.ConversionFactor > 1)
                {
                    chkByPackage.Text = $"Por {prod.PurchaseUnit} (×{prod.ConversionFactor})";
                    chkByPackage.Checked = false;
                    chkByPackage.Visible = true;
                }
                else
                {
                    chkByPackage.Checked = false;
                    chkByPackage.Visible = false;
                }
                nudQtyFact.Focus();
            }
            else
            {
                string supName = (cboSupplier.SelectedItem as Supplier)?.Name ?? "seleccionado";
                MessageBox.Show($"'{term}' no encontrado en {CurrentBranch} para el proveedor '{supName}'.", "No encontrado", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void AddItemToList()
        {
            if (_selectedProduct == null)
            {
                MessageBox.Show("Busque un producto primero.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtSearchProd.Focus();
                return;
            }

            if (!decimal.TryParse(txtCost.Text, out decimal cost) || cost <= 0)
            {
                MessageBox.Show("Costo inválido.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtCost.Focus();
                return;
            }

            int factor = (chkByPackage.Visible && chkByPackage.Checked && _selectedProduct.ConversionFactor > 1)
                ? _selectedProduct.ConversionFactor
                : 1;

            bool inOrder = _currentOrderId <= 0 || _originalOrderQtyByProduct.TryGetValue(_selectedProduct.Id, out _);
            int origQty = (_currentOrderId > 0 && _originalOrderQtyByProduct.TryGetValue(_selectedProduct.Id, out int oq))
                ? oq
                : (int)nudQtyFact.Value * factor;
            int prevRec = (_currentOrderId > 0 && _previouslyReceivedByProduct.TryGetValue(_selectedProduct.Id, out int pr))
                ? pr
                : 0;

            _items.Add(new GoodsEntryItemDto
            {
                ProductId = _selectedProduct.Id,
                Barcode = _selectedProduct.Barcode ?? "",
                ProductName = _selectedProduct.Name,
                QuantityOrdered = inOrder ? origQty : 0,
                PreviouslyReceived = prevRec,
                QuantityFactured = (int)nudQtyFact.Value * factor,
                QuantityReceived = (int)nudQtyRec.Value * factor,
                QuantityBonus = 0,
                DiscountPercent = nudDiscPct.Value,
                UnitCost = cost,
                ItemIvaRate = _selectedProduct.TaxPercent > 0 ? (_selectedProduct.TaxPercent / 100m) : 0m,
                IsOutsideOrder = _currentOrderId > 0 && !inOrder
            });

            _selectedProduct = null;
            txtSearchProd.Clear();
            txtCost.Clear();
            nudQtyFact.Value = 1;
            nudQtyRec.Value = 1;
            nudDiscPct.Value = 0;
            chkByPackage.Checked = false;
            chkByPackage.Visible = false;
            txtSearchProd.Focus();

            OnItemsChanged();
        }

        // ═══════════════════════════════════════════════════════════
        // REFRESCAR GRILLA
        // ═══════════════════════════════════════════════════════════

        private void RefreshGrid()
        {
            dgvItems.Rows.Clear();

            foreach (var it in _items)
            {
                string displayName = it.IsOutsideOrder
                    ? $"{it.ProductName} [FUERA DE PEDIDO]"
                    : it.ProductName;

                int rowIdx = dgvItems.Rows.Add(
                    it.ProductId, it.Barcode, displayName,
                    it.QuantityOrdered, it.QuantityFactured, it.QuantityReceived,
                    $"{it.DiscountPercent:N1}%",
                    it.BatchNumber ?? "",
                    it.ExpirationDate.HasValue ? it.ExpirationDate.Value.ToString("dd/MM/yyyy") : "",
                    $"{DbConfig.CurrencySymbol} {it.EffectiveUnitCost:N2}", $"{DbConfig.CurrencySymbol} {it.Subtotal:N2}"
                );

                if (it.IsOutsideOrder)
                {
                    var row = dgvItems.Rows[rowIdx];
                    row.DefaultCellStyle.ForeColor = Color.FromArgb(29, 78, 216);
                    row.DefaultCellStyle.BackColor = Color.FromArgb(239, 246, 255);
                    row.DefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                }
                else if (it.QuantityOrdered > 0 && it.QuantityReceived > Math.Max(0, it.QuantityOrdered - it.PreviouslyReceived))
                {
                    dgvItems.Rows[rowIdx].Cells["colQtyRec"].Style.BackColor = Color.FromArgb(254, 226, 226);
                    dgvItems.Rows[rowIdx].Cells["colQtyRec"].Style.ForeColor = Color.Red;
                }
            }

            decimal rawSub = _items.Sum(x => x.Subtotal);
            decimal rawTax = _items.Sum(x => x.Tax);
            decimal gFactor = 1m - (nudGlobalDisc.Value / 100m);
            decimal sysSubtotal = Math.Round(rawSub * gFactor, 2);
            decimal sysTax = Math.Round(rawTax * gFactor, 2);
            if (lblSubtotalVal != null)
                lblSubtotalVal.Text = $"{DbConfig.CurrencySymbol} {sysSubtotal:N2}";
            if (lblTaxVal != null)
                lblTaxVal.Text = $"{DbConfig.CurrencySymbol} {sysTax:N2}";
            lblTotal.Text = $"{DbConfig.CurrencySymbol} {sysSubtotal + sysTax:N2}";
        }
    }
}
