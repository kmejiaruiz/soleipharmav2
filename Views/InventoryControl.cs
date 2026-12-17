using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using SoleipharmaWin.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Views
{
    public class InventoryControl : UserControl
    {
        private readonly ProductService _productService = new();
        private readonly BranchService _branchService = new();
        private readonly SupplierReturnService _returnService = new();
        private readonly CatalogService _catalogService = new();

        private TabControl tabMain = null!;
        private TabPage tabInventory = null!;
        private TabPage tabNewReturn = null!;
        private TabPage tabReturnHistory = null!;
        private TabPage tabBatches = null!;
        private TabPage tabKardex = null!;
        private TabPage tabSuppliers = null!;
        private TabPage tabPayables = null!;
        private TabPage tabDiscards = null!;

        private InventoryBatchesPanel _batchesPanel = null!;
        private InventoryKardexPanel _kardexPanel = null!;
        private SuppliersCatalogPanel _suppliersPanel = null!;
        private SupplierPayablesControl _payablesPanel = null!;
        private InventoryDiscardsPanel _discardsPanel = null!;

        // --- Tab 1: Inventario y Precios ---
        private TextBox txtSearchInv = null!;
        private Button btnRefreshInv = null!;
        private Button btnEditPrice = null!;
        private Button btnNewProduct = null!;
        private Button btnEditProductMeta = null!;
        private Button btnPrintLabels = null!;
        private Button btnImportCsv = null!;
        private bool _canEditPrices = true;
        private Dictionary<long, int> _minStockMap = new();
        private Label lblKpiProducts = null!;
        private Label lblKpiUnits = null!;
        private Label lblKpiTotalCost = null!;
        private DataGridView dgvInventory = null!;
        private List<Product> _allProducts = new();
        private List<Product> _filteredProducts = new();

        // --- Tab 2: Devolución a Proveedor ---
        private ComboBox cboRetSupplier = null!;
        private ComboBox cboRetReason = null!;
        private TextBox txtRetNotes = null!;
        private TextBox txtRetSearchProd = null!;
        private TextBox txtRetStock = null!;
        private TextBox txtRetCost = null!;
        private TextBox txtRetQty = null!;
        private Button btnRetAddItem = null!;
        private DataGridView dgvRetItems = null!;
        private Label lblRetTotal = null!;
        private Label lblRetDocStatus = null!;
        private Button btnNewReturn = null!;
        private Button btnRecoverReturn = null!;
        private Button btnSaveReturn = null!;
        private Button btnApplyReturn = null!;
        private Button btnClearReturn = null!;
        private Button btnFindRet = null!;
        private Product? _retSelectedProduct = null;
        private readonly List<SupplierReturnItemDto> _retItems = new();
        private long _currentReturnId = 0;
        private string _currentReturnNumber = string.Empty;

        // --- Tab 3: Historial de Devoluciones ---
        private DateTimePicker dtpRetFrom = null!;
        private DateTimePicker dtpRetTo = null!;
        private DataGridView dgvRetHistory = null!;
        private Button btnRefreshHistory = null!;
        private Button btnPrintReturn = null!;
        private List<SupplierReturnDto> _returnsHistory = new();

        private string _currentBranch = "Principal";

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch
        {
            get => _currentBranch;
            set
            {
                _currentBranch = string.IsNullOrWhiteSpace(value) ? "Principal" : value;
                if (_batchesPanel != null) _batchesPanel.CurrentBranch = _currentBranch;
                if (_kardexPanel != null) _kardexPanel.CurrentBranch = _currentBranch;
                if (_suppliersPanel != null) _suppliersPanel.CurrentBranch = _currentBranch;
                if (_payablesPanel != null) _payablesPanel.CurrentBranch = _currentBranch;
                if (_discardsPanel != null) _discardsPanel.CurrentBranch = _currentBranch;
            }
        }

        public void ApplyUserPermissions(User? user)
        {
            if (tabMain == null) return;
            bool Has(string key) => user == null || user.HasPermission(key);

            var desiredTabs = new List<TabPage>();
            if (Has("inventario.general")) desiredTabs.Add(tabInventory);
            if (Has("inventario.devoluciones")) desiredTabs.Add(tabNewReturn);
            if (Has("inventario.historial_dev")) desiredTabs.Add(tabReturnHistory);
            if (Has("inventario.lotes")) desiredTabs.Add(tabBatches);
            if (Has("inventario.kardex")) desiredTabs.Add(tabKardex);
            if (Has("inventario.proveedores")) desiredTabs.Add(tabSuppliers);
            if (Has("inventario.cuentas_pagar")) desiredTabs.Add(tabPayables);
            if (Has("inventario.descartes")) desiredTabs.Add(tabDiscards);

            tabMain.TabPages.Clear();
            foreach (var tp in desiredTabs)
                tabMain.TabPages.Add(tp);

            _canEditPrices = Has("inventario.editar_precios");
            btnEditPrice.Visible = _canEditPrices;
            bool canEditMeta = Has("inventario.editar_productos");
            btnNewProduct.Visible = canEditMeta;
            btnEditProductMeta.Visible = canEditMeta;
            bool canLabelsCsv = Has("inventario.etiquetas_csv");
            btnPrintLabels.Visible = canLabelsCsv;
            btnImportCsv.Visible = canLabelsCsv;
        }

        public void RefreshActiveTab()
        {
            if (tabMain == null || tabMain.SelectedTab == null) return;
            if (tabMain.SelectedTab == tabInventory) LoadInventory();
            else if (tabMain.SelectedTab == tabNewReturn) LoadSuppliers();
            else if (tabMain.SelectedTab == tabReturnHistory) LoadReturnsHistory();
            else if (tabMain.SelectedTab == tabBatches) { _batchesPanel.CurrentBranch = CurrentBranch; _batchesPanel.LoadBatches(); }
            else if (tabMain.SelectedTab == tabKardex) { _kardexPanel.CurrentBranch = CurrentBranch; _kardexPanel.LoadKardex(); }
            else if (tabMain.SelectedTab == tabSuppliers) { _suppliersPanel.CurrentBranch = CurrentBranch; _suppliersPanel.LoadSuppliers(); }
            else if (tabMain.SelectedTab == tabPayables) { _payablesPanel.CurrentBranch = CurrentBranch; _payablesPanel.LoadSuppliersAndData(); }
            else if (tabMain.SelectedTab == tabDiscards) { _discardsPanel.CurrentBranch = CurrentBranch; _discardsPanel.LoadHistory(); }
        }

        public InventoryControl()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f);

            tabMain = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold)
            };
            UiHelper.ApplyTabHighlighting(tabMain);

            tabInventory = new TabPage("Inventario y Precios") { BackColor = Color.FromArgb(245, 247, 250) };
            tabNewReturn = new TabPage("Devolución a Proveedor") { BackColor = Color.FromArgb(245, 247, 250) };
            tabReturnHistory = new TabPage("Historial Devoluciones") { BackColor = Color.FromArgb(245, 247, 250), Padding = new Padding(10) };
            tabBatches = new TabPage("Lotes y Vencimientos") { BackColor = Color.FromArgb(245, 247, 250) };
            tabKardex = new TabPage("Kardex") { BackColor = Color.FromArgb(245, 247, 250) };
            tabSuppliers = new TabPage("Proveedores") { BackColor = Color.FromArgb(245, 247, 250) };
            tabPayables = new TabPage("Cuentas por Pagar") { BackColor = Color.FromArgb(245, 247, 250) };
            tabDiscards = new TabPage("Descartes (Superadmin)") { BackColor = Color.FromArgb(245, 247, 250) };

            _batchesPanel = new InventoryBatchesPanel();
            _batchesPanel.SendToReturnRequested += HandleBatchSendToReturn;
            tabBatches.Controls.Add(_batchesPanel);

            _kardexPanel = new InventoryKardexPanel();
            tabKardex.Controls.Add(_kardexPanel);

            _suppliersPanel = new SuppliersCatalogPanel();
            _suppliersPanel.SuppliersChanged += () => LoadSuppliers();
            tabSuppliers.Controls.Add(_suppliersPanel);

            _payablesPanel = new SupplierPayablesControl();
            tabPayables.Controls.Add(_payablesPanel);

            _discardsPanel = new InventoryDiscardsPanel();
            _discardsPanel.InventoryChanged += () => LoadInventory();
            tabDiscards.Controls.Add(_discardsPanel);

            tabMain.TabPages.AddRange(new[] { tabInventory, tabNewReturn, tabReturnHistory, tabBatches, tabKardex, tabSuppliers, tabPayables, tabDiscards });
            tabMain.SelectedIndexChanged += (s, e) => RefreshActiveTab();

            BuildInventoryTab();
            BuildNewReturnTab();
            BuildReturnHistoryTab();

            this.Controls.Add(tabMain);
        }

        // ═══════════════════════════════════════════════════════════
        // TAB 1: INVENTARIO Y PRECIOS (SOLO SUPERADMIN)
        // ═══════════════════════════════════════════════════════════

        private void BuildInventoryTab()
        {
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 62,
                BackColor = Color.White,
                Padding = new Padding(14, 10, 14, 10)
            };

            var lblTitle = new Label
            {
                Text = "Inventario > Inventario General",
                Location = new Point(14, 18),
                AutoSize = true,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42)
            };

            var flpRight = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 4, 0, 0)
            };

            txtSearchInv = new TextBox
            {
                Width = 250,
                Font = new Font("Segoe UI", 9.5f),
                PlaceholderText = "Buscar por código o nombre...",
                Margin = new Padding(0, 3, 8, 0)
            };
            txtSearchInv.TextChanged += (s, e) => ApplyInventoryFilter();

            btnRefreshInv = new Button
            {
                Text = "Actualizar",
                AutoSize = true,
                MinimumSize = new Size(105, 32),
                Padding = new Padding(10, 0, 10, 0),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 8, 0)
            };
            btnRefreshInv.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnRefreshInv.Click += (s, e) => LoadInventory();

            btnEditPrice = new Button
            {
                Text = "Modificar Precio / Costo (Superadmin)",
                AutoSize = true,
                MinimumSize = new Size(255, 32),
                Padding = new Padding(12, 0, 12, 0),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Enabled = false,
                Margin = new Padding(0, 1, 0, 0)
            };
            btnEditPrice.FlatAppearance.BorderSize = 0;
            btnEditPrice.Click += (s, e) => EditSelectedProductPrice();

            flpRight.Controls.AddRange(new Control[] { txtSearchInv, btnRefreshInv, btnEditPrice });
            pnlTop.Controls.Add(lblTitle);
            pnlTop.Controls.Add(flpRight);

            // Barra secundaria de herramientas de catálogo / stock bajo / exportación
            var pnlTools = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(12, 6, 12, 6),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };

            btnNewProduct = new Button
            {
                Text = "+ Nuevo Producto",
                AutoSize = true,
                MinimumSize = new Size(135, 30),
                Padding = new Padding(10, 0, 10, 0),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 8, 0)
            };
            btnNewProduct.FlatAppearance.BorderSize = 0;
            btnNewProduct.Click += (s, e) => OpenCreateProductDialog();

            btnEditProductMeta = new Button
            {
                Text = "Editar Datos",
                AutoSize = true,
                MinimumSize = new Size(115, 30),
                Padding = new Padding(10, 0, 10, 0),
                BackColor = Color.FromArgb(14, 165, 233),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Enabled = false,
                Margin = new Padding(0, 0, 8, 0)
            };
            btnEditProductMeta.FlatAppearance.BorderSize = 0;
            btnEditProductMeta.Click += (s, e) => OpenEditProductMetaDialog();

            var btnLowStock = new Button
            {
                Text = "Stock Bajo / Pedido Sugerido",
                AutoSize = true,
                MinimumSize = new Size(200, 30),
                Padding = new Padding(10, 0, 10, 0),
                BackColor = Color.FromArgb(234, 88, 12),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 8, 0)
            };
            btnLowStock.FlatAppearance.BorderSize = 0;
            btnLowStock.Click += (s, e) => OpenLowStockSuggestedOrderDialog();

            var btnExportInv = new Button
            {
                Text = "Exportar Excel (CSV)",
                AutoSize = true,
                MinimumSize = new Size(145, 30),
                Padding = new Padding(10, 0, 10, 0),
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 8, 0)
            };
            btnExportInv.FlatAppearance.BorderSize = 0;
            btnExportInv.Click += (s, e) => CsvExporter.ExportDataGridView(dgvInventory, $"Inventario_{CurrentBranch}");

            btnPrintLabels = new Button
            {
                Text = "Etiquetas",
                AutoSize = true,
                MinimumSize = new Size(100, 30),
                Padding = new Padding(10, 0, 10, 0),
                BackColor = Color.FromArgb(124, 58, 237),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Enabled = false,
                Margin = new Padding(0, 0, 8, 0)
            };
            btnPrintLabels.FlatAppearance.BorderSize = 0;
            btnPrintLabels.Click += (s, e) =>
            {
                if (dgvInventory.SelectedRows.Count == 0) return;
                int idx = dgvInventory.SelectedRows[0].Index;
                if (idx >= 0 && idx < _filteredProducts.Count)
                {
                    using var lblDlg = new BarcodeLabelDialog(_filteredProducts[idx]);
                    lblDlg.ShowDialog();
                }
            };

            btnImportCsv = new Button
            {
                Text = "Importar CSV",
                AutoSize = true,
                MinimumSize = new Size(115, 30),
                Padding = new Padding(10, 0, 10, 0),
                BackColor = Color.FromArgb(51, 65, 85),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnImportCsv.FlatAppearance.BorderSize = 0;
            btnImportCsv.Click += (s, e) =>
            {
                using var impDlg = new CsvImportDialog(CurrentBranch);
                if (impDlg.ShowDialog() == DialogResult.OK)
                    LoadInventory();
            };

            pnlTools.Controls.AddRange(new Control[] { btnNewProduct, btnEditProductMeta, btnLowStock, btnExportInv, btnPrintLabels, btnImportCsv });

            // KPIs
            var pnlKpi = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 76,
                ColumnCount = 3,
                RowCount = 1,
                Padding = new Padding(12, 8, 12, 4),
                BackColor = Color.FromArgb(245, 247, 250)
            };
            for (int i = 0; i < 3; i++)
                pnlKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));

            pnlKpi.Controls.Add(CreateKpiCard("PRODUCTOS EN INVENTARIO", out lblKpiProducts, Color.FromArgb(37, 99, 235)), 0, 0);
            pnlKpi.Controls.Add(CreateKpiCard("TOTAL UNIDADES EN STOCK", out lblKpiUnits, Color.FromArgb(5, 150, 105)), 1, 0);
            pnlKpi.Controls.Add(CreateKpiCard("VALORACIÓN TOTAL AL COSTO", out lblKpiTotalCost, Color.FromArgb(15, 23, 42)), 2, 0);

            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 12) };
            dgvInventory = new DataGridView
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
            dgvInventory.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvInventory.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvInventory.ColumnHeadersHeight = 32;
            dgvInventory.EnableHeadersVisualStyles = false;

            dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ID", FillWeight = 6, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 12 });
            dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 23 });
            dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Categoría / Marca", FillWeight = 13 });
            dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Proveedor", FillWeight = 14 });
            dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Stock", Name = "colStock", FillWeight = 8, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Unit.", FillWeight = 12, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Precio Venta", FillWeight = 12, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "IVA %", FillWeight = 7, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Margen %", FillWeight = 9, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });

            dgvInventory.SelectionChanged += (s, e) =>
            {
                bool hasSel = dgvInventory.SelectedRows.Count > 0;
                btnEditPrice.Enabled = hasSel;
                btnEditProductMeta.Enabled = hasSel;
                btnPrintLabels.Enabled = hasSel;
            };
            dgvInventory.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) EditSelectedProductPrice(); };
            dgvInventory.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    EditSelectedProductPrice();
                }
            };

            pnlCenter.Controls.Add(dgvInventory);

            tabInventory.Controls.Add(pnlCenter);
            tabInventory.Controls.Add(pnlKpi);
            tabInventory.Controls.Add(pnlTools);
            tabInventory.Controls.Add(pnlTop);
        }

        private static Panel CreateKpiCard(string title, out Label lblValue, Color accent)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = new Padding(4, 0, 4, 0),
                Padding = new Padding(12, 6, 12, 6)
            };
            var bar = new Panel { Dock = DockStyle.Left, Width = 4, BackColor = accent };
            var lblT = new Label
            {
                Text = title,
                Location = new Point(14, 8),
                AutoSize = true,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139)
            };
            lblValue = new Label
            {
                Text = "0",
                Location = new Point(14, 26),
                AutoSize = true,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = accent
            };
            card.Controls.AddRange(new Control[] { bar, lblT, lblValue });
            return card;
        }

        public void LoadInventory()
        {
            try
            {
                _allProducts = _productService.GetProductsForBranch(CurrentBranch);
                _minStockMap = _catalogService.GetMinStockMap();
                ApplyInventoryFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show(Database.DbConfig.FormatError(ex, "Error al cargar inventario"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ApplyInventoryFilter()
        {
            string q = txtSearchInv.Text.Trim();
            bool showAll = string.IsNullOrEmpty(q) || ProductService.IsWildcardAll(q);
            _filteredProducts = showAll
                ? _allProducts.ToList()
                : _allProducts.Where(p =>
                    (p.Barcode != null && p.Barcode.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                    p.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    (p.SupplierName != null && p.SupplierName.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                    (p.Category != null && p.Category.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                    (p.Brand != null && p.Brand.Contains(q, StringComparison.OrdinalIgnoreCase))).ToList();

            dgvInventory.Rows.Clear();
            long totalUnits = 0;
            decimal totalCostVal = 0m;

            foreach (var p in _filteredProducts)
            {
                decimal margin = p.Cost > 0 ? Math.Round(((p.Price - p.Cost) / p.Cost) * 100m, 1) : 0m;
                string catBrand = string.Join(" / ", new[] { p.Category, p.Brand }.Where(x => !string.IsNullOrWhiteSpace(x)));
                int idx = dgvInventory.Rows.Add(
                    p.Id,
                    p.Barcode ?? "—",
                    p.Name,
                    string.IsNullOrWhiteSpace(catBrand) ? "—" : catBrand,
                    p.SupplierName ?? "Sin Proveedor",
                    p.Stock,
                    $"{Database.DbConfig.CurrencySymbol} {p.Cost:N2}",
                    $"{Database.DbConfig.CurrencySymbol} {p.Price:N2}",
                    $"{p.TaxPercent:N0}%",
                    $"{margin:N1}%"
                );

                int minStk = _minStockMap.TryGetValue(p.Id, out int ms) ? ms : 5;
                var stockCell = dgvInventory.Rows[idx].Cells["colStock"];
                if (p.Stock <= 0)
                    stockCell.Style.ForeColor = Color.FromArgb(220, 38, 38);
                else if (p.Stock <= minStk)
                    stockCell.Style.ForeColor = Color.FromArgb(217, 119, 6);
                else
                    stockCell.Style.ForeColor = Color.FromArgb(5, 150, 105);

                totalUnits += p.Stock;
                totalCostVal += p.Stock * p.Cost;
            }

            lblKpiProducts.Text = _filteredProducts.Count.ToString("N0");
            lblKpiUnits.Text = totalUnits.ToString("N0");
            lblKpiTotalCost.Text = $"{Database.DbConfig.CurrencySymbol} {totalCostVal:N2}";
            bool hasSel = dgvInventory.SelectedRows.Count > 0;
            btnEditPrice.Enabled = hasSel;
            btnEditProductMeta.Enabled = hasSel;
            btnPrintLabels.Enabled = hasSel;
        }

        private void EditSelectedProductPrice()
        {
            if (!_canEditPrices) return;
            if (dgvInventory.SelectedRows.Count == 0) return;
            int idx = dgvInventory.SelectedRows[0].Index;
            if (idx < 0 || idx >= _filteredProducts.Count) return;
            var prod = _filteredProducts[idx];

            // Siempre solicitar credenciales exclusivas de Superadmin
            User? superAdmin = null;
            using (var authDlg = new AdminAuthorizationDialog(requireSuperAdmin: true))
            {
                if (authDlg.ShowDialog() != DialogResult.OK || authDlg.AuthorizedAdmin == null)
                    return;
                superAdmin = authDlg.AuthorizedAdmin;
            }

            using var dlg = new Form
            {
                Text = "Modificar Costo y Precio (Superadmin)",
                ClientSize = new Size(500, 395),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };

            var pnlHdr = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Color.FromArgb(15, 23, 42) };
            pnlHdr.Controls.Add(new Label
            {
                Text = prod.Name,
                Location = new Point(18, 10),
                Size = new Size(464, 22),
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Color.White
            });
            pnlHdr.Controls.Add(new Label
            {
                Text = $"Código: {prod.Barcode ?? "—"}  |  Autoriza: {superAdmin.Username} (Superadmin)",
                Location = new Point(18, 36),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(148, 163, 184)
            });

            var lblCost = new Label { Text = $"Costo Unitario ({Database.DbConfig.CurrencySymbol}):", Location = new Point(22, 82), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var txtCost = new TextBox { Text = prod.Cost.ToString("0.00", CultureInfo.InvariantCulture), Location = new Point(22, 104), Width = 215, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold) };

            var lblTax = new Label { Text = "IVA (%):", Location = new Point(260, 82), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var txtTax = new TextBox { Text = prod.TaxPercent.ToString("0.00", CultureInfo.InvariantCulture), Location = new Point(260, 104), Width = 215, Font = new Font("Segoe UI", 10.5f) };

            decimal initialUtil = 0m;
            if (prod.Cost > 0)
            {
                decimal taxFactor = 1m + (Math.Max(0m, prod.TaxPercent) / 100m);
                decimal baseSale = taxFactor > 0 ? (prod.Price / taxFactor) : prod.Price;
                initialUtil = Math.Round(((baseSale - prod.Cost) / prod.Cost) * 100m, 2);
            }

            var lblUtil = new Label { Text = "Utilidad (%):", Location = new Point(22, 146), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var txtUtil = new TextBox { Text = initialUtil.ToString("0.00", CultureInfo.InvariantCulture), Location = new Point(22, 168), Width = 215, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold) };

            var lblPrice = new Label { Text = $"Precio de Venta ({Database.DbConfig.CurrencySymbol}):", Location = new Point(260, 146), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var txtPrice = new TextBox
            {
                Text = prod.Price.ToString("0.00", CultureInfo.InvariantCulture),
                Location = new Point(260, 168),
                Width = 215,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ReadOnly = true,
                BackColor = Color.FromArgb(241, 245, 249)
            };

            var lblMargin = new Label { Location = new Point(22, 214), Size = new Size(455, 24), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = Color.FromArgb(37, 99, 235) };

            void RefreshSummaryLabels(decimal c, decimal p, decimal t)
            {
                decimal taxFactor = 1m + (Math.Max(0m, t) / 100m);
                decimal netPrice = taxFactor > 0 ? (p / taxFactor) : p;
                decimal profitMoney = netPrice - c;
                decimal m = c > 0 ? Math.Round(((p - c) / c) * 100m, 1) : 0m;
                lblMargin.Text = $"Ganancia neta: {Database.DbConfig.CurrencySymbol} {profitMoney:N2}  |  Margen total: {m:N1}%";
                lblMargin.ForeColor = profitMoney < 0 ? Color.FromArgb(220, 38, 38) : Color.FromArgb(5, 150, 105);
            }

            void RecalcFromUtil()
            {
                if (!TryParseDecimal(txtCost.Text, out decimal c) || c < 0) c = 0m;
                if (!TryParseDecimal(txtTax.Text, out decimal t) || t < 0) t = 0m;
                if (!TryParseDecimal(txtUtil.Text, out decimal u)) u = 0m;
                decimal sale = Math.Round(c * (1m + (u / 100m)) * (1m + (t / 100m)), 2);
                txtPrice.Text = sale.ToString("0.00", CultureInfo.InvariantCulture);
                RefreshSummaryLabels(c, sale, t);
            }

            txtCost.TextChanged += (s, e) => RecalcFromUtil();
            txtTax.TextChanged += (s, e) => RecalcFromUtil();
            txtUtil.TextChanged += (s, e) => RecalcFromUtil();
            RefreshSummaryLabels(prod.Cost, prod.Price, prod.TaxPercent);

            var pnlFoot = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = Color.FromArgb(248, 250, 252) };
            var btnCancel = new Button
            {
                Text = "Cancelar",
                Location = new Point(200, 11),
                Size = new Size(105, 36),
                BackColor = Color.FromArgb(226, 232, 240),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel,
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderSize = 0;

            var btnSave = new Button
            {
                Text = "💾 Guardar Cambios",
                Location = new Point(313, 11),
                Size = new Size(132, 36),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += (s, e) =>
            {
                if (!decimal.TryParse(txtCost.Text.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal newCost) || newCost < 0)
                {
                    MessageBox.Show("Ingrese un costo válido.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (!decimal.TryParse(txtPrice.Text.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal newPrice) || newPrice <= 0)
                {
                    MessageBox.Show("Ingrese un precio de venta mayor a 0.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (!decimal.TryParse(txtTax.Text.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal newTax) || newTax < 0 || newTax > 100)
                {
                    MessageBox.Show("Ingrese un porcentaje de IVA válido (0 - 100).", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                var res = _productService.UpdateProductPricing(prod.Id, CurrentBranch, newCost, newPrice, newTax, superAdmin.Id);
                if (res.success)
                {
                    MessageBox.Show(res.message, "Precios Actualizados", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(res.message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            pnlFoot.Controls.AddRange(new Control[] { btnCancel, btnSave });
            dlg.Controls.AddRange(new Control[] { pnlHdr, lblCost, txtCost, lblTax, txtTax, lblUtil, txtUtil, lblPrice, txtPrice, lblMargin, pnlFoot });
            dlg.CancelButton = btnCancel;

            if (dlg.ShowDialog() == DialogResult.OK)
            {
                LoadInventory();
            }
        }

        // ═══════════════════════════════════════════════════════════
        // TAB 2: DEVOLUCIONES A PROVEEDORES
        // ═══════════════════════════════════════════════════════════

        private void BuildNewReturnTab()
        {
            var pnlHeader = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 50,
                BackColor = Color.White,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(12, 10, 12, 8),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular)
            };

            pnlHeader.Controls.Add(new Label { Text = "Proveedor:", AutoSize = true, Margin = new Padding(0, 5, 6, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            cboRetSupplier = new ComboBox { Width = 220, DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 9.5f), Margin = new Padding(0, 1, 16, 0) };
            pnlHeader.Controls.Add(cboRetSupplier);

            pnlHeader.Controls.Add(new Label { Text = "Motivo:", AutoSize = true, Margin = new Padding(0, 5, 6, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            cboRetReason = new ComboBox { Width = 250, DropDownStyle = ComboBoxStyle.DropDown, Font = new Font("Segoe UI", 9.5f), Margin = new Padding(0, 1, 16, 0) };
            cboRetReason.Items.AddRange(new object[]
            {
                "Producto vencido / próximo a vencer",
                "Producto dañado / averiado",
                "Error en despacho / facturación",
                "Acuerdo comercial con proveedor"
            });
            cboRetReason.SelectedIndex = 0;
            pnlHeader.Controls.Add(cboRetReason);

            pnlHeader.Controls.Add(new Label { Text = "Notas:", AutoSize = true, Margin = new Padding(0, 5, 6, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            txtRetNotes = new TextBox { Width = 320, Font = new Font("Segoe UI", 9.5f), Margin = new Padding(0, 1, 0, 0) };
            pnlHeader.Controls.Add(txtRetNotes);

            var pnlAdd = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 48,
                BackColor = Color.FromArgb(248, 250, 252),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(12, 8, 12, 6),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular)
            };

            pnlAdd.Controls.Add(new Label { Text = "Producto:", AutoSize = true, Margin = new Padding(0, 6, 6, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            txtRetSearchProd = new TextBox { Width = 250, Font = new Font("Segoe UI", 9.5f), PlaceholderText = "Código o nombre + Enter...", Margin = new Padding(0, 2, 4, 0) };
            txtRetSearchProd.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SearchReturnProduct(); } };
            pnlAdd.Controls.Add(txtRetSearchProd);

            btnFindRet = new Button { Text = "🔍", Size = new Size(32, 27), FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 1, 14, 0), Cursor = Cursors.Hand };
            btnFindRet.Click += (s, e) => SearchReturnProduct();
            pnlAdd.Controls.Add(btnFindRet);

            pnlAdd.Controls.Add(new Label { Text = "Stock:", AutoSize = true, Margin = new Padding(0, 6, 6, 0), Font = new Font("Segoe UI", 9f) });
            txtRetStock = new TextBox { Width = 65, ReadOnly = true, BackColor = Color.FromArgb(241, 245, 249), TextAlign = HorizontalAlignment.Center, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Margin = new Padding(0, 2, 14, 0) };
            pnlAdd.Controls.Add(txtRetStock);

            pnlAdd.Controls.Add(new Label { Text = "Costo C$:", AutoSize = true, Margin = new Padding(0, 6, 6, 0), Font = new Font("Segoe UI", 9f) });
            txtRetCost = new TextBox { Width = 85, ReadOnly = true, BackColor = Color.FromArgb(241, 245, 249), TextAlign = HorizontalAlignment.Right, Font = new Font("Segoe UI", 9.5f), Margin = new Padding(0, 2, 14, 0) };
            pnlAdd.Controls.Add(txtRetCost);

            pnlAdd.Controls.Add(new Label { Text = "Cant. Devolver:", AutoSize = true, Margin = new Padding(0, 6, 6, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            txtRetQty = new TextBox { Width = 75, Text = "1", TextAlign = HorizontalAlignment.Center, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Margin = new Padding(0, 2, 12, 0) };
            txtRetQty.KeyPress += (s, e) =>
            {
                if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
                    e.Handled = true;
            };
            txtRetQty.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    AddReturnItem();
                }
            };
            pnlAdd.Controls.Add(txtRetQty);

            btnRetAddItem = new Button
            {
                Text = "+ Agregar",
                Size = new Size(95, 29),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 0, 0)
            };
            btnRetAddItem.FlatAppearance.BorderSize = 0;
            btnRetAddItem.Click += (s, e) => AddReturnItem();
            pnlAdd.Controls.Add(btnRetAddItem);

            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 60, BackColor = Color.FromArgb(15, 23, 42) };
            lblRetTotal = new Label
            {
                Text = "TOTAL DEVOLUCIÓN: C$ 0.00",
                Location = new Point(16, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = Color.White
            };
            lblRetDocStatus = new Label
            {
                Text = "Presione 'Nuevo' para iniciar o 'Recuperar' para cargar una guardada.",
                Location = new Point(16, 35),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                ForeColor = Color.FromArgb(148, 163, 184)
            };

            var flpRetActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Padding = new Padding(0, 11, 12, 0),
                BackColor = Color.Transparent
            };

            btnApplyReturn = new Button
            {
                Text = "✅ Aplicar",
                Size = new Size(125, 36),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Visible = false,
                Margin = new Padding(8, 0, 0, 0)
            };
            btnApplyReturn.FlatAppearance.BorderSize = 0;
            btnApplyReturn.Click += (s, e) => ApplySavedReturn();

            btnSaveReturn = new Button
            {
                Text = "💾 Guardar",
                Size = new Size(120, 36),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Enabled = false,
                Margin = new Padding(8, 0, 0, 0)
            };
            btnSaveReturn.FlatAppearance.BorderSize = 0;
            btnSaveReturn.Click += (s, e) => SaveReturnDraft();

            btnRecoverReturn = new Button
            {
                Text = "📂 Recuperar",
                Size = new Size(125, 36),
                BackColor = Color.FromArgb(217, 119, 6),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 0, 0)
            };
            btnRecoverReturn.FlatAppearance.BorderSize = 0;
            btnRecoverReturn.Click += (s, e) => RecoverSavedReturn();

            btnNewReturn = new Button
            {
                Text = "➕ Nuevo",
                Size = new Size(110, 36),
                BackColor = Color.FromArgb(14, 165, 233),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 0, 0)
            };
            btnNewReturn.FlatAppearance.BorderSize = 0;
            btnNewReturn.Click += (s, e) => StartNewReturn();

            btnClearReturn = new Button
            {
                Text = "Cancelar",
                Size = new Size(95, 36),
                BackColor = Color.FromArgb(51, 65, 85),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 0, 0)
            };
            btnClearReturn.FlatAppearance.BorderSize = 0;
            btnClearReturn.Click += (s, e) => { ClearReturnForm(); SetReturnWorkflowState("idle"); };

            flpRetActions.Controls.AddRange(new Control[] { btnApplyReturn, btnSaveReturn, btnRecoverReturn, btnNewReturn, btnClearReturn });
            pnlBottom.Controls.AddRange(new Control[] { lblRetTotal, lblRetDocStatus, flpRetActions });

            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10) };
            dgvRetItems = new DataGridView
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
            dgvRetItems.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvRetItems.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvRetItems.ColumnHeadersHeight = 32;
            dgvRetItems.EnableHeadersVisualStyles = false;

            dgvRetItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 16 });
            dgvRetItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 36 });
            dgvRetItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Stock Disp.", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgvRetItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cant. Devolver", FillWeight = 12, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvRetItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Unit.", FillWeight = 12, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvRetItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Subtotal", FillWeight = 13, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvRetItems.Columns.Add(new DataGridViewButtonColumn { HeaderText = "", Name = "colDel", Text = "✕", UseColumnTextForButtonValue = true, FillWeight = 5 });

            dgvRetItems.CellContentClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == dgvRetItems.Columns["colDel"]!.Index)
                {
                    _retItems.RemoveAt(e.RowIndex);
                    RefreshReturnGrid();
                }
            };

            pnlCenter.Controls.Add(dgvRetItems);

            tabNewReturn.Controls.Add(pnlCenter);
            tabNewReturn.Controls.Add(pnlBottom);
            tabNewReturn.Controls.Add(pnlAdd);
            tabNewReturn.Controls.Add(pnlHeader);

            SetReturnWorkflowState("idle");
        }

        public void LoadSuppliers()
        {
            var sups = _branchService.GetAllSuppliers();
            cboRetSupplier.Items.Clear();
            foreach (var s in sups) cboRetSupplier.Items.Add(s);
            if (cboRetSupplier.Items.Count > 0) cboRetSupplier.SelectedIndex = 0;
        }

        private void SearchReturnProduct()
        {
            string term = txtRetSearchProd.Text.Trim();
            if (string.IsNullOrEmpty(term)) return;

            long? supId = (cboRetSupplier.SelectedItem as Supplier)?.Id;
            var prod = _productService.FindByBarcode(term, CurrentBranch, supId);
            if (prod == null)
            {
                var list = _productService.SearchProducts(term, CurrentBranch, supId);
                if (list.Count == 1 && !ProductService.IsWildcardAll(term)) prod = list[0];
                else if (list.Count >= 1)
                {
                    string supTitle = (cboRetSupplier.SelectedItem as Supplier)?.Name ?? "Proveedor";
                    prod = ProductPickerDialog.Pick(
                        list,
                        $"Catálogo de Productos — Devolución a {supTitle} ({CurrentBranch})",
                        term);
                }
            }

            if (prod != null)
            {
                _retSelectedProduct = prod;
                txtRetSearchProd.Text = $"{prod.Barcode} - {prod.Name}";
                txtRetStock.Text = prod.Stock.ToString();
                txtRetCost.Text = prod.Cost.ToString("N2");
                txtRetQty.Text = "1";
                txtRetQty.Focus();
                txtRetQty.SelectAll();
            }
            else
            {
                string supName = (cboRetSupplier.SelectedItem as Supplier)?.Name ?? "seleccionado";
                MessageBox.Show($"'{term}' no encontrado en {CurrentBranch} para el proveedor '{supName}'.", "No encontrado", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void AddReturnItem()
        {
            if (_retSelectedProduct == null)
            {
                MessageBox.Show("Busque y seleccione un producto primero.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtRetSearchProd.Focus();
                return;
            }

            if (!int.TryParse(txtRetQty.Text.Trim(), out int qty) || qty <= 0)
            {
                MessageBox.Show("Ingrese una cantidad válida mayor a cero.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtRetQty.Focus();
                txtRetQty.SelectAll();
                return;
            }
            var existing = _retItems.FirstOrDefault(x => x.ProductId == _retSelectedProduct.Id);
            int totalRequested = qty + (existing?.Quantity ?? 0);

            if (totalRequested > _retSelectedProduct.Stock)
            {
                MessageBox.Show($"Stock insuficiente en {CurrentBranch}. Disponible: {_retSelectedProduct.Stock}.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (existing != null)
            {
                existing.Quantity += qty;
            }
            else
            {
                _retItems.Add(new SupplierReturnItemDto
                {
                    ProductId = _retSelectedProduct.Id,
                    Barcode = _retSelectedProduct.Barcode ?? "—",
                    ProductName = _retSelectedProduct.Name,
                    AvailableStock = _retSelectedProduct.Stock,
                    Quantity = qty,
                    UnitCost = _retSelectedProduct.Cost
                });
            }

            _retSelectedProduct = null;
            txtRetSearchProd.Clear();
            txtRetStock.Clear();
            txtRetCost.Clear();
            txtRetQty.Text = "1";
            txtRetSearchProd.Focus();

            RefreshReturnGrid();
        }

        private void RefreshReturnGrid()
        {
            dgvRetItems.Rows.Clear();
            decimal total = 0m;
            foreach (var it in _retItems)
            {
                dgvRetItems.Rows.Add(
                    it.Barcode,
                    it.ProductName,
                    it.AvailableStock,
                    it.Quantity,
                    $"C$ {it.UnitCost:N2}",
                    $"C$ {it.Subtotal:N2}"
                );
                total += it.Subtotal;
            }
            lblRetTotal.Text = $"TOTAL DEVOLUCIÓN: C$ {total:N2}";
        }

        private void ClearReturnForm()
        {
            _currentReturnId = 0;
            _currentReturnNumber = string.Empty;
            _retSelectedProduct = null;
            _retItems.Clear();
            txtRetSearchProd.Clear();
            txtRetStock.Clear();
            txtRetCost.Clear();
            txtRetNotes.Clear();
            txtRetQty.Text = "1";
            RefreshReturnGrid();
        }

        private void SetReturnWorkflowState(string state)
        {
            bool editing = state == "new" || state == "saved_pending";
            cboRetSupplier.Enabled = editing;
            cboRetReason.Enabled = editing;
            txtRetNotes.Enabled = editing;
            txtRetSearchProd.Enabled = editing;
            btnFindRet.Enabled = editing;
            txtRetQty.Enabled = editing;
            btnRetAddItem.Enabled = editing;
            dgvRetItems.Enabled = editing;

            btnNewReturn.Enabled = state != "new";
            btnRecoverReturn.Enabled = true;
            btnSaveReturn.Enabled = editing;
            btnClearReturn.Enabled = editing;
            btnApplyReturn.Visible = state == "saved_pending";
            btnApplyReturn.Enabled = state == "saved_pending";

            lblRetDocStatus.Text = state switch
            {
                "new" => "Nueva devolución en edición — Agregue productos y presione 'Guardar'.",
                "saved_pending" => $"Devolución {_currentReturnNumber} GUARDADA (PENDIENTE) — Lista para presionar 'Aplicar'.",
                _ => "Presione 'Nuevo' para iniciar o 'Recuperar' para cargar una devolución guardada."
            };
        }

        private void StartNewReturn()
        {
            ClearReturnForm();
            LoadSuppliers();
            SetReturnWorkflowState("new");
            txtRetSearchProd.Focus();
        }

        private void SaveReturnDraft()
        {
            var cur = AuthService.CurrentUser;
            if (cur == null) return;

            if (cboRetSupplier.SelectedItem is not Supplier sup)
            {
                MessageBox.Show("Seleccione un proveedor.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (_retItems.Count == 0)
            {
                MessageBox.Show("Agregue al menos un producto para guardar.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string reason = cboRetReason.Text.Trim();
            if (string.IsNullOrWhiteSpace(reason))
            {
                MessageBox.Show("Indique el motivo de la devolución.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            User? authorizedAdmin = null;
            using (var authDlg = new AdminAuthorizationDialog())
            {
                if (authDlg.ShowDialog() != DialogResult.OK || authDlg.AuthorizedAdmin == null)
                    return;
                authorizedAdmin = authDlg.AuthorizedAdmin;
            }

            var dto = new SupplierReturnDto
            {
                Id = _currentReturnId,
                ReturnNumber = _currentReturnNumber,
                SupplierId = sup.Id,
                SupplierName = sup.Name,
                Branch = CurrentBranch,
                Reason = reason,
                Notes = txtRetNotes.Text.Trim(),
                Items = _retItems.ToList()
            };

            var res = _returnService.SaveDraftReturn(dto, cur, authorizedAdmin);
            if (res.success)
            {
                _currentReturnId = res.returnId;
                _currentReturnNumber = res.returnNumber;
                SetReturnWorkflowState("saved_pending");
                LoadReturnsHistory();
                MessageBox.Show(res.message, "Devolución Guardada", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(res.message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void RecoverSavedReturn()
        {
            try
            {
                var pending = _returnService.GetPendingReturns(CurrentBranch);
                if (pending.Count == 0)
                {
                    MessageBox.Show($"No hay devoluciones guardadas en estado PENDIENTE para la sucursal '{CurrentBranch}'.", "Sin Pendientes", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                using var dlg = new Form
                {
                    Text = "Recuperar Devolución Guardada",
                    Size = new Size(760, 420),
                    StartPosition = FormStartPosition.CenterParent,
                    FormBorderStyle = FormBorderStyle.FixedDialog,
                    MaximizeBox = false,
                    MinimizeBox = false,
                    BackColor = Color.White,
                    Font = new Font("Segoe UI", 9.5f)
                };

                var dgv = new DataGridView
                {
                    Dock = DockStyle.Fill,
                    BackgroundColor = Color.White,
                    BorderStyle = BorderStyle.None,
                    RowHeadersVisible = false,
                    AllowUserToAddRows = false,
                    ReadOnly = true,
                    SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                    AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                    RowTemplate = { Height = 30 }
                };
                dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nº Devolución", FillWeight = 18 });
                dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha", FillWeight = 16 });
                dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Proveedor", FillWeight = 24 });
                dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Motivo", FillWeight = 28 });
                dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Total", FillWeight = 14, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });

                foreach (var p in pending)
                {
                    dgv.Rows.Add(p.ReturnNumber, p.CreatedAt.ToString("dd/MM/yyyy HH:mm"), p.SupplierName, p.Reason, $"C$ {p.TotalCost:N2}");
                }

                long? chosenId = null;
                void Pick()
                {
                    if (dgv.SelectedRows.Count == 0) return;
                    int idx = dgv.SelectedRows[0].Index;
                    if (idx >= 0 && idx < pending.Count)
                    {
                        chosenId = pending[idx].Id;
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                }

                dgv.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Pick(); };
                dgv.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Pick(); } };

                var pnlFoot = new Panel { Dock = DockStyle.Bottom, Height = 52, BackColor = Color.FromArgb(248, 250, 252) };
                var btnPick = new Button
                {
                    Text = "📂 Cargar Devolución",
                    Location = new Point(575, 8),
                    Size = new Size(165, 34),
                    BackColor = Color.FromArgb(217, 119, 6),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnPick.FlatAppearance.BorderSize = 0;
                btnPick.Click += (s, e) => Pick();
                pnlFoot.Controls.Add(btnPick);

                dlg.Controls.Add(dgv);
                dlg.Controls.Add(pnlFoot);

                if (dlg.ShowDialog() == DialogResult.OK && chosenId.HasValue)
                {
                    LoadReturnIntoEditor(chosenId.Value);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(Database.DbConfig.FormatError(ex, "Error al recuperar devoluciones"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadReturnIntoEditor(long returnId)
        {
            var full = _returnService.GetReturnWithItems(returnId);
            if (full == null)
            {
                MessageBox.Show("No se pudo cargar la devolución seleccionada.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            LoadSuppliers();
            ClearReturnForm();

            _currentReturnId = full.Id;
            _currentReturnNumber = full.ReturnNumber;

            for (int i = 0; i < cboRetSupplier.Items.Count; i++)
            {
                if (cboRetSupplier.Items[i] is Supplier s && s.Id == full.SupplierId)
                {
                    cboRetSupplier.SelectedIndex = i;
                    break;
                }
            }

            cboRetReason.Text = full.Reason;
            txtRetNotes.Text = full.Notes ?? "";
            _retItems.AddRange(full.Items);
            RefreshReturnGrid();

            SetReturnWorkflowState("saved_pending");
            tabMain.SelectedTab = tabNewReturn;
        }

        private void ApplySavedReturn()
        {
            var cur = AuthService.CurrentUser;
            if (cur == null) return;

            if (_currentReturnId <= 0)
            {
                MessageBox.Show("Primero debe guardar o recuperar una devolución pendiente.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            User? authorizedAdmin = null;
            using (var authDlg = new AdminAuthorizationDialog())
            {
                if (authDlg.ShowDialog() != DialogResult.OK || authDlg.AuthorizedAdmin == null)
                    return;
                authorizedAdmin = authDlg.AuthorizedAdmin;
            }

            long appliedId = _currentReturnId;
            var res = _returnService.ApplyReturn(appliedId, cur, authorizedAdmin);
            if (res.success)
            {
                MessageBox.Show(res.message, "Devolución Aplicada", MessageBoxButtons.OK, MessageBoxIcon.Information);
                var savedDto = _returnService.GetReturnWithItems(appliedId);
                ClearReturnForm();
                SetReturnWorkflowState("idle");
                LoadInventory();
                LoadReturnsHistory();
                if (savedDto != null)
                    ReportPrinter.PreviewSupplierReturn(savedDto);
            }
            else
            {
                MessageBox.Show(res.message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ═══════════════════════════════════════════════════════════
        // TAB 3: HISTORIAL DE DEVOLUCIONES A PROVEEDORES
        // ═══════════════════════════════════════════════════════════

        private void BuildReturnHistoryTab()
        {
            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = Color.White, Padding = new Padding(10, 8, 10, 8) };
            pnlTop.Controls.Add(new Label
            {
                Text = "📋 Devoluciones a Proveedores Registradas",
                Location = new Point(10, 14),
                AutoSize = true,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            });

            var flpRight = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 2, 0, 0),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular)
            };

            flpRight.Controls.Add(new Label { Text = "Desde:", AutoSize = true, Margin = new Padding(0, 6, 4, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            dtpRetFrom = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Width = 115,
                Value = DateTime.Today.AddDays(-7),
                Margin = new Padding(0, 2, 10, 0)
            };
            flpRight.Controls.Add(dtpRetFrom);

            flpRight.Controls.Add(new Label { Text = "Hasta:", AutoSize = true, Margin = new Padding(0, 6, 4, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            dtpRetTo = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Width = 115,
                Value = DateTime.Today,
                Margin = new Padding(0, 2, 10, 0)
            };
            dtpRetTo.ValueChanged += (s, e) =>
            {
                if (dtpRetTo.Value.Date < dtpRetFrom.Value.Date)
                    MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };
            flpRight.Controls.Add(dtpRetTo);

            btnRefreshHistory = new Button
            {
                Text = "Consultar",
                Size = new Size(100, 31),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 8, 0)
            };
            btnRefreshHistory.FlatAppearance.BorderSize = 0;
            btnRefreshHistory.Click += (s, e) => LoadReturnsHistory();
            flpRight.Controls.Add(btnRefreshHistory);

            btnPrintReturn = new Button
            {
                Text = "🖨️ Ver Comprobante",
                Size = new Size(155, 31),
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Enabled = false,
                Margin = new Padding(0, 0, 0, 0)
            };
            btnPrintReturn.FlatAppearance.BorderSize = 0;
            btnPrintReturn.Click += (s, e) => PrintSelectedReturn();
            flpRight.Controls.Add(btnPrintReturn);

            var btnExportHist = new Button
            {
                Text = "📊 Excel (CSV)",
                Size = new Size(120, 31),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 0, 0)
            };
            btnExportHist.FlatAppearance.BorderSize = 0;
            btnExportHist.Click += (s, e) => CsvExporter.ExportDataGridView(dgvRetHistory, $"Devoluciones_{CurrentBranch}");
            flpRight.Controls.Add(btnExportHist);

            pnlTop.Controls.Add(flpRight);

            dgvRetHistory = new DataGridView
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
            dgvRetHistory.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvRetHistory.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvRetHistory.ColumnHeadersHeight = 32;
            dgvRetHistory.EnableHeadersVisualStyles = false;

            dgvRetHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nº Devolución", FillWeight = 14 });
            dgvRetHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha", FillWeight = 13 });
            dgvRetHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Proveedor", FillWeight = 20 });
            dgvRetHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Motivo", FillWeight = 21 });
            dgvRetHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Total", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvRetHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Estado", Name = "colRetStatus", FillWeight = 10, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgvRetHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Realizado Por", FillWeight = 12 });
            dgvRetHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Autorizado Por", FillWeight = 12 });

            dgvRetHistory.SelectionChanged += (s, e) => btnPrintReturn.Enabled = dgvRetHistory.SelectedRows.Count > 0;
            dgvRetHistory.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= _returnsHistory.Count) return;
                var sel = _returnsHistory[e.RowIndex];
                if (sel.Status.Equals("pendiente", StringComparison.OrdinalIgnoreCase))
                    LoadReturnIntoEditor(sel.Id);
                else
                    PrintSelectedReturn();
            };

            tabReturnHistory.Controls.Add(dgvRetHistory);
            tabReturnHistory.Controls.Add(pnlTop);
        }

        public void LoadReturnsHistory()
        {
            if (dtpRetTo.Value.Date < dtpRetFrom.Value.Date)
            {
                MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                dtpRetTo.Focus();
                return;
            }

            try
            {
                _returnsHistory = _returnService.GetReturns(CurrentBranch, dtpRetFrom.Value, dtpRetTo.Value);
                dgvRetHistory.Rows.Clear();
                foreach (var r in _returnsHistory)
                {
                    bool isPending = r.Status.Equals("pendiente", StringComparison.OrdinalIgnoreCase);
                    int idx = dgvRetHistory.Rows.Add(
                        r.ReturnNumber,
                        r.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                        r.SupplierName,
                        r.Reason,
                        $"C$ {r.TotalCost:N2}",
                        isPending ? "PENDIENTE" : "APLICADO",
                        r.CreatedByName,
                        r.AuthorizedByName ?? "—"
                    );
                    var stCell = dgvRetHistory.Rows[idx].Cells["colRetStatus"];
                    stCell.Style.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
                    stCell.Style.ForeColor = isPending ? Color.FromArgb(217, 119, 6) : Color.FromArgb(5, 150, 105);
                }
                btnPrintReturn.Enabled = dgvRetHistory.SelectedRows.Count > 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show(Database.DbConfig.FormatError(ex, "Error al cargar historial de devoluciones"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void PrintSelectedReturn()
        {
            if (dgvRetHistory.SelectedRows.Count == 0) return;
            int idx = dgvRetHistory.SelectedRows[0].Index;
            if (idx < 0 || idx >= _returnsHistory.Count) return;

            var full = _returnService.GetReturnWithItems(_returnsHistory[idx].Id);
            if (full != null)
                ReportPrinter.PreviewSupplierReturn(full);
        }

        // ═══════════════════════════════════════════════════════════
        // CATÁLOGO DE PRODUCTOS, STOCK BAJO Y LOTES A DEVOLUCIÓN
        // ═══════════════════════════════════════════════════════════

        private void OpenCreateProductDialog()
        {
            using var auth = new AdminAuthorizationDialog(requireSuperAdmin: false);
            if (auth.ShowDialog() != DialogResult.OK || auth.AuthorizedAdmin == null)
                return;

            using var dlg = new Form
            {
                Text = $"Nuevo Producto ({CurrentBranch})",
                ClientSize = new Size(520, 675),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };

            var lblBc = new Label { Text = "Código de Barras:", Location = new Point(22, 18), AutoSize = true };
            var txtBc = new TextBox { Location = new Point(22, 40), Width = 230 };

            var lblMin = new Label { Text = "Stock Mínimo (*):", Location = new Point(270, 18), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var txtMin = new TextBox { Location = new Point(270, 40), Width = 228, Text = "5" };

            var lblName = new Label { Text = "Nombre del Producto (*):", Location = new Point(22, 76), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var txtName = new TextBox { Location = new Point(22, 98), Width = 476 };

            var lblDesc = new Label { Text = "Descripción / Presentación:", Location = new Point(22, 134), AutoSize = true };
            var txtDesc = new TextBox { Location = new Point(22, 156), Width = 476 };

            var lblCat = new Label { Text = "Categoría / Departamento:", Location = new Point(22, 192), AutoSize = true };
            var txtCat = new TextBox { Location = new Point(22, 214), Width = 230, PlaceholderText = "Ej. Abarrotes, Ferretería, Analgésicos..." };

            var lblBrand = new Label { Text = "Marca / Laboratorio:", Location = new Point(270, 192), AutoSize = true };
            var txtBrand = new TextBox { Location = new Point(270, 214), Width = 228, PlaceholderText = "Ej. Genérico, Bayer, Truper..." };

            var lblSup = new Label { Text = "Proveedor Asignado (*):", Location = new Point(22, 250), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var cboSup = new ComboBox { Location = new Point(22, 272), Width = 476, DropDownStyle = ComboBoxStyle.DropDownList };
            PopulateRequiredSupplierCombo(cboSup, null);

            var lblCost = new Label { Text = $"Costo Inicial ({Database.DbConfig.CurrencySymbol}):", Location = new Point(22, 310), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var txtCost = new TextBox { Location = new Point(22, 332), Width = 230, Text = "0.00" };

            var lblTax = new Label { Text = "IVA (%):", Location = new Point(270, 310), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var txtTax = new TextBox { Location = new Point(270, 332), Width = 228, Text = "15" };

            var lblUtil = new Label { Text = "Utilidad (%):", Location = new Point(22, 368), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var txtUtil = new TextBox { Location = new Point(22, 390), Width = 230, Text = "0.00" };

            var lblPrice = new Label { Text = $"Precio Venta ({Database.DbConfig.CurrencySymbol}):", Location = new Point(270, 368), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var txtPrice = new TextBox
            {
                Location = new Point(270, 390),
                Width = 228,
                Text = "0.00",
                ReadOnly = true,
                BackColor = Color.FromArgb(241, 245, 249)
            };

            var lblProfitInfo = new Label
            {
                Text = $"Ganancia neta: {Database.DbConfig.CurrencySymbol} 0.00  |  Margen total: 0.0%",
                Location = new Point(22, 424),
                Size = new Size(476, 24),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(5, 150, 105)
            };

            void RefreshProfitLabel(decimal cVal, decimal saleVal, decimal tVal)
            {
                decimal taxFactor = 1m + (Math.Max(0m, tVal) / 100m);
                decimal netSale = taxFactor > 0 ? (saleVal / taxFactor) : saleVal;
                decimal profitMoney = netSale - cVal;
                decimal marginPct = cVal > 0 ? Math.Round(((saleVal - cVal) / cVal) * 100m, 1) : 0m;
                lblProfitInfo.Text = $"Ganancia neta: {Database.DbConfig.CurrencySymbol} {profitMoney:N2}  |  Margen total: {marginPct:N1}%";
                lblProfitInfo.ForeColor = profitMoney < 0 ? Color.FromArgb(220, 38, 38) : Color.FromArgb(5, 150, 105);
            }

            void RecalculateFromUtility()
            {
                if (!TryParseDecimal(txtCost.Text, out decimal cVal) || cVal < 0) cVal = 0m;
                if (!TryParseDecimal(txtTax.Text, out decimal tVal) || tVal < 0) tVal = 0m;
                if (!TryParseDecimal(txtUtil.Text, out decimal uVal)) uVal = 0m;
                decimal sale = Math.Round(cVal * (1m + (uVal / 100m)) * (1m + (tVal / 100m)), 2);
                txtPrice.Text = sale.ToString("0.00", CultureInfo.InvariantCulture);
                RefreshProfitLabel(cVal, sale, tVal);
            }

            txtCost.TextChanged += (s, e) => RecalculateFromUtility();
            txtTax.TextChanged += (s, e) => RecalculateFromUtility();
            txtUtil.TextChanged += (s, e) => RecalculateFromUtility();

            var lblUnit = new Label { Text = "Unidad de Compra:", Location = new Point(22, 456), AutoSize = true };
            var txtUnit = new TextBox { Location = new Point(22, 478), Width = 230, Text = "Unidad", PlaceholderText = "Ej. Unidad, Caja, Bulto, Docena" };

            var lblFactor = new Label { Text = "Unidades por Empaque:", Location = new Point(270, 456), AutoSize = true };
            var nudFactor = new NumericUpDown { Location = new Point(270, 478), Width = 228, Minimum = 1, Maximum = 10000, Value = 1 };

            var lblStock = new Label { Text = "Stock Inicial:", Location = new Point(22, 512), AutoSize = true };
            var txtStock = new TextBox
            {
                Location = new Point(22, 534),
                Width = 95,
                Text = "0",
                ReadOnly = true,
                BackColor = Color.FromArgb(241, 245, 249)
            };
            var lblStockNote = new Label
            {
                Text = "Solo se incrementa mediante Entrada de Mercadería.",
                Location = new Point(126, 537),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Italic),
                ForeColor = Color.FromArgb(100, 116, 139)
            };

            var chkGlobal = new CheckBox
            {
                Text = "Disponible en todas las sucursales (Catálogo Global)",
                Location = new Point(22, 566),
                AutoSize = true,
                Checked = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 58, 138)
            };

            var btnSave = new Button
            {
                Text = "Crear Producto",
                Location = new Point(22, 604),
                Size = new Size(476, 42),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += (s, e) =>
            {
                if (!TryParseDecimal(txtCost.Text, out decimal c) || c < 0)
                {
                    MessageBox.Show("Costo inválido.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (!TryParseDecimal(txtTax.Text, out decimal tax) || tax < 0)
                    tax = 0m;
                if (!TryParseDecimal(txtPrice.Text, out decimal p) || p < 0)
                {
                    MessageBox.Show("Precio de venta inválido.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                int.TryParse(txtMin.Text.Trim(), out int minStk);
                if (cboSup.SelectedItem is not Supplier selSup || selSup.Id <= 0)
                {
                    MessageBox.Show("Debe asignar un proveedor al producto.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    cboSup.Focus();
                    return;
                }
                long? supId = selSup.Id;

                var res = _catalogService.CreateProduct(
                    txtName.Text, txtBc.Text, txtDesc.Text, c, p, tax, minStk, 0, CurrentBranch,
                    supId, txtCat.Text, txtBrand.Text, txtUnit.Text, (int)nudFactor.Value, chkGlobal.Checked);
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

            dlg.Controls.AddRange(new Control[] {
                lblBc, txtBc, lblMin, txtMin, lblName, txtName, lblDesc, txtDesc,
                lblCat, txtCat, lblBrand, txtBrand, lblSup, cboSup,
                lblCost, txtCost, lblTax, txtTax, lblUtil, txtUtil, lblPrice, txtPrice, lblProfitInfo,
                lblUnit, txtUnit, lblFactor, nudFactor,
                lblStock, txtStock, lblStockNote, chkGlobal, btnSave
            });

            if (dlg.ShowDialog() == DialogResult.OK)
                LoadInventory();
        }

        private void OpenEditProductMetaDialog()
        {
            if (dgvInventory.SelectedRows.Count == 0) return;
            int idx = dgvInventory.SelectedRows[0].Index;
            if (idx < 0 || idx >= _filteredProducts.Count) return;

            var prod = _filteredProducts[idx];
            using var auth = new AdminAuthorizationDialog(requireSuperAdmin: false);
            if (auth.ShowDialog() != DialogResult.OK || auth.AuthorizedAdmin == null)
                return;

            int curMin = _minStockMap.TryGetValue(prod.Id, out int ms) ? ms : 5;

            using var dlg = new Form
            {
                Text = $"Editar Datos de Producto #{prod.Id}",
                ClientSize = new Size(460, 495),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };

            var lblBc = new Label { Text = "Código de Barras:", Location = new Point(20, 16), AutoSize = true };
            var txtBc = new TextBox { Location = new Point(20, 38), Width = 205, Text = prod.Barcode ?? "" };

            var lblMin = new Label { Text = "Stock Mínimo:", Location = new Point(240, 16), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var txtMin = new TextBox { Location = new Point(240, 38), Width = 200, Text = curMin.ToString() };

            var lblName = new Label { Text = "Nombre del Producto (*):", Location = new Point(20, 72), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var txtName = new TextBox { Location = new Point(20, 94), Width = 420, Text = prod.Name };

            var lblDesc = new Label { Text = "Descripción:", Location = new Point(20, 128), AutoSize = true };
            var txtDesc = new TextBox { Location = new Point(20, 150), Width = 420, Text = prod.Description ?? "" };

            var lblCat = new Label { Text = "Categoría / Departamento:", Location = new Point(20, 184), AutoSize = true };
            var txtCat = new TextBox { Location = new Point(20, 206), Width = 205, Text = prod.Category ?? "" };

            var lblBrand = new Label { Text = "Marca / Laboratorio:", Location = new Point(240, 184), AutoSize = true };
            var txtBrand = new TextBox { Location = new Point(240, 206), Width = 200, Text = prod.Brand ?? "" };

            var lblUnit = new Label { Text = "Unidad de Compra:", Location = new Point(20, 240), AutoSize = true };
            var txtUnit = new TextBox { Location = new Point(20, 262), Width = 205, Text = string.IsNullOrWhiteSpace(prod.PurchaseUnit) ? "Unidad" : prod.PurchaseUnit };

            var lblFactor = new Label { Text = "Unidades por Empaque:", Location = new Point(240, 240), AutoSize = true };
            var nudFactor = new NumericUpDown { Location = new Point(240, 262), Width = 200, Minimum = 1, Maximum = 10000, Value = Math.Max(1, prod.ConversionFactor) };

            var lblSup = new Label { Text = "Proveedor Asignado (*):", Location = new Point(20, 296), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var cboSup = new ComboBox { Location = new Point(20, 318), Width = 420, DropDownStyle = ComboBoxStyle.DropDownList };
            PopulateRequiredSupplierCombo(cboSup, prod.SupplierId);

            var chkGlobal = new CheckBox
            {
                Text = "Disponible en todas las sucursales (Catálogo Global)",
                Location = new Point(20, 352),
                AutoSize = true,
                Checked = string.IsNullOrWhiteSpace(prod.Branch),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 58, 138)
            };

            var lblNote = new Label
            {
                Text = "Nota: Costos y precios solo pueden modificarse con Superadmin.",
                Location = new Point(20, 384),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.2f, FontStyle.Italic),
                ForeColor = Color.FromArgb(100, 116, 139)
            };

            var btnSave = new Button
            {
                Text = "Guardar Cambios",
                Location = new Point(20, 420),
                Size = new Size(420, 40),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += (s, e) =>
            {
                int.TryParse(txtMin.Text.Trim(), out int minStk);
                if (cboSup.SelectedItem is not Supplier selSup || selSup.Id <= 0)
                {
                    MessageBox.Show("Debe asignar un proveedor al producto.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    cboSup.Focus();
                    return;
                }
                long? supId = selSup.Id;

                var res = _catalogService.UpdateProductMetadata(
                    prod.Id, txtName.Text, txtBc.Text, txtDesc.Text, minStk, supId,
                    txtCat.Text, txtBrand.Text, txtUnit.Text, (int)nudFactor.Value, chkGlobal.Checked, CurrentBranch);
                if (res.success)
                {
                    MessageBox.Show(res.message, "Éxito", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(res.message, "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            dlg.Controls.AddRange(new Control[] { lblBc, txtBc, lblMin, txtMin, lblName, txtName, lblDesc, txtDesc, lblCat, txtCat, lblBrand, txtBrand, lblUnit, txtUnit, lblFactor, nudFactor, lblSup, cboSup, chkGlobal, lblNote, btnSave });
            if (dlg.ShowDialog() == DialogResult.OK)
                LoadInventory();
        }

        private static bool TryParseDecimal(string? text, out decimal value)
        {
            string normalized = (text ?? string.Empty).Trim().Replace(",", ".");
            return decimal.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out value);
        }

        private void PopulateRequiredSupplierCombo(ComboBox cboSup, long? currentSupplierId)
        {
            cboSup.Items.Clear();
            var suppliers = _branchService.GetAllSuppliers();
            if (suppliers.Count == 0)
            {
                cboSup.Items.Add(new Supplier { Id = 0, Name = "(No hay proveedores registrados)" });
                cboSup.SelectedIndex = 0;
                return;
            }

            if (currentSupplierId.HasValue && currentSupplierId.Value > 0)
            {
                int selIdx = 0;
                foreach (var sup in suppliers)
                {
                    int idx = cboSup.Items.Add(sup);
                    if (sup.Id == currentSupplierId.Value)
                        selIdx = idx;
                }
                cboSup.SelectedIndex = selIdx;
            }
            else
            {
                cboSup.Items.Add(new Supplier { Id = 0, Name = "(Sin Proveedor)" });
                foreach (var sup in suppliers)
                    cboSup.Items.Add(sup);
                cboSup.SelectedIndex = 0;

                cboSup.DropDown += (s, e) =>
                {
                    if (cboSup.Items.Count > 0 && cboSup.Items[0] is Supplier placeholder && placeholder.Id == 0)
                        cboSup.Items.RemoveAt(0);
                };
            }
        }

        private void OpenLowStockSuggestedOrderDialog()
        {
            List<LowStockProductDto> lowItems;
            try
            {
                lowItems = _catalogService.GetLowStockProducts(CurrentBranch);
            }
            catch (Exception ex)
            {
                MessageBox.Show(Database.DbConfig.FormatError(ex, "Error al consultar stock mínimo"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (lowItems.Count == 0)
            {
                MessageBox.Show($"Todos los productos en {CurrentBranch} están por encima de su stock mínimo.", "Inventario Saludable", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var suppliers = _branchService.GetAllSuppliers();

            using var dlg = new Form
            {
                Text = $"Productos con Stock Bajo — {CurrentBranch}",
                Size = new Size(760, 480),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };

            var pnlTop = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(12, 8, 12, 6), FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            pnlTop.Controls.Add(new Label { Text = "Proveedor para Pedido Sugerido:", AutoSize = true, Margin = new Padding(0, 6, 6, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            var cboSup = new ComboBox { Width = 260, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 2, 12, 0) };
            foreach (var sup in suppliers) cboSup.Items.Add(sup);
            if (cboSup.Items.Count > 0) cboSup.SelectedIndex = 0;
            pnlTop.Controls.Add(cboSup);

            var dgvLow = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 28 }
            };
            dgvLow.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 15 });
            dgvLow.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 36 });
            dgvLow.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Stock Actual", FillWeight = 12 });
            dgvLow.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Mínimo", FillWeight = 11 });
            dgvLow.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sugerido Pedir", FillWeight = 13 });
            dgvLow.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Unit.", FillWeight = 13 });

            foreach (var it in lowItems)
            {
                dgvLow.Rows.Add(it.Barcode, it.ProductName, it.CurrentStock, it.MinStock, it.SuggestedQty, $"{Database.DbConfig.CurrencySymbol} {it.UnitCost:N2}");
            }

            var pnlBottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(12, 8, 12, 8), FlowDirection = FlowDirection.RightToLeft };
            var btnGen = new Button
            {
                Text = "📝 Generar Pedido Sugerido (Pendiente)",
                Size = new Size(275, 34),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnGen.FlatAppearance.BorderSize = 0;
            btnGen.Click += (s, e) =>
            {
                if (cboSup.SelectedItem is not Supplier sup)
                {
                    MessageBox.Show("Seleccione un proveedor.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                using var auth = new AdminAuthorizationDialog(requireSuperAdmin: false);
                if (auth.ShowDialog() != DialogResult.OK || auth.AuthorizedAdmin == null)
                    return;

                var res = _catalogService.CreateSuggestedOrder(CurrentBranch, sup.Id, lowItems, auth.AuthorizedAdmin);
                if (res.success)
                {
                    MessageBox.Show(res.message, "Pedido Generado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(res.message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            pnlBottom.Controls.Add(btnGen);

            dlg.Controls.Add(dgvLow);
            dlg.Controls.Add(pnlBottom);
            dlg.Controls.Add(pnlTop);
            dlg.ShowDialog();
        }

        private void HandleBatchSendToReturn(ProductBatchDto batch)
        {
            var prod = _productService.FindByBarcode(batch.Barcode, CurrentBranch)
                ?? _productService.SearchProducts(batch.ProductName, CurrentBranch).FirstOrDefault();

            tabMain.SelectedTab = tabNewReturn;
            if (!btnSaveReturn.Enabled)
            {
                StartNewReturn();
                if (!btnSaveReturn.Enabled) return;
            }

            if (prod != null)
            {
                _retSelectedProduct = prod;
                txtRetSearchProd.Text = $"{prod.Barcode} - {prod.Name}";
                txtRetStock.Text = prod.Stock.ToString();
                txtRetCost.Text = prod.Cost.ToString("N2");
                txtRetQty.Text = Math.Min(batch.Quantity, Math.Max(1, prod.Stock)).ToString();
                cboRetReason.SelectedIndex = 0;
                txtRetNotes.Text = $"Lote {batch.BatchNumber} (Vence {batch.ExpirationDate:dd/MM/yyyy})";
                txtRetQty.Focus();
            }
        }
    }
}
