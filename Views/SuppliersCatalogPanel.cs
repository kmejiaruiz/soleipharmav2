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
    public class SuppliersCatalogPanel : UserControl
    {
        private readonly BranchService _branchService = new();
        private readonly CatalogService _catalogService = new();
        private readonly ProductService _productService = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

        private TextBox txtSearch = null!;
        private DataGridView dgv = null!;
        private Button btnEdit = null!;
        private Button btnLinkProducts = null!;
        private List<Supplier> _all = new();
        private List<Supplier> _filtered = new();

        public event Action? SuppliersChanged;

        public SuppliersCatalogPanel()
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
                Height = 48,
                BackColor = Color.White,
                Padding = new Padding(10, 8, 10, 6),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };

            txtSearch = new TextBox { Width = 240, PlaceholderText = "Buscar proveedor, contacto o teléfono...", Margin = new Padding(0, 3, 8, 0) };
            txtSearch.TextChanged += (s, e) => ApplyFilter();
            pnlTop.Controls.Add(txtSearch);

            var btnNew = CreateBtn("+ Nuevo Proveedor", Color.FromArgb(37, 99, 235), 140);
            btnNew.Click += (s, e) => OpenSupplierDialog(null);
            pnlTop.Controls.Add(btnNew);

            btnEdit = CreateBtn("Editar Proveedor", Color.FromArgb(14, 165, 233), 135);
            btnEdit.Enabled = false;
            btnEdit.Click += (s, e) =>
            {
                if (dgv.SelectedRows.Count == 0) return;
                int idx = dgv.SelectedRows[0].Index;
                if (idx >= 0 && idx < _filtered.Count)
                    OpenSupplierDialog(_filtered[idx]);
            };
            pnlTop.Controls.Add(btnEdit);

            btnLinkProducts = CreateBtn("Enlazar Productos", Color.FromArgb(124, 58, 237), 145);
            btnLinkProducts.Enabled = false;
            btnLinkProducts.Click += (s, e) =>
            {
                if (dgv.SelectedRows.Count == 0) return;
                int idx = dgv.SelectedRows[0].Index;
                if (idx >= 0 && idx < _filtered.Count)
                    OpenLinkProductsDialog(_filtered[idx]);
            };
            pnlTop.Controls.Add(btnLinkProducts);

            var btnExport = CreateBtn("Excel (CSV)", Color.FromArgb(16, 185, 129), 115);
            btnExport.Click += (s, e) => CsvExporter.ExportDataGridView(dgv, "Proveedores");
            pnlTop.Controls.Add(btnExport);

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
            dgv.ColumnHeadersHeight = 30;
            dgv.EnableHeadersVisualStyles = false;

            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ID", FillWeight = 6 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nombre", FillWeight = 22 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Contacto", FillWeight = 18 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Teléfono", FillWeight = 13 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Correo", FillWeight = 17 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dirección", FillWeight = 24 });

            dgv.SelectionChanged += (s, e) =>
            {
                bool hasSel = dgv.SelectedRows.Count > 0;
                btnEdit.Enabled = hasSel;
                btnLinkProducts.Enabled = hasSel;
            };
            dgv.DoubleClick += (s, e) => { if (btnEdit.Enabled) btnEdit.PerformClick(); };

            this.Controls.Add(dgv);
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
                Margin = new Padding(4, 1, 4, 0)
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        public void LoadSuppliers()
        {
            try
            {
                _all = _branchService.GetAllSuppliers();
                ApplyFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show(DbConfig.FormatError(ex, "Error al cargar proveedores"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ApplyFilter()
        {
            string q = txtSearch.Text.Trim().ToLowerInvariant();
            _filtered = string.IsNullOrEmpty(q)
                ? _all.ToList()
                : _all.Where(s =>
                    s.Name.ToLowerInvariant().Contains(q) ||
                    (s.ContactName ?? "").ToLowerInvariant().Contains(q) ||
                    (s.Phone ?? "").ToLowerInvariant().Contains(q)).ToList();

            dgv.Rows.Clear();
            foreach (var s in _filtered)
            {
                dgv.Rows.Add(s.Id, s.Name, s.ContactName ?? "—", s.Phone ?? "—", s.Email ?? "—", s.Address ?? "—");
            }
            btnEdit.Enabled = dgv.SelectedRows.Count > 0;
        }

        private void OpenSupplierDialog(Supplier? existing)
        {
            using var auth = new AdminAuthorizationDialog(requireSuperAdmin: false);
            if (auth.ShowDialog() != DialogResult.OK || auth.AuthorizedAdmin == null)
                return;

            using var dlg = new Form
            {
                Text = existing == null ? "Nuevo Proveedor" : $"Editar Proveedor: {existing.Name}",
                Size = new Size(460, 410),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };

            var lblName = new Label { Text = "Nombre (*):", Location = new Point(20, 16), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var txtName = new TextBox { Location = new Point(20, 38), Width = 400, Text = existing?.Name ?? "" };

            var lblContact = new Label { Text = "Persona de Contacto:", Location = new Point(20, 72), AutoSize = true };
            var txtContact = new TextBox { Location = new Point(20, 94), Width = 400, Text = existing?.ContactName ?? "" };

            var lblPhone = new Label { Text = "Teléfono:", Location = new Point(20, 128), AutoSize = true };
            var txtPhone = new TextBox { Location = new Point(20, 150), Width = 190, Text = existing?.Phone ?? "" };

            var lblEmail = new Label { Text = "Correo:", Location = new Point(225, 128), AutoSize = true };
            var txtEmail = new TextBox { Location = new Point(225, 150), Width = 195, Text = existing?.Email ?? "" };

            var lblAddr = new Label { Text = "Dirección:", Location = new Point(20, 184), AutoSize = true };
            var txtAddr = new TextBox { Location = new Point(20, 206), Width = 400, Text = existing?.Address ?? "" };

            var lblNotes = new Label { Text = "Notas:", Location = new Point(20, 240), AutoSize = true };
            var txtNotes = new TextBox { Location = new Point(20, 262), Width = 400, Height = 50, Multiline = true, Text = existing?.Notes ?? "" };

            var btnSave = CreateBtn("💾 Guardar Proveedor", Color.FromArgb(16, 185, 129), 400);
            btnSave.Location = new Point(20, 326);
            btnSave.Height = 36;
            btnSave.Click += (s, e) =>
            {
                var dto = new Supplier
                {
                    Id = existing?.Id ?? 0,
                    Name = txtName.Text.Trim(),
                    ContactName = txtContact.Text.Trim(),
                    Phone = txtPhone.Text.Trim(),
                    Email = txtEmail.Text.Trim(),
                    Address = txtAddr.Text.Trim(),
                    Notes = txtNotes.Text.Trim()
                };

                var res = _catalogService.SaveSupplier(dto);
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

            dlg.Controls.AddRange(new Control[] {
                lblName, txtName, lblContact, txtContact,
                lblPhone, txtPhone, lblEmail, txtEmail,
                lblAddr, txtAddr, lblNotes, txtNotes, btnSave
            });

            if (dlg.ShowDialog() == DialogResult.OK)
            {
                LoadSuppliers();
                SuppliersChanged?.Invoke();
            }
        }

        private void OpenLinkProductsDialog(Supplier sup)
        {
            List<Product> allProducts;
            HashSet<long> selectedIds;
            Dictionary<long, decimal> supplierCosts;
            try
            {
                allProducts = _productService.GetProductsForBranch(CurrentBranch);
                selectedIds = _catalogService.GetLinkedProductIdsForSupplier(sup.Id);
                supplierCosts = _catalogService.GetSupplierCatalogCosts(sup.Id);
            }
            catch (Exception ex)
            {
                MessageBox.Show(DbConfig.FormatError(ex, "Error al cargar productos del proveedor"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            using var dlg = new Form
            {
                Text = $"Enlazar Productos — {sup.Name}",
                Size = new Size(700, 560),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };

            var lblInfo = new Label
            {
                Text = $"Seleccione los productos que distribuye \"{sup.Name}\" (Sucursal: {CurrentBranch}).\n" +
                       $"Enlazados actualmente: {selectedIds.Count} de {allProducts.Count} productos.",
                Location = new Point(16, 12),
                Size = new Size(650, 38),
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(51, 65, 85)
            };

            var txtFilter = new TextBox
            {
                Location = new Point(16, 56),
                Width = 340,
                PlaceholderText = "Filtrar por nombre o código de barras..."
            };

            var btnSelectVisible = new Button
            {
                Text = "Marcar visibles",
                Location = new Point(366, 55),
                Size = new Size(140, 28),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSelectVisible.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

            var btnClearVisible = new Button
            {
                Text = "Desmarcar visibles",
                Location = new Point(514, 55),
                Size = new Size(152, 28),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnClearVisible.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

            var grid = new DataGridView
            {
                Location = new Point(16, 92),
                Size = new Size(650, 370),
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 28 },
                Font = new Font("Segoe UI", 9f)
            };
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            grid.EnableHeadersVisualStyles = false;

            var colChk = new DataGridViewCheckBoxColumn { HeaderText = "Enlazar", FillWeight = 10, ReadOnly = false };
            var colCode = new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 18, ReadOnly = true };
            var colName = new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 36, ReadOnly = true };
            var colProv = new DataGridViewTextBoxColumn { HeaderText = "Proveedor Principal", FillWeight = 22, ReadOnly = true };
            var colCost = new DataGridViewTextBoxColumn
            {
                HeaderText = "Costo Prov.",
                FillWeight = 14,
                ReadOnly = true,
                DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight }
            };
            grid.Columns.AddRange(colChk, colCode, colName, colProv, colCost);

            var visibleProducts = new List<Product>();
            bool populating = false;

            void UpdateSummary()
            {
                lblInfo.Text = $"Seleccione los productos que distribuye \"{sup.Name}\" (Sucursal: {CurrentBranch}).\n" +
                               $"Enlazados actualmente: {selectedIds.Count} de {allProducts.Count} productos.";
            }

            void RefreshGrid()
            {
                populating = true;
                grid.Rows.Clear();
                visibleProducts.Clear();
                string q = txtFilter.Text.Trim().ToLowerInvariant();
                bool showAll = string.IsNullOrEmpty(q) || ProductService.IsWildcardAll(q);
                var filtered = showAll
                    ? allProducts
                    : allProducts.Where(p =>
                        p.Name.ToLowerInvariant().Contains(q) ||
                        (p.Barcode ?? "").ToLowerInvariant().Contains(q) ||
                        (p.SupplierName ?? "").ToLowerInvariant().Contains(q) ||
                        (p.Category ?? "").ToLowerInvariant().Contains(q) ||
                        (p.Brand ?? "").ToLowerInvariant().Contains(q)).ToList();

                // Mostrar primero los ya enlazados para facilitar la revisión
                foreach (var p in filtered.OrderByDescending(x => selectedIds.Contains(x.Id)).ThenBy(x => x.Name))
                {
                    visibleProducts.Add(p);
                    decimal refCost = supplierCosts.TryGetValue(p.Id, out decimal scCost) && scCost > 0 ? scCost : p.Cost;
                    grid.Rows.Add(
                        selectedIds.Contains(p.Id),
                        p.Barcode ?? "",
                        p.Name,
                        string.IsNullOrWhiteSpace(p.SupplierName) ? "Sin asignar" : p.SupplierName,
                        $"{DbConfig.CurrencySymbol} {refCost:N2}"
                    );
                }
                populating = false;
                UpdateSummary();
            }

            grid.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (grid.IsCurrentCellDirty)
                    grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            grid.CellValueChanged += (s, e) =>
            {
                if (populating || e.RowIndex < 0 || e.ColumnIndex != 0 || e.RowIndex >= visibleProducts.Count) return;
                bool checkedVal = Convert.ToBoolean(grid.Rows[e.RowIndex].Cells[0].Value ?? false);
                long pid = visibleProducts[e.RowIndex].Id;
                if (checkedVal) selectedIds.Add(pid);
                else selectedIds.Remove(pid);
                UpdateSummary();
            };
            grid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= visibleProducts.Count) return;
                bool cur = Convert.ToBoolean(grid.Rows[e.RowIndex].Cells[0].Value ?? false);
                grid.Rows[e.RowIndex].Cells[0].Value = !cur;
            };

            txtFilter.TextChanged += (s, e) => RefreshGrid();
            btnSelectVisible.Click += (s, e) =>
            {
                foreach (var p in visibleProducts) selectedIds.Add(p.Id);
                RefreshGrid();
            };
            btnClearVisible.Click += (s, e) =>
            {
                foreach (var p in visibleProducts) selectedIds.Remove(p.Id);
                RefreshGrid();
            };

            var btnSave = new Button
            {
                Text = "Guardar Enlaces",
                Location = new Point(490, 474),
                Size = new Size(176, 36),
                BackColor = Color.FromArgb(124, 58, 237),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;

            var btnCancel = new Button
            {
                Text = "Cancelar",
                Location = new Point(380, 474),
                Size = new Size(100, 36),
                BackColor = Color.FromArgb(226, 232, 240),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderSize = 0;
            btnCancel.Click += (s, e) => dlg.Close();

            btnSave.Click += (s, e) =>
            {
                using var auth = new AdminAuthorizationDialog(requireSuperAdmin: false);
                if (auth.ShowDialog() != DialogResult.OK) return;

                var res = _catalogService.SaveSupplierProductLinks(sup.Id, selectedIds.ToList());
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

            RefreshGrid();
            dlg.Controls.AddRange(new Control[] { lblInfo, txtFilter, btnSelectVisible, btnClearVisible, grid, btnCancel, btnSave });

            if (dlg.ShowDialog() == DialogResult.OK)
            {
                SuppliersChanged?.Invoke();
            }
        }
    }
}
