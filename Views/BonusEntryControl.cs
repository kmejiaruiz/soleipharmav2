using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Views
{
    public class BonusEntryControl : UserControl
    {
        private readonly ProductService _productService = new();
        private readonly GoodsEntryService _entryService = new();
        private readonly BranchService _branchService = new();

        private TabControl tabMain = null!;
        private TabPage tabNueva = null!;
        private TabPage tabHistorial = null!;

        private ComboBox cboSupplier = null!;
        private TextBox txtReference = null!;
        private TextBox txtNotes = null!;
        private TextBox txtSearchProd = null!;
        private NumericUpDown nudQtyBonus = null!;
        private CheckBox chkByPackage = null!;
        private Button btnAddItem = null!;
        private DataGridView dgvItems = null!;
        private Label lblTotalUnits = null!;
        private Button btnAplicar = null!;
        private Button btnVerBoleta = null!;

        private DataGridView dgvHistory = null!;
        private Button btnRefreshHistory = null!;

        private Product? _selectedProduct = null;
        private readonly List<GoodsEntryItemDto> _items = new();
        private long _lastSavedBonusId = 0;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

        public BonusEntryControl()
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
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };

            tabNueva = new TabPage("🎁 Nueva Entrada por Bonificación") { BackColor = Color.FromArgb(245, 247, 250) };
            tabHistorial = new TabPage("📋 Historial de Bonificaciones") { BackColor = Color.FromArgb(245, 247, 250) };

            BuildNuevaTab();
            BuildHistorialTab();

            tabMain.TabPages.Add(tabNueva);
            tabMain.TabPages.Add(tabHistorial);
            tabMain.SelectedIndexChanged += (s, e) =>
            {
                if (tabMain.SelectedTab == tabHistorial)
                    LoadHistory();
            };

            this.Controls.Add(tabMain);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (tabMain.SelectedTab == tabNueva)
            {
                switch (keyData)
                {
                    case Keys.F4:
                        if (btnAplicar.Enabled) SaveBonusEntry();
                        return true;
                    case Keys.F5:
                        if (btnVerBoleta.Enabled && _lastSavedBonusId > 0) ShowBonusReceipt(_lastSavedBonusId);
                        return true;
                    case Keys.F6:
                        txtSearchProd.Focus();
                        txtSearchProd.SelectAll();
                        return true;
                    case Keys.F9:
                        ClearForm();
                        return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void BuildNuevaTab()
        {
            var pnlTopBanner = new Panel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = Color.FromArgb(238, 242, 255)
            };

            var lblBanner = new Label
            {
                Text = "🎁 Entradas por Bonificación — Mercadería recibida sin costo de factura (suma directo al inventario)",
                Location = new Point(12, 13),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(49, 46, 129)
            };

            var btnClear = new Button
            {
                Text = "F9 Limpiar",
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Size = new Size(100, 30),
                BackColor = Color.White,
                ForeColor = Color.FromArgb(71, 85, 105),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnClear.Click += (s, e) => ClearForm();

            pnlTopBanner.Controls.AddRange(new Control[] { lblBanner, btnClear });
            pnlTopBanner.Resize += (s, e) => btnClear.Location = new Point(pnlTopBanner.Width - 112, 8);

            var pnlHeader = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Color.White };
            var flpHeader = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(8, 6, 8, 4),
                BackColor = Color.Transparent
            };

            var lblSup = new Label { Text = "Proveedor:", AutoSize = true, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 5, 4, 0) };
            cboSupplier = new ComboBox
            {
                Width = 210,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9f),
                Margin = new Padding(0, 2, 14, 0)
            };

            var lblRef = new Label { Text = "Nº Referencia / Doc:", AutoSize = true, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 5, 4, 0) };
            txtReference = new TextBox
            {
                Width = 150,
                Font = new Font("Segoe UI", 9f),
                PlaceholderText = "Ej: BON-001 (opcional)",
                Margin = new Padding(0, 2, 14, 0)
            };

            var lblNote = new Label { Text = "Notas:", AutoSize = true, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 5, 4, 0) };
            txtNotes = new TextBox
            {
                Width = 300,
                Font = new Font("Segoe UI", 9f),
                Margin = new Padding(0, 2, 0, 0)
            };

            flpHeader.Controls.AddRange(new Control[] { lblSup, cboSupplier, lblRef, txtReference, lblNote, txtNotes });
            pnlHeader.Controls.Add(flpHeader);

            var pnlAdd = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Color.FromArgb(250, 251, 252) };
            var flpAdd = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(8, 6, 8, 4),
                BackColor = Color.Transparent
            };

            var lblP = new Label { Text = "Producto (F6):", AutoSize = true, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 5, 4, 0) };
            txtSearchProd = new TextBox
            {
                Width = 240,
                Font = new Font("Segoe UI", 9f),
                PlaceholderText = "Código, nombre o %%%%%...",
                Margin = new Padding(0, 2, 4, 0)
            };
            txtSearchProd.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SearchProduct(); } };

            var btnFind = new Button { Text = "🔍", Size = new Size(30, 26), FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 1, 12, 0) };
            btnFind.Click += (s, e) => SearchProduct();

            var lblQty = new Label { Text = "Cantidad Bonificada:", AutoSize = true, Font = new Font("Segoe UI", 9f), Margin = new Padding(0, 5, 4, 0) };
            nudQtyBonus = new NumericUpDown
            {
                Width = 75,
                Minimum = 1,
                Maximum = 99999,
                Value = 1,
                Font = new Font("Segoe UI", 9f),
                Margin = new Padding(0, 2, 12, 0)
            };

            btnAddItem = new Button
            {
                Text = "+ Agregar",
                Size = new Size(96, 28),
                BackColor = Color.FromArgb(79, 70, 229),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 10, 0)
            };
            btnAddItem.FlatAppearance.BorderSize = 0;
            btnAddItem.Click += (s, e) => AddItemToList();

            chkByPackage = new CheckBox
            {
                Text = "Por empaque",
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(79, 70, 229),
                Margin = new Padding(0, 4, 0, 0),
                Visible = false
            };

            flpAdd.Controls.AddRange(new Control[] { lblP, txtSearchProd, btnFind, lblQty, nudQtyBonus, btnAddItem, chkByPackage });
            pnlAdd.Controls.Add(flpAdd);

            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 55,
                BackColor = Color.FromArgb(15, 23, 42)
            };

            lblTotalUnits = new Label
            {
                Text = "TOTAL BONIFICADO: 0 uds.",
                Location = new Point(15, 16),
                AutoSize = true,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.White
            };

            btnAplicar = new Button
            {
                Text = "F4 Aplicar Bonificación",
                Size = new Size(195, 36),
                BackColor = Color.FromArgb(148, 163, 184),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Enabled = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnAplicar.FlatAppearance.BorderSize = 0;
            btnAplicar.Click += (s, e) => SaveBonusEntry();

            btnVerBoleta = new Button
            {
                Text = "F5 Ver Boleta",
                Size = new Size(135, 36),
                BackColor = Color.FromArgb(148, 163, 184),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Enabled = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnVerBoleta.FlatAppearance.BorderSize = 0;
            btnVerBoleta.Click += (s, e) => { if (_lastSavedBonusId > 0) ShowBonusReceipt(_lastSavedBonusId); };

            pnlBottom.Controls.AddRange(new Control[] { lblTotalUnits, btnAplicar, btnVerBoleta });
            pnlBottom.Resize += (s, e) =>
            {
                btnVerBoleta.Location = new Point(pnlBottom.Width - 148, 9);
                btnAplicar.Location = new Point(pnlBottom.Width - 353, 9);
            };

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

            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ID", Name = "colId", FillWeight = 7, ReadOnly = true });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", Name = "colCode", FillWeight = 16, ReadOnly = true });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", Name = "colName", FillWeight = 34, ReadOnly = true });

            var colBon = new DataGridViewTextBoxColumn { HeaderText = "Cant. Bonificada ✏", Name = "colBonus", FillWeight = 14 };
            colBon.DefaultCellStyle.BackColor = Color.FromArgb(238, 242, 255);
            dgvItems.Columns.Add(colBon);

            var colBatch = new DataGridViewTextBoxColumn { HeaderText = "Lote ✏", Name = "colBatch", FillWeight = 13 };
            colBatch.DefaultCellStyle.BackColor = Color.FromArgb(254, 249, 195);
            dgvItems.Columns.Add(colBatch);

            var colExpiry = new DataGridViewTextBoxColumn { HeaderText = "Vence (dd/MM/yyyy) ✏", Name = "colExpiry", FillWeight = 15 };
            colExpiry.DefaultCellStyle.BackColor = Color.FromArgb(254, 249, 195);
            dgvItems.Columns.Add(colExpiry);

            var colDel = new DataGridViewButtonColumn { HeaderText = "", Name = "colDelete", Text = "✕", UseColumnTextForButtonValue = true, FillWeight = 5 };
            dgvItems.Columns.Add(colDel);

            dgvItems.CellEndEdit += DgvItems_CellEndEdit;
            dgvItems.CellContentClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == dgvItems.Columns["colDelete"]!.Index)
                {
                    _items.RemoveAt(e.RowIndex);
                    RefreshGrid();
                }
            };

            pnlCenter.Controls.Add(dgvItems);
            ApplyBusinessProfile();

            tabNueva.Controls.Add(pnlCenter);
            tabNueva.Controls.Add(pnlBottom);
            tabNueva.Controls.Add(pnlAdd);
            tabNueva.Controls.Add(pnlHeader);
            tabNueva.Controls.Add(pnlTopBanner);
        }

        private void BuildHistorialTab()
        {
            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 42 };
            var lblTitle = new Label
            {
                Text = "📋 Historial de Entradas por Bonificación",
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
                BackColor = Color.FromArgb(79, 70, 229),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnRefreshHistory.FlatAppearance.BorderSize = 0;
            btnRefreshHistory.Click += (s, e) => LoadHistory();

            pnlTop.Controls.AddRange(new Control[] { lblTitle, btnRefreshHistory });
            pnlTop.Resize += (s, e) => btnRefreshHistory.Location = new Point(pnlTop.Width - 125, 5);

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

            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ID", Name = "hId", FillWeight = 6 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Referencia", Name = "hRef", FillWeight = 14 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Proveedor", Name = "hSup", FillWeight = 18 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sucursal", Name = "hBranch", FillWeight = 12 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Unidades", Name = "hUnits", FillWeight = 10 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Notas", Name = "hNotes", FillWeight = 18 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Autorizado", Name = "hAdmin", FillWeight = 11 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha", Name = "hDate", FillWeight = 13 });
            dgvHistory.Columns.Add(new DataGridViewButtonColumn
            {
                HeaderText = "Boleta",
                Name = "hBtnReceipt",
                Text = "📄 Ver Boleta",
                UseColumnTextForButtonValue = true,
                FillWeight = 10
            });

            dgvHistory.CellContentClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == dgvHistory.Columns["hBtnReceipt"]!.Index)
                {
                    long bid = Convert.ToInt64(dgvHistory.Rows[e.RowIndex].Cells["hId"].Value);
                    ShowBonusReceipt(bid);
                }
            };
            dgvHistory.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0)
                {
                    long bid = Convert.ToInt64(dgvHistory.Rows[e.RowIndex].Cells["hId"].Value);
                    ShowBonusReceipt(bid);
                }
            };

            tabHistorial.Controls.Add(dgvHistory);
            tabHistorial.Controls.Add(pnlTop);
        }

        public void ApplyBusinessProfile()
        {
            if (dgvItems == null) return;
            bool showBatches = AppConfig.Current.EnableBatchesAndExpiry;
            if (dgvItems.Columns["colBatch"] != null)
                dgvItems.Columns["colBatch"]!.Visible = showBatches;
            if (dgvItems.Columns["colExpiry"] != null)
                dgvItems.Columns["colExpiry"]!.Visible = showBatches;
        }

        public void LoadSuppliers()
        {
            try
            {
                var suppliers = _branchService.GetAllSuppliers();
                cboSupplier.Items.Clear();
                foreach (var sup in suppliers) cboSupplier.Items.Add(sup);
                if (cboSupplier.Items.Count > 0 && cboSupplier.SelectedIndex < 0)
                    cboSupplier.SelectedIndex = 0;
            }
            catch { }
        }

        public void LoadHistory()
        {
            dgvHistory.Rows.Clear();
            try
            {
                using var conn = DbConfig.GetConnection();
                PayablesService.EnsureSchema(conn);
                string sql = @"
                    SELECT be.id, be.reference_number,
                           COALESCE(s.name, 'N/A') AS supplier_name,
                           be.branch, be.total_units, COALESCE(be.notes, '') AS notes,
                           COALESCE(u.username, 'N/A') AS admin_name,
                           be.created_at
                    FROM bonus_entries be
                    LEFT JOIN suppliers s ON be.supplier_id = s.id
                    LEFT JOIN users u ON be.created_by = u.id
                    WHERE be.branch = @branch
                    ORDER BY be.id DESC
                    LIMIT 100;";

                using var cmd = new MySqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@branch", CurrentBranch);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    dgvHistory.Rows.Add(
                        reader["id"],
                        reader["reference_number"]?.ToString() ?? "",
                        reader["supplier_name"]?.ToString() ?? "",
                        reader["branch"]?.ToString() ?? "",
                        reader["total_units"],
                        reader["notes"]?.ToString() ?? "",
                        reader["admin_name"]?.ToString() ?? "",
                        Convert.ToDateTime(reader["created_at"]).ToString("dd/MM/yyyy HH:mm"),
                        "📄 Ver Boleta"
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(DbConfig.FormatError(ex, "Error al cargar historial de bonificaciones"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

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
                    prod = ProductPickerDialog.Pick(
                        list,
                        $"Catálogo de Productos — {supTitle} ({CurrentBranch})",
                        term);
                }
            }

            if (prod != null)
            {
                _selectedProduct = prod;
                txtSearchProd.Text = $"{prod.Barcode} - {prod.Name}";
                nudQtyBonus.Value = 1;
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
                nudQtyBonus.Focus();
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

            int factor = (chkByPackage.Visible && chkByPackage.Checked && _selectedProduct.ConversionFactor > 1)
                ? _selectedProduct.ConversionFactor
                : 1;

            _items.Add(new GoodsEntryItemDto
            {
                ProductId = _selectedProduct.Id,
                Barcode = _selectedProduct.Barcode ?? "",
                ProductName = _selectedProduct.Name,
                QuantityBonus = (int)nudQtyBonus.Value * factor
            });

            _selectedProduct = null;
            txtSearchProd.Clear();
            nudQtyBonus.Value = 1;
            chkByPackage.Checked = false;
            chkByPackage.Visible = false;
            txtSearchProd.Focus();

            RefreshGrid();
        }

        private void DgvItems_CellEndEdit(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _items.Count) return;
            var item = _items[e.RowIndex];

            if (e.ColumnIndex == dgvItems.Columns["colBonus"]!.Index)
            {
                if (int.TryParse(dgvItems.Rows[e.RowIndex].Cells["colBonus"].Value?.ToString(), out int qb) && qb > 0)
                    item.QuantityBonus = qb;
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
                }
            }

            RefreshGrid();
        }

        private void RefreshGrid()
        {
            dgvItems.Rows.Clear();
            foreach (var it in _items)
            {
                dgvItems.Rows.Add(
                    it.ProductId,
                    it.Barcode,
                    it.ProductName,
                    it.QuantityBonus,
                    it.BatchNumber ?? "",
                    it.ExpirationDate.HasValue ? it.ExpirationDate.Value.ToString("dd/MM/yyyy") : ""
                );
            }

            int totalUnits = _items.Sum(x => x.QuantityBonus);
            lblTotalUnits.Text = $"TOTAL BONIFICADO: {totalUnits} uds.";

            btnAplicar.Enabled = _items.Count > 0;
            btnAplicar.BackColor = btnAplicar.Enabled
                ? Color.FromArgb(16, 185, 129)
                : Color.FromArgb(148, 163, 184);

            btnVerBoleta.Enabled = _lastSavedBonusId > 0;
            btnVerBoleta.BackColor = btnVerBoleta.Enabled
                ? Color.FromArgb(99, 102, 241)
                : Color.FromArgb(148, 163, 184);
        }

        private void ShowBonusReceipt(long bonusId)
        {
            var data = _entryService.LoadBonusEntryById(bonusId);
            if (!data.found)
            {
                MessageBox.Show("No se pudo cargar la boleta de bonificación.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            using var dlg = new BonusEntryReceiptDialog(
                data.id, data.referenceNumber, data.supplierName, data.branch,
                data.date, data.receivedBy, data.authorizedBy,
                data.totalUnits, data.notes, data.items);
            dlg.ShowDialog();
        }

        private void SaveBonusEntry()
        {
            if (cboSupplier.SelectedItem is not Supplier supplier)
            {
                MessageBox.Show("Seleccione un proveedor.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (_items.Count == 0)
            {
                MessageBox.Show("Agregue al menos un producto bonificado.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using var authDialog = new AdminAuthorizationDialog();
            if (authDialog.ShowDialog() != DialogResult.OK || authDialog.AuthorizedAdmin == null)
            {
                MessageBox.Show("Entrada por bonificación no autorizada.", "Cancelado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var res = _entryService.ProcessBonusEntry(
                supplier.Id,
                txtReference.Text.Trim(),
                CurrentBranch,
                txtNotes.Text.Trim(),
                _items,
                authDialog.AuthorizedAdmin);

            if (res.success)
            {
                _lastSavedBonusId = res.bonusEntryId;
                MessageBox.Show($"✅ {res.message}\nPresione F5 para ver la boleta.", "Éxito", MessageBoxButtons.OK, MessageBoxIcon.Information);
                ClearFormKeepReceipt();
                LoadHistory();
            }
            else
            {
                MessageBox.Show(res.message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ClearFormKeepReceipt()
        {
            _items.Clear();
            _selectedProduct = null;
            txtReference.Clear();
            txtNotes.Clear();
            txtSearchProd.Clear();
            nudQtyBonus.Value = 1;
            chkByPackage.Checked = false;
            chkByPackage.Visible = false;
            RefreshGrid();
        }

        private void ClearForm()
        {
            _lastSavedBonusId = 0;
            ClearFormKeepReceipt();
        }
    }
}
