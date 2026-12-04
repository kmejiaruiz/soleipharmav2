using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SoleipharmaWin.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Views
{
    public class BranchTransferControl : UserControl
    {
        private readonly BranchTransferService _transferService = new();
        private readonly BranchService _branchService = new();
        private readonly ProductService _productService = new();

        private ComboBox cboStatus = null!;
        private DateTimePicker dtpFrom = null!;
        private DateTimePicker dtpTo = null!;
        private Button btnNew = null!;
        private Button btnReceive = null!;
        private Button btnPrintBoleta = null!;
        private Button btnPrintShortage = null!;
        private Button btnRefresh = null!;

        private DataGridView dgvTransfers = null!;
        private DataGridView dgvDetails = null!;
        private Label lblDetailTitle = null!;

        private List<BranchTransferDto> _transfers = new();
        private BranchTransferDto? _selectedTransfer = null;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

        public BranchTransferControl()
        {
            InitializeComponent();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.F2:
                    ShowCreateTransferDialog();
                    return true;
                case Keys.F4:
                    if (btnReceive.Enabled) OpenReceiveDialog();
                    return true;
                case Keys.F5:
                    if (btnPrintBoleta.Enabled && _selectedTransfer != null)
                        ReportPrinter.PreviewBranchTransfer(_selectedTransfer);
                    return true;
                case Keys.F6:
                    if (btnPrintShortage.Enabled && _selectedTransfer != null)
                        ReportPrinter.PreviewBranchTransferShortage(_selectedTransfer);
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f);

            // 1. Barra Superior (Título + Filtros limpios)
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                BackColor = Color.White,
                Padding = new Padding(12, 10, 12, 10)
            };

            var lblTitle = new Label
            {
                Text = "Traslados entre Sucursales",
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(12, 16),
                AutoSize = true
            };

            var flpFilters = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 2, 0, 0)
            };

            flpFilters.Controls.Add(new Label { Text = "Estado:", AutoSize = true, Margin = new Padding(0, 7, 4, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            cboStatus = new ComboBox
            {
                Width = 115,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 3, 12, 0)
            };
            cboStatus.Items.AddRange(new object[] { "all", "pendiente", "recibido", "cancelado" });
            cboStatus.SelectedIndex = 0;
            cboStatus.SelectedIndexChanged += (s, e) => LoadTransfers();
            flpFilters.Controls.Add(cboStatus);

            flpFilters.Controls.Add(new Label { Text = "Desde:", AutoSize = true, Margin = new Padding(0, 7, 4, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            dtpFrom = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Width = 115,
                Value = DateTime.Today,
                Margin = new Padding(0, 3, 10, 0)
            };
            flpFilters.Controls.Add(dtpFrom);

            flpFilters.Controls.Add(new Label { Text = "Hasta:", AutoSize = true, Margin = new Padding(0, 7, 4, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            dtpTo = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Width = 115,
                Value = DateTime.Today,
                Margin = new Padding(0, 3, 10, 0)
            };
            dtpTo.ValueChanged += (s, e) =>
            {
                if (dtpTo.Value.Date < dtpFrom.Value.Date)
                    MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };
            flpFilters.Controls.Add(dtpTo);

            btnRefresh = new Button
            {
                Text = "🔄 Consultar",
                Size = new Size(110, 31),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 0, 0)
            };
            btnRefresh.FlatAppearance.BorderSize = 0;
            btnRefresh.Click += (s, e) => LoadTransfers();
            flpFilters.Controls.Add(btnRefresh);

            pnlTop.Controls.Add(lblTitle);
            pnlTop.Controls.Add(flpFilters);

            // Footer con botones de acción
            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                BackColor = Color.White,
                Padding = new Padding(12, 10, 12, 10)
            };

            var flpFooter = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            btnNew = CreateActionBtn("F2 Nuevo", Color.FromArgb(37, 99, 235), 115);
            btnNew.Click += (s, e) => ShowCreateTransferDialog();

            btnReceive = CreateActionBtn("F4 Recibir", Color.FromArgb(16, 185, 129), 120);
            btnReceive.Enabled = false;
            btnReceive.Click += (s, e) => OpenReceiveDialog();

            btnPrintBoleta = CreateActionBtn("F5 Boleta", Color.FromArgb(79, 70, 229), 115);
            btnPrintBoleta.Enabled = false;
            btnPrintBoleta.Click += (s, e) =>
            {
                if (_selectedTransfer != null)
                    ReportPrinter.PreviewBranchTransfer(_selectedTransfer);
            };

            btnPrintShortage = CreateActionBtn("F6 Faltantes", Color.FromArgb(220, 38, 38), 125);
            btnPrintShortage.Enabled = false;
            btnPrintShortage.Click += (s, e) =>
            {
                if (_selectedTransfer != null)
                    ReportPrinter.PreviewBranchTransferShortage(_selectedTransfer);
            };

            flpFooter.Controls.AddRange(new Control[] { btnPrintShortage, btnPrintBoleta, btnReceive, btnNew });
            pnlFooter.Controls.Add(flpFooter);

            // 2. Contenedor Split: Arriba Listado, Abajo Detalle
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 300,
                Padding = new Padding(10)
            };

            dgvTransfers = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 32 },
                Font = new Font("Segoe UI", 9f)
            };
            dgvTransfers.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvTransfers.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvTransfers.ColumnHeadersHeight = 32;
            dgvTransfers.EnableHeadersVisualStyles = false;

            dgvTransfers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Boleta", Name = "colId", FillWeight = 10 });
            dgvTransfers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dirección", Name = "colDir", FillWeight = 12 });
            dgvTransfers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Origen", Name = "colFrom", FillWeight = 16 });
            dgvTransfers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Destino", Name = "colTo", FillWeight = 16 });
            dgvTransfers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Estado", Name = "colStatus", FillWeight = 11 });
            dgvTransfers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Enviado Por", Name = "colCreated", FillWeight = 13 });
            dgvTransfers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Recibido Por", Name = "colReceived", FillWeight = 13 });
            dgvTransfers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha", Name = "colDate", FillWeight = 14 });

            dgvTransfers.SelectionChanged += DgvTransfers_SelectionChanged;
            dgvTransfers.DoubleClick += (s, e) =>
            {
                if (btnReceive.Enabled) OpenReceiveDialog();
                else if (btnPrintBoleta.Enabled && _selectedTransfer != null)
                    ReportPrinter.PreviewBranchTransfer(_selectedTransfer);
            };

            // Panel Detalle
            var pnlDetailHeader = new Panel { Dock = DockStyle.Top, Height = 34, BackColor = Color.FromArgb(241, 245, 249) };
            lblDetailTitle = new Label
            {
                Text = "Detalle de Productos del Traslado",
                Location = new Point(10, 7),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };
            pnlDetailHeader.Controls.Add(lblDetailTitle);

            dgvDetails = new DataGridView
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
            dgvDetails.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvDetails.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            dgvDetails.ColumnHeadersHeight = 30;
            dgvDetails.EnableHeadersVisualStyles = false;

            dgvDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 16 });
            dgvDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 36 });
            dgvDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Unit.", FillWeight = 12 });
            dgvDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Enviado", FillWeight = 11 });
            dgvDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Recibido", FillWeight = 11 });
            dgvDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Diferencia", FillWeight = 14 });

            split.Panel1.Controls.Add(dgvTransfers);
            split.Panel2.Controls.Add(dgvDetails);
            split.Panel2.Controls.Add(pnlDetailHeader);

            this.Controls.Add(split);
            this.Controls.Add(pnlFooter);
            this.Controls.Add(pnlTop);
        }

        private Button CreateActionBtn(string text, Color bg, int width)
        {
            var btn = new Button
            {
                Text = text,
                Size = new Size(width, 34),
                BackColor = bg,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(6, 1, 0, 0)
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        public void LoadTransfers()
        {
            if (dtpTo.Value.Date < dtpFrom.Value.Date)
            {
                MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                dtpTo.Focus();
                return;
            }

            try
            {
                string status = cboStatus.SelectedItem?.ToString() ?? "all";
                _transfers = _transferService.GetTransfers(CurrentBranch, status, dtpFrom.Value, dtpTo.Value);

                dgvTransfers.Rows.Clear();
                dgvDetails.Rows.Clear();
                _selectedTransfer = null;
                UpdateActionButtons();

                foreach (var t in _transfers)
                {
                    bool isOutgoing = t.FromBranch.Equals(CurrentBranch, StringComparison.OrdinalIgnoreCase);
                    string dir = isOutgoing ? "📤 Saliente" : "📥 Entrante";

                    int idx = dgvTransfers.Rows.Add(
                        $"#BT-{t.Id:D4}",
                        dir,
                        t.FromBranch,
                        t.ToBranch,
                        t.Status.ToUpper(),
                        t.CreatedByName,
                        string.IsNullOrEmpty(t.ReceivedByName) ? "—" : t.ReceivedByName,
                        t.CreatedAt.ToString("dd/MM/yyyy HH:mm")
                    );

                    var row = dgvTransfers.Rows[idx];
                    if (t.Status == "pendiente")
                    {
                        row.Cells["colStatus"].Style.ForeColor = Color.FromArgb(202, 138, 4);
                        row.Cells["colStatus"].Style.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                    }
                    else if (t.Status == "recibido")
                    {
                        row.Cells["colStatus"].Style.ForeColor = Color.FromArgb(5, 150, 105);
                        row.Cells["colStatus"].Style.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                    }
                    else
                    {
                        row.Cells["colStatus"].Style.ForeColor = Color.Gray;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(Database.DbConfig.FormatError(ex, "Error al cargar traslados"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void DgvTransfers_SelectionChanged(object? sender, EventArgs e)
        {
            if (dgvTransfers.SelectedRows.Count == 0)
            {
                _selectedTransfer = null;
                UpdateActionButtons();
                return;
            }

            int idx = dgvTransfers.SelectedRows[0].Index;
            if (idx < 0 || idx >= _transfers.Count) return;

            var summary = _transfers[idx];
            _selectedTransfer = _transferService.GetTransferWithItems(summary.Id);

            dgvDetails.Rows.Clear();
            if (_selectedTransfer != null)
            {
                lblDetailTitle.Text = $"Detalle del Traslado #BT-{_selectedTransfer.Id:D4} ({_selectedTransfer.FromBranch} ➔ {_selectedTransfer.ToBranch})";
                foreach (var it in _selectedTransfer.Items)
                {
                    string recStr = it.QuantityReceived.HasValue ? it.QuantityReceived.Value.ToString() : "Pendiente";
                    string diffStr = "—";
                    if (it.QuantityReceived.HasValue)
                    {
                        int d = it.QuantityReceived.Value - it.QuantitySent;
                        diffStr = d == 0 ? "✓ Completo" : (d < 0 ? $"{d} Faltante" : $"+{d}");
                    }

                    int rIdx = dgvDetails.Rows.Add(
                        string.IsNullOrEmpty(it.Barcode) ? "—" : it.Barcode,
                        it.ProductName,
                        $"C$ {it.UnitCost:N2}",
                        it.QuantitySent,
                        recStr,
                        diffStr
                    );

                    if (it.QuantityReceived.HasValue && it.QuantityReceived.Value < it.QuantitySent)
                    {
                        dgvDetails.Rows[rIdx].Cells[5].Style.ForeColor = Color.Red;
                        dgvDetails.Rows[rIdx].Cells[5].Style.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                    }
                }
            }

            UpdateActionButtons();
        }

        private void UpdateActionButtons()
        {
            if (_selectedTransfer == null)
            {
                btnReceive.Enabled = false;
                btnPrintBoleta.Enabled = false;
                btnPrintShortage.Enabled = false;
                return;
            }

            bool isPending = _selectedTransfer.Status == "pendiente";
            bool isDest = _selectedTransfer.ToBranch.Equals(CurrentBranch, StringComparison.OrdinalIgnoreCase);
            bool isSuperAdmin = AuthService.CurrentUser?.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;

            btnReceive.Enabled = isPending && (isDest || isSuperAdmin);
            btnPrintBoleta.Enabled = true;

            bool hasShortage = _selectedTransfer.Status == "recibido" &&
                _selectedTransfer.Items.Any(i => i.QuantityReceived.HasValue && i.QuantityReceived.Value < i.QuantitySent);
            btnPrintShortage.Enabled = hasShortage;
        }

        private void OpenReceiveDialog()
        {
            if (_selectedTransfer == null || _selectedTransfer.Status != "pendiente") return;

            using var dlg = new ReceiveTransferDialog(_selectedTransfer);
            if (dlg.ShowDialog() == DialogResult.OK && dlg.ReceivedSuccessfully)
            {
                var updated = _transferService.GetTransferWithItems(_selectedTransfer.Id);
                LoadTransfers();

                if (updated != null)
                {
                    if (dlg.HasShortage)
                    {
                        if (MessageBox.Show("El traslado se recibió con faltantes.\n¿Desea ver la vista previa del Acta de Faltantes?", "Acta de Faltantes", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                            ReportPrinter.PreviewBranchTransferShortage(updated);
                    }
                    else
                    {
                        if (MessageBox.Show("¿Desea imprimir la Boleta de Traslado recibido?", "Boleta", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                            ReportPrinter.PreviewBranchTransfer(updated);
                    }
                }
            }
        }

        private void ShowCreateTransferDialog()
        {
            using var dlg = new Form
            {
                Text = $"Nuevo Traslado desde {CurrentBranch} - Soleipharma",
                Size = new Size(820, 580),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.FromArgb(245, 247, 250),
                Font = new Font("Segoe UI", 9.5f)
            };

            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 135, BackColor = Color.White, Padding = new Padding(15) };

            var lblFrom = new Label { Text = $"Origen: {CurrentBranch}", Location = new Point(15, 14), AutoSize = true, Font = new Font("Segoe UI", 10f, FontStyle.Bold), ForeColor = Color.FromArgb(37, 99, 235) };
            var lblTo = new Label { Text = "Sucursal Destino:", Location = new Point(310, 16), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var cboTo = new ComboBox { Location = new Point(455, 12), Width = 240, DropDownStyle = ComboBoxStyle.DropDownList };
            var branches = _branchService.GetAllBranches();
            foreach (var b in branches)
            {
                if (!b.Name.Equals(CurrentBranch, StringComparison.OrdinalIgnoreCase))
                    cboTo.Items.Add(b.Name);
            }
            if (cboTo.Items.Count > 0) cboTo.SelectedIndex = 0;

            var lblNotes = new Label { Text = "Notas:", Location = new Point(15, 50), AutoSize = true, Font = new Font("Segoe UI", 8.5f) };
            var txtNotes = new TextBox { Location = new Point(75, 47), Width = 620 };

            var lblProd = new Label { Text = "Producto:", Location = new Point(15, 90), AutoSize = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold) };
            var txtProd = new TextBox { Location = new Point(95, 86), Width = 310, PlaceholderText = "Escanear código o escribir nombre..." };
            var lblQty = new Label { Text = "Cant:", Location = new Point(415, 90), AutoSize = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold) };
            var nudQty = new NumericUpDown { Location = new Point(460, 86), Width = 75, Minimum = 1, Maximum = 99999, Value = 1 };
            var btnAdd = new Button { Text = "+ Agregar", Location = new Point(550, 84), Size = new Size(145, 30), BackColor = Color.FromArgb(37, 99, 235), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Cursor = Cursors.Hand };
            btnAdd.FlatAppearance.BorderSize = 0;

            pnlTop.Controls.AddRange(new Control[] { lblFrom, lblTo, cboTo, lblNotes, txtNotes, lblProd, txtProd, lblQty, nudQty, btnAdd });

            var dgvNew = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 30 }
            };
            dgvNew.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 20, ReadOnly = true });
            dgvNew.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 45, ReadOnly = true });
            dgvNew.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Stock Disp.", FillWeight = 15, ReadOnly = true });
            dgvNew.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cant. Enviar", FillWeight = 15, ReadOnly = true });
            dgvNew.Columns.Add(new DataGridViewButtonColumn { HeaderText = "", Text = "✕", UseColumnTextForButtonValue = true, FillWeight = 8 });

            var newItems = new List<(Product prod, int qty)>();

            Action addProd = () =>
            {
                string q = txtProd.Text.Trim();
                if (string.IsNullOrEmpty(q)) return;

                var p = _productService.FindByBarcode(q, CurrentBranch);
                if (p == null)
                {
                    var found = _productService.SearchProducts(q, CurrentBranch);
                    if (found.Count == 1 && !ProductService.IsWildcardAll(q)) p = found[0];
                    else if (found.Count >= 1)
                    {
                        p = SoleipharmaWin.Forms.ProductPickerDialog.Pick(
                            found,
                            $"Catálogo de Productos — Traslado desde {CurrentBranch}",
                            q);
                    }
                }

                if (p == null)
                {
                    MessageBox.Show($"Producto '{q}' no encontrado en {CurrentBranch}.", "No encontrado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int qty = (int)nudQty.Value;
                if (p.Stock < qty)
                {
                    MessageBox.Show($"Stock insuficiente en {CurrentBranch}.\nDisponible: {p.Stock}", "Stock Insuficiente", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int existingIdx = newItems.FindIndex(x => x.prod.Id == p.Id);
                if (existingIdx >= 0)
                {
                    int tot = newItems[existingIdx].qty + qty;
                    if (tot > p.Stock)
                    {
                        MessageBox.Show($"Stock insuficiente. Disponible: {p.Stock}", "Stock Insuficiente", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    newItems[existingIdx] = (p, tot);
                }
                else
                {
                    newItems.Add((p, qty));
                }

                dgvNew.Rows.Clear();
                foreach (var it in newItems)
                    dgvNew.Rows.Add(it.prod.Barcode ?? "—", it.prod.Name, it.prod.Stock, it.qty);

                txtProd.Clear();
                nudQty.Value = 1;
                txtProd.Focus();
            };

            txtProd.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; addProd(); } };
            btnAdd.Click += (s, e) => addProd();
            dgvNew.CellContentClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == 4)
                {
                    newItems.RemoveAt(e.RowIndex);
                    dgvNew.Rows.Clear();
                    foreach (var it in newItems)
                        dgvNew.Rows.Add(it.prod.Barcode ?? "—", it.prod.Name, it.prod.Stock, it.qty);
                }
            };

            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = Color.White, Padding = new Padding(15, 10, 15, 10) };
            var btnSave = new Button
            {
                Text = "✅ Enviar Traslado",
                Dock = DockStyle.Right,
                Width = 200,
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += (s, e) =>
            {
                if (cboTo.SelectedItem == null)
                {
                    MessageBox.Show("Seleccione la sucursal destino.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (newItems.Count == 0)
                {
                    MessageBox.Show("Agregue al menos un producto.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                using var auth = new AdminAuthorizationDialog();
                if (auth.ShowDialog() != DialogResult.OK || auth.AuthorizedAdmin == null) return;

                var payload = newItems.Select(x => (x.prod.Id, x.qty)).ToList();
                var res = _transferService.CreateTransfer(CurrentBranch, cboTo.SelectedItem.ToString()!, txtNotes.Text, payload, auth.AuthorizedAdmin);
                if (res.success)
                {
                    MessageBox.Show(res.message, "Traslado Enviado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(res.message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            pnlBottom.Controls.Add(btnSave);

            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };
            pnlCenter.Controls.Add(dgvNew);

            dlg.Controls.Add(pnlCenter);
            dlg.Controls.Add(pnlBottom);
            dlg.Controls.Add(pnlTop);

            if (dlg.ShowDialog() == DialogResult.OK)
            {
                LoadTransfers();
            }
        }
    }
}
