using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Forms
{
    public class ProductPickerDialog : Form
    {
        private readonly List<Product> _allProducts;
        private List<Product> _filtered = new();
        private TextBox txtFilter = null!;
        private Label lblCount = null!;
        private DataGridView dgv = null!;
        private Button btnSelect = null!;

        public Product? SelectedProduct { get; private set; }

        public ProductPickerDialog(List<Product> products, string title, string? initialFilter = null)
        {
            _allProducts = products ?? new List<Product>();
            InitializeComponent(title, initialFilter);
            ApplyFilter();
        }

        public static Product? Pick(List<Product> products, string title, string? initialFilter = null)
        {
            using var dlg = new ProductPickerDialog(products, title, initialFilter);
            return dlg.ShowDialog() == DialogResult.OK ? dlg.SelectedProduct : null;
        }

        private void InitializeComponent(string title, string? initialFilter)
        {
            this.Text = title;
            this.Size = new Size(820, 520);
            this.MinimumSize = new Size(680, 420);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MaximizeBox = true;
            this.MinimizeBox = false;
            this.BackColor = Color.FromArgb(248, 250, 252);
            this.Font = new Font("Segoe UI", 9.5f);
            this.KeyPreview = true;

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = Color.White,
                Padding = new Padding(14, 10, 14, 10)
            };

            var lblHint = new Label
            {
                Text = "Filtre por nombre, código de barras o proveedor (Enter o doble clic para seleccionar):",
                Location = new Point(14, 8),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85)
            };

            txtFilter = new TextBox
            {
                Location = new Point(14, 34),
                Width = 460,
                Font = new Font("Segoe UI", 10f),
                PlaceholderText = "Escriba para filtrar o %%%%% para ver todo...",
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            if (!string.IsNullOrWhiteSpace(initialFilter) && !ProductService.IsWildcardAll(initialFilter))
                txtFilter.Text = initialFilter.Trim();

            lblCount = new Label
            {
                Location = new Point(490, 38),
                Size = new Size(300, 22),
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };

            pnlTop.Controls.AddRange(new Control[] { lblHint, txtFilter, lblCount });

            var pnlGrid = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14, 10, 14, 10)
            };

            dgv = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ReadOnly = true,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 30 },
                Font = new Font("Segoe UI", 9f),
                AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(248, 250, 252) }
            };
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(30, 41, 59);
            dgv.ColumnHeadersHeight = 32;
            dgv.EnableHeadersVisualStyles = false;

            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 16 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 30 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Categoría / Marca", FillWeight = 16 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Proveedor", FillWeight = 16 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colStock",
                HeaderText = "Stock",
                FillWeight = 8,
                DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) }
            });
            dgv.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Costo",
                FillWeight = 9,
                DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight }
            });
            dgv.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Precio",
                FillWeight = 9,
                DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight }
            });

            pnlGrid.Controls.Add(dgv);

            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                BackColor = Color.White,
                Padding = new Padding(14, 10, 14, 10)
            };

            btnSelect = new Button
            {
                Text = "Seleccionar Producto",
                Size = new Size(175, 34),
                Location = new Point(615, 11),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSelect.FlatAppearance.BorderSize = 0;

            var btnCancel = new Button
            {
                Text = "Cancelar",
                Size = new Size(105, 34),
                Location = new Point(500, 11),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                BackColor = Color.FromArgb(226, 232, 240),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderSize = 0;

            pnlBottom.Controls.AddRange(new Control[] { btnCancel, btnSelect });

            this.Controls.Add(pnlGrid);
            this.Controls.Add(pnlBottom);
            this.Controls.Add(pnlTop);

            txtFilter.TextChanged += (s, e) => ApplyFilter();
            txtFilter.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Down && dgv.Rows.Count > 0)
                {
                    e.SuppressKeyPress = true;
                    dgv.Focus();
                }
                else if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    ConfirmSelection();
                }
            };

            dgv.SelectionChanged += (s, e) => btnSelect.Enabled = dgv.SelectedRows.Count > 0;
            dgv.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) ConfirmSelection(); };
            dgv.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    ConfirmSelection();
                }
            };

            btnSelect.Click += (s, e) => ConfirmSelection();
            btnCancel.Click += (s, e) => { this.DialogResult = DialogResult.Cancel; this.Close(); };

            this.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    this.DialogResult = DialogResult.Cancel;
                    this.Close();
                }
            };

            this.Shown += (s, e) =>
            {
                txtFilter.Focus();
                txtFilter.SelectAll();
            };
        }

        private void ApplyFilter()
        {
            string q = txtFilter.Text.Trim();
            bool showAll = string.IsNullOrEmpty(q) || ProductService.IsWildcardAll(q);

            _filtered = showAll
                ? _allProducts.ToList()
                : _allProducts.Where(p =>
                    p.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    (p.Barcode != null && p.Barcode.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                    (p.SupplierName != null && p.SupplierName.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                    (p.Category != null && p.Category.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                    (p.Brand != null && p.Brand.Contains(q, StringComparison.OrdinalIgnoreCase))).ToList();

            dgv.Rows.Clear();
            foreach (var p in _filtered)
            {
                string catBrand = string.Join(" / ", new[] { p.Category, p.Brand }.Where(x => !string.IsNullOrWhiteSpace(x)));
                int idx = dgv.Rows.Add(
                    p.Barcode ?? "—",
                    p.Name,
                    string.IsNullOrWhiteSpace(catBrand) ? "—" : catBrand,
                    string.IsNullOrWhiteSpace(p.SupplierName) ? "Sin Proveedor" : p.SupplierName,
                    p.Stock,
                    $"{DbConfig.CurrencySymbol} {p.Cost:N2}",
                    $"{DbConfig.CurrencySymbol} {p.Price:N2}"
                );

                var stockCell = dgv.Rows[idx].Cells["colStock"];
                if (p.Stock <= 0)
                    stockCell.Style.ForeColor = Color.FromArgb(220, 38, 38);
                else if (p.Stock <= 5)
                    stockCell.Style.ForeColor = Color.FromArgb(217, 119, 6);
                else
                    stockCell.Style.ForeColor = Color.FromArgb(5, 150, 105);
            }

            if (dgv.Rows.Count > 0)
                dgv.Rows[0].Selected = true;

            btnSelect.Enabled = dgv.SelectedRows.Count > 0;
            lblCount.Text = $"Mostrando {_filtered.Count:N0} de {_allProducts.Count:N0} productos";
        }

        private void ConfirmSelection()
        {
            if (dgv.SelectedRows.Count == 0) return;
            int idx = dgv.SelectedRows[0].Index;
            if (idx < 0 || idx >= _filtered.Count) return;
            SelectedProduct = _filtered[idx];
            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}
