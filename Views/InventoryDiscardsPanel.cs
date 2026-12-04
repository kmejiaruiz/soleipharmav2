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
    public class InventoryDiscardsPanel : UserControl
    {
        private readonly ProductService _productService = new();
        private readonly InventoryDiscardService _discardService = new();

        private TabControl tabSub = null!;
        private TabPage tabNew = null!;
        private TabPage tabHist = null!;

        // --- Tab 1: Nuevo Descarte ---
        private TextBox txtNotes = null!;
        private TextBox txtSearchProd = null!;
        private Button btnFind = null!;
        private TextBox txtStock = null!;
        private TextBox txtCost = null!;
        private TextBox txtQty = null!;
        private ComboBox cboItemReason = null!;
        private Button btnAddItem = null!;
        private DataGridView dgvItems = null!;
        private Label lblTotalCost = null!;
        private Label lblDocStatus = null!;
        private Button btnNew = null!;
        private Button btnRecover = null!;
        private Button btnSave = null!;
        private Button btnApply = null!;
        private Button btnClear = null!;

        private Product? _selectedProduct = null;
        private readonly List<InventoryDiscardItemDto> _items = new();
        private long _currentDiscardId = 0;
        private string _currentDiscardNumber = string.Empty;

        // --- Tab 2: Historial ---
        private DateTimePicker dtpFrom = null!;
        private DateTimePicker dtpTo = null!;
        private DataGridView dgvHistory = null!;
        private Button btnPrint = null!;
        private List<InventoryDiscardDto> _history = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

        public event Action? InventoryChanged;

        public InventoryDiscardsPanel()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f);

            tabSub = new TabControl { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
            UiHelper.ApplyTabHighlighting(tabSub);
            tabNew = new TabPage("Nuevo Descarte (Superadmin)") { BackColor = Color.FromArgb(245, 247, 250) };
            tabHist = new TabPage("Historial de Descartes") { BackColor = Color.FromArgb(245, 247, 250), Padding = new Padding(8) };

            BuildNewTab();
            BuildHistoryTab();

            tabSub.TabPages.AddRange(new[] { tabNew, tabHist });
            tabSub.SelectedIndexChanged += (s, e) =>
            {
                if (tabSub.SelectedTab == tabHist) LoadHistory();
            };

            this.Controls.Add(tabSub);
        }

        private void BuildNewTab()
        {
            var pnlHeader = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = Color.White,
                Padding = new Padding(10, 8, 10, 6),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };

            pnlHeader.Controls.Add(new Label { Text = "Notas Generales:", AutoSize = true, Margin = new Padding(0, 6, 6, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            txtNotes = new TextBox { Width = 380, Margin = new Padding(0, 2, 14, 0), PlaceholderText = "Observaciones del descarte..." };
            pnlHeader.Controls.Add(txtNotes);

            lblDocStatus = new Label
            {
                Text = "Presione 'Nuevo' (credenciales Superadmin) para iniciar.",
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139),
                Margin = new Padding(0, 6, 0, 0)
            };
            pnlHeader.Controls.Add(lblDocStatus);

            var pnlAdd = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 48,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(10, 8, 10, 6),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };

            pnlAdd.Controls.Add(new Label { Text = "Producto:", AutoSize = true, Margin = new Padding(0, 6, 4, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            txtSearchProd = new TextBox { Width = 195, PlaceholderText = "Código o nombre + Enter...", Margin = new Padding(0, 3, 4, 0) };
            txtSearchProd.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SearchProduct(); } };
            pnlAdd.Controls.Add(txtSearchProd);

            btnFind = new Button { Text = "🔍", Size = new Size(30, 26), FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 2, 8, 0) };
            btnFind.Click += (s, e) => SearchProduct();
            pnlAdd.Controls.Add(btnFind);

            pnlAdd.Controls.Add(new Label { Text = "Stock:", AutoSize = true, Margin = new Padding(0, 6, 3, 0) });
            txtStock = new TextBox { Width = 50, ReadOnly = true, BackColor = Color.FromArgb(241, 245, 249), Margin = new Padding(0, 3, 8, 0), TextAlign = HorizontalAlignment.Center };
            pnlAdd.Controls.Add(txtStock);

            pnlAdd.Controls.Add(new Label { Text = $"Costo {DbConfig.CurrencySymbol}:", AutoSize = true, Margin = new Padding(0, 6, 3, 0) });
            txtCost = new TextBox { Width = 70, ReadOnly = true, BackColor = Color.FromArgb(241, 245, 249), Margin = new Padding(0, 3, 8, 0), TextAlign = HorizontalAlignment.Right };
            pnlAdd.Controls.Add(txtCost);

            pnlAdd.Controls.Add(new Label { Text = "Cant.:", AutoSize = true, Margin = new Padding(0, 6, 3, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            txtQty = new TextBox { Width = 55, Text = "1", TextAlign = HorizontalAlignment.Center, Margin = new Padding(0, 3, 8, 0) };
            txtQty.KeyPress += (s, e) =>
            {
                if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
                    e.Handled = true;
            };
            pnlAdd.Controls.Add(txtQty);

            pnlAdd.Controls.Add(new Label { Text = "Motivo Ítem:", AutoSize = true, Margin = new Padding(0, 6, 4, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            cboItemReason = new ComboBox { Width = 175, DropDownStyle = ComboBoxStyle.DropDown, Margin = new Padding(0, 2, 8, 0) };
            cboItemReason.Items.AddRange(new object[] {
                "Producto vencido",
                "Dañado / Roto",
                "Deterioro de empaque",
                "Merma / Pérdida",
                "Retiro sanitario",
                "Otro"
            });
            cboItemReason.SelectedIndex = 0;
            pnlAdd.Controls.Add(cboItemReason);

            btnAddItem = new Button
            {
                Text = "+ Agregar",
                Size = new Size(92, 28),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 0, 0)
            };
            btnAddItem.FlatAppearance.BorderSize = 0;
            btnAddItem.Click += (s, e) => AddItem();
            pnlAdd.Controls.Add(btnAddItem);

            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = Color.FromArgb(15, 23, 42), Padding = new Padding(14, 10, 14, 10) };
            lblTotalCost = new Label
            {
                Text = $"COSTO TOTAL A DESCARTAR: {DbConfig.CurrencySymbol} 0.00",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(14, 16)
            };

            var flpBtns = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            btnApply = CreateActionBtn("✔ Aplicar Descarte", Color.FromArgb(220, 38, 38), 155);
            btnApply.Click += (s, e) => ApplyDiscardFlow();

            btnSave = CreateActionBtn("💾 Guardar", Color.FromArgb(16, 185, 129), 115);
            btnSave.Click += (s, e) => SaveDiscardFlow();

            btnRecover = CreateActionBtn("📂 Recuperar", Color.FromArgb(14, 165, 233), 120);
            btnRecover.Click += (s, e) => RecoverPendingDiscardFlow();

            btnNew = CreateActionBtn("✚ Nuevo", Color.FromArgb(37, 99, 235), 105);
            btnNew.Click += (s, e) => StartNewDiscardFlow();

            btnClear = CreateActionBtn("Limpiar", Color.FromArgb(71, 85, 105), 90);
            btnClear.Click += (s, e) => ClearEditor();

            flpBtns.Controls.AddRange(new Control[] { btnApply, btnSave, btnRecover, btnNew, btnClear });
            pnlBottom.Controls.Add(lblTotalCost);
            pnlBottom.Controls.Add(flpBtns);

            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
            dgvItems = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 29 },
                Font = new Font("Segoe UI", 9f)
            };
            dgvItems.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvItems.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvItems.ColumnHeadersHeight = 30;
            dgvItems.EnableHeadersVisualStyles = false;

            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 12 });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 26 });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Stock Disp.", FillWeight = 9, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cant.", FillWeight = 8, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Motivo del Ítem", FillWeight = 20 });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Unit.", FillWeight = 10, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Subtotal Descarte", FillWeight = 12, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvItems.Columns.Add(new DataGridViewButtonColumn { HeaderText = "", Name = "colDel", Text = "✕", UseColumnTextForButtonValue = true, FillWeight = 5 });

            dgvItems.CellContentClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == dgvItems.Columns["colDel"]!.Index)
                {
                    _items.RemoveAt(e.RowIndex);
                    RefreshGrid();
                }
            };

            pnlCenter.Controls.Add(dgvItems);
            tabNew.Controls.Add(pnlCenter);
            tabNew.Controls.Add(pnlBottom);
            tabNew.Controls.Add(pnlAdd);
            tabNew.Controls.Add(pnlHeader);

            SetEditorState("idle");
        }

        private void BuildHistoryTab()
        {
            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Color.White, Padding = new Padding(10, 8, 10, 8) };
            var lblTitle = new Label
            {
                Text = "Historial de Descartes de Inventario",
                Location = new Point(10, 15),
                AutoSize = true,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42)
            };
            pnlTop.Controls.Add(lblTitle);

            var flp = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            flp.Controls.Add(new Label { Text = "Desde:", AutoSize = true, Margin = new Padding(0, 6, 4, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            dtpFrom = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110, Value = DateTime.Today.AddDays(-7), Margin = new Padding(0, 2, 10, 0) };
            flp.Controls.Add(dtpFrom);

            flp.Controls.Add(new Label { Text = "Hasta:", AutoSize = true, Margin = new Padding(0, 6, 4, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            dtpTo = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110, Value = DateTime.Today, Margin = new Padding(0, 2, 10, 0) };
            dtpTo.ValueChanged += (s, e) =>
            {
                if (dtpTo.Value.Date < dtpFrom.Value.Date)
                    MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };
            flp.Controls.Add(dtpTo);

            var btnRef = CreateActionBtn("Consultar", Color.FromArgb(37, 99, 235), 95);
            btnRef.Height = 30;
            btnRef.Click += (s, e) => LoadHistory();
            flp.Controls.Add(btnRef);

            btnPrint = CreateActionBtn("🖨️ Ver Comprobante", Color.FromArgb(15, 23, 42), 150);
            btnPrint.Height = 30;
            btnPrint.Enabled = false;
            btnPrint.Click += (s, e) => PrintSelected();
            flp.Controls.Add(btnPrint);

            var btnExp = CreateActionBtn("📊 Excel (CSV)", Color.FromArgb(16, 185, 129), 115);
            btnExp.Height = 30;
            btnExp.Click += (s, e) => CsvExporter.ExportDataGridView(dgvHistory, $"Descartes_{CurrentBranch}");
            flp.Controls.Add(btnExp);

            pnlTop.Controls.Add(flp);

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
                RowTemplate = { Height = 29 },
                Font = new Font("Segoe UI", 9f)
            };
            dgvHistory.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvHistory.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvHistory.ColumnHeadersHeight = 30;
            dgvHistory.EnableHeadersVisualStyles = false;

            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nº Descarte", FillWeight = 15 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha", FillWeight = 14 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Notas", FillWeight = 26 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Descartado", FillWeight = 13, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Estado", Name = "colSt", FillWeight = 10, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Realizado Por", FillWeight = 11 });
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Autorizado (Superadmin)", FillWeight = 14 });

            dgvHistory.SelectionChanged += (s, e) => btnPrint.Enabled = dgvHistory.SelectedRows.Count > 0;
            dgvHistory.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= _history.Count) return;
                var sel = _history[e.RowIndex];
                if (sel.Status.Equals("pendiente", StringComparison.OrdinalIgnoreCase))
                    LoadDiscardIntoEditor(sel.Id);
                else
                    PrintSelected();
            };

            tabHist.Controls.Add(dgvHistory);
            tabHist.Controls.Add(pnlTop);
        }

        private static Button CreateActionBtn(string text, Color bg, int w)
        {
            var b = new Button
            {
                Text = text,
                Size = new Size(w, 34),
                BackColor = bg,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(6, 0, 0, 0)
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        private void SetEditorState(string state)
        {
            bool editing = state == "new" || state == "saved";
            txtNotes.Enabled = editing;
            txtSearchProd.Enabled = editing;
            btnFind.Enabled = editing;
            txtQty.Enabled = editing;
            cboItemReason.Enabled = editing;
            btnAddItem.Enabled = editing;
            dgvItems.Enabled = editing;

            btnNew.Enabled = state == "idle";
            btnRecover.Enabled = state == "idle" || state == "saved";
            btnSave.Enabled = editing;
            btnApply.Enabled = state == "saved" && _currentDiscardId > 0;
            btnClear.Enabled = editing;

            if (state == "idle")
            {
                lblDocStatus.Text = "Presione 'Nuevo' (credenciales Superadmin) para iniciar.";
                lblDocStatus.ForeColor = Color.FromArgb(100, 116, 139);
            }
            else if (state == "new")
            {
                lblDocStatus.Text = "Modo captura (Borrador sin guardar).";
                lblDocStatus.ForeColor = Color.FromArgb(37, 99, 235);
            }
            else if (state == "saved")
            {
                lblDocStatus.Text = $"Descarte {_currentDiscardNumber} GUARDADO (Pendiente de aplicar).";
                lblDocStatus.ForeColor = Color.FromArgb(217, 119, 6);
            }
        }

        private void StartNewDiscardFlow()
        {
            using var auth = new AdminAuthorizationDialog(requireSuperAdmin: true);
            if (auth.ShowDialog() != DialogResult.OK || auth.AuthorizedAdmin == null)
                return;

            _currentDiscardId = 0;
            _currentDiscardNumber = string.Empty;
            _items.Clear();
            _selectedProduct = null;
            txtNotes.Clear();
            txtSearchProd.Clear();
            txtStock.Clear();
            txtCost.Clear();
            txtQty.Text = "1";
            RefreshGrid();
            SetEditorState("new");
            txtSearchProd.Focus();
        }

        private void SearchProduct()
        {
            string q = txtSearchProd.Text.Trim();
            if (string.IsNullOrEmpty(q)) return;

            var prod = _productService.FindByBarcode(q, CurrentBranch);
            if (prod == null)
            {
                var list = _productService.SearchProducts(q, CurrentBranch);
                if (list.Count == 1 && !ProductService.IsWildcardAll(q)) prod = list[0];
                else if (list.Count >= 1)
                {
                    prod = ProductPickerDialog.Pick(
                        list,
                        $"Catálogo de Productos — Descartes ({CurrentBranch})",
                        q);
                }
            }

            if (prod != null)
            {
                _selectedProduct = prod;
                txtSearchProd.Text = $"{prod.Barcode} - {prod.Name}";
                txtStock.Text = prod.Stock.ToString();
                txtCost.Text = prod.Cost.ToString("N2");
                txtQty.Text = "1";
                txtQty.Focus();
                txtQty.SelectAll();
            }
            else
            {
                MessageBox.Show($"Producto '{q}' no encontrado en {CurrentBranch}.", "No encontrado", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void AddItem()
        {
            if (_selectedProduct == null)
            {
                MessageBox.Show("Busque y seleccione un producto primero.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtSearchProd.Focus();
                return;
            }

            if (!int.TryParse(txtQty.Text.Trim(), out int qty) || qty <= 0)
            {
                MessageBox.Show("Ingrese una cantidad válida mayor a 0.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtQty.Focus();
                return;
            }

            string reason = cboItemReason.Text.Trim();
            if (string.IsNullOrWhiteSpace(reason))
            {
                MessageBox.Show("Indique el motivo del descarte para este producto.", "Motivo Requerido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                cboItemReason.Focus();
                return;
            }

            if (qty > _selectedProduct.Stock)
            {
                MessageBox.Show($"No puede descartar más del stock disponible ({_selectedProduct.Stock}).", "Stock Insuficiente", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var existing = _items.FirstOrDefault(x => x.ProductId == _selectedProduct.Id && x.ItemReason.Equals(reason, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                if (existing.Quantity + qty > _selectedProduct.Stock)
                {
                    MessageBox.Show($"La cantidad total excede el stock disponible ({_selectedProduct.Stock}).", "Stock Insuficiente", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                existing.Quantity += qty;
            }
            else
            {
                _items.Add(new InventoryDiscardItemDto
                {
                    ProductId = _selectedProduct.Id,
                    Barcode = _selectedProduct.Barcode ?? "—",
                    ProductName = _selectedProduct.Name,
                    AvailableStock = _selectedProduct.Stock,
                    Quantity = qty,
                    UnitCost = _selectedProduct.Cost,
                    ItemReason = reason
                });
            }

            _selectedProduct = null;
            txtSearchProd.Clear();
            txtStock.Clear();
            txtCost.Clear();
            txtQty.Text = "1";
            txtSearchProd.Focus();
            RefreshGrid();
        }

        private void RefreshGrid()
        {
            dgvItems.Rows.Clear();
            string cur = DbConfig.CurrencySymbol;
            decimal total = 0m;

            foreach (var it in _items)
            {
                dgvItems.Rows.Add(
                    it.Barcode,
                    it.ProductName,
                    it.AvailableStock,
                    it.Quantity,
                    it.ItemReason,
                    $"{cur} {it.UnitCost:N2}",
                    $"{cur} {it.Subtotal:N2}"
                );
                total += it.Subtotal;
            }

            lblTotalCost.Text = $"COSTO TOTAL A DESCARTAR: {cur} {total:N2}";
        }

        private void ClearEditor()
        {
            _currentDiscardId = 0;
            _currentDiscardNumber = string.Empty;
            _items.Clear();
            _selectedProduct = null;
            txtNotes.Clear();
            txtSearchProd.Clear();
            txtStock.Clear();
            txtCost.Clear();
            txtQty.Text = "1";
            RefreshGrid();
            SetEditorState("idle");
        }

        private void SaveDiscardFlow()
        {
            if (_items.Count == 0)
            {
                MessageBox.Show("Agregue al menos un producto para guardar el descarte.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using var auth = new AdminAuthorizationDialog(requireSuperAdmin: true);
            if (auth.ShowDialog() != DialogResult.OK || auth.AuthorizedAdmin == null)
                return;

            var dto = new InventoryDiscardDto
            {
                Id = _currentDiscardId,
                DiscardNumber = _currentDiscardNumber,
                Branch = CurrentBranch,
                Notes = txtNotes.Text.Trim(),
                Items = new List<InventoryDiscardItemDto>(_items)
            };

            var res = _discardService.SaveDraftDiscard(dto, AuthService.CurrentUser ?? auth.AuthorizedAdmin, auth.AuthorizedAdmin);
            if (res.success)
            {
                _currentDiscardId = res.discardId;
                _currentDiscardNumber = res.discardNumber;
                SetEditorState("saved");
                MessageBox.Show(res.message, "Descarte Guardado", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(res.message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void RecoverPendingDiscardFlow()
        {
            using var auth = new AdminAuthorizationDialog(requireSuperAdmin: true);
            if (auth.ShowDialog() != DialogResult.OK || auth.AuthorizedAdmin == null)
                return;

            try
            {
                var pending = _discardService.GetPendingDiscards(CurrentBranch);
                if (pending.Count == 0)
                {
                    MessageBox.Show($"No hay descartes guardados pendientes en {CurrentBranch}.", "Sin Pendientes", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                using var dlg = new Form
                {
                    Text = "Recuperar Descarte Guardado (Pendiente)",
                    Size = new Size(720, 380),
                    StartPosition = FormStartPosition.CenterParent,
                    FormBorderStyle = FormBorderStyle.FixedDialog,
                    MaximizeBox = false,
                    MinimizeBox = false,
                    BackColor = Color.White
                };

                var dgvPend = new DataGridView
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
                dgvPend.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nº Descarte", FillWeight = 18 });
                dgvPend.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha", FillWeight = 18 });
                dgvPend.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Notas", FillWeight = 36 });
                dgvPend.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Total", FillWeight = 14 });
                dgvPend.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Creado Por", FillWeight = 14 });

                string cur = DbConfig.CurrencySymbol;
                foreach (var p in pending)
                {
                    dgvPend.Rows.Add(p.DiscardNumber, p.CreatedAt.ToString("dd/MM/yyyy HH:mm"), p.Notes, $"{cur} {p.TotalCost:N2}", p.CreatedByName);
                }

                long? chosenId = null;
                var btnChoose = CreateActionBtn("✔ Recuperar Seleccionado", Color.FromArgb(37, 99, 235), 210);
                btnChoose.Dock = DockStyle.Bottom;
                btnChoose.Height = 40;
                btnChoose.Click += (s, e) =>
                {
                    if (dgvPend.SelectedRows.Count == 0) return;
                    chosenId = pending[dgvPend.SelectedRows[0].Index].Id;
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                };
                dgvPend.CellDoubleClick += (s, e) =>
                {
                    if (e.RowIndex < 0) return;
                    chosenId = pending[e.RowIndex].Id;
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                };

                dlg.Controls.Add(dgvPend);
                dlg.Controls.Add(btnChoose);

                if (dlg.ShowDialog() == DialogResult.OK && chosenId.HasValue)
                    LoadDiscardIntoEditor(chosenId.Value);
            }
            catch (Exception ex)
            {
                MessageBox.Show(DbConfig.FormatError(ex, "Error al recuperar descartes"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadDiscardIntoEditor(long discardId)
        {
            var full = _discardService.GetDiscardWithItems(discardId);
            if (full == null)
            {
                MessageBox.Show("No se pudo cargar el descarte seleccionado.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _currentDiscardId = full.Id;
            _currentDiscardNumber = full.DiscardNumber;
            txtNotes.Text = full.Notes;
            _items.Clear();
            _items.AddRange(full.Items);
            RefreshGrid();
            SetEditorState("saved");
            tabSub.SelectedTab = tabNew;
        }

        private void ApplyDiscardFlow()
        {
            if (_currentDiscardId <= 0)
            {
                MessageBox.Show("Primero debe presionar 'Guardar' antes de aplicar el descarte.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (MessageBox.Show(
                $"¿Confirma aplicar el descarte {_currentDiscardNumber}?\nSe descontará el stock permanentemente del inventario de {CurrentBranch}.",
                "Confirmar Descarte", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            using var auth = new AdminAuthorizationDialog(requireSuperAdmin: true);
            if (auth.ShowDialog() != DialogResult.OK || auth.AuthorizedAdmin == null)
                return;

            var res = _discardService.ApplyDiscard(_currentDiscardId, AuthService.CurrentUser ?? auth.AuthorizedAdmin, auth.AuthorizedAdmin);
            if (res.success)
            {
                long appliedId = _currentDiscardId;
                MessageBox.Show(res.message, "Descarte Aplicado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                var full = _discardService.GetDiscardWithItems(appliedId);
                ClearEditor();
                InventoryChanged?.Invoke();
                if (full != null)
                    ReportPrinter.PreviewInventoryDiscard(full);
            }
            else
            {
                MessageBox.Show(res.message, "Error al Aplicar", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void LoadHistory()
        {
            if (dtpTo.Value.Date < dtpFrom.Value.Date)
            {
                MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                dtpTo.Focus();
                return;
            }

            try
            {
                _history = _discardService.GetDiscards(CurrentBranch, dtpFrom.Value, dtpTo.Value);
                dgvHistory.Rows.Clear();
                string cur = DbConfig.CurrencySymbol;
                foreach (var d in _history)
                {
                    bool isPending = d.Status.Equals("pendiente", StringComparison.OrdinalIgnoreCase);
                    int idx = dgvHistory.Rows.Add(
                        d.DiscardNumber,
                        d.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                        string.IsNullOrWhiteSpace(d.Notes) ? "—" : d.Notes,
                        $"{cur} {d.TotalCost:N2}",
                        isPending ? "PENDIENTE" : "APLICADO",
                        d.CreatedByName,
                        d.AuthorizedByName ?? "—"
                    );
                    var st = dgvHistory.Rows[idx].Cells["colSt"];
                    st.Style.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
                    st.Style.ForeColor = isPending ? Color.FromArgb(217, 119, 6) : Color.FromArgb(5, 150, 105);
                }
                btnPrint.Enabled = dgvHistory.SelectedRows.Count > 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show(DbConfig.FormatError(ex, "Error al cargar historial de descartes"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void PrintSelected()
        {
            if (dgvHistory.SelectedRows.Count == 0) return;
            int idx = dgvHistory.SelectedRows[0].Index;
            if (idx < 0 || idx >= _history.Count) return;

            var full = _discardService.GetDiscardWithItems(_history[idx].Id);
            if (full != null)
                ReportPrinter.PreviewInventoryDiscard(full);
        }
    }
}
