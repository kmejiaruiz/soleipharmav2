using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Views
{
    public class InventoryCountControl : UserControl
    {
        private readonly ProductService _productService = new();
        private readonly InventoryCountService _countService = new();

        private TextBox txtBarcodeScan = null!;
        private Button btnLoadProducts = null!;
        private TextBox txtNotes = null!;
        private DataGridView dgvCount = null!;
        private Label lblTotalCounted = null!;
        private Label lblDiscrepancies = null!;
        private Label lblNetCost = null!;
        private Button btnSaveDraft = null!;
        private Button btnApplyInventory = null!;

        private readonly List<InventoryCountItemDto> _items = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F2)
            {
                LoadBranchProducts();
                return true;
            }
            if (keyData == Keys.F3)
            {
                txtBarcodeScan.Focus();
                txtBarcodeScan.SelectAll();
                return true;
            }
            if (keyData == Keys.F4)
            {
                SaveCount(false);
                return true;
            }
            if (keyData == Keys.F5)
            {
                SaveCount(true);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        public InventoryCountControl()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            // Panel Superior: Controles de conteo
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 85,
                BackColor = Color.White,
                Padding = new Padding(15, 10, 15, 10)
            };

            btnLoadProducts = new Button
            {
                Text = "📦 Cargar Productos de Sucursal",
                Location = new Point(15, 30),
                Size = new Size(240, 36),
                BackColor = Color.FromArgb(79, 70, 229),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnLoadProducts.FlatAppearance.BorderSize = 0;
            btnLoadProducts.Click += (s, e) => LoadBranchProducts();

            var lblScan = new Label
            {
                Text = "Escanear Código de Barras (+1 al conteo):",
                Location = new Point(275, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };

            txtBarcodeScan = new TextBox
            {
                Location = new Point(275, 33),
                Width = 280,
                Font = new Font("Segoe UI", 11f),
                PlaceholderText = "Escanear o ingresar código..."
            };
            txtBarcodeScan.KeyDown += TxtBarcodeScan_KeyDown;

            var lblNotes = new Label
            {
                Text = "Notas del Conteo:",
                Location = new Point(575, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f)
            };

            txtNotes = new TextBox
            {
                Location = new Point(575, 33),
                Width = 320,
                Font = new Font("Segoe UI", 10f),
                PlaceholderText = "Ej: Conteo mensual de cierre..."
            };

            pnlTop.Controls.AddRange(new Control[] { btnLoadProducts, lblScan, txtBarcodeScan, lblNotes, txtNotes });

            // Panel Inferior: Resumen y Acciones
            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 85,
                BackColor = Color.White,
                Padding = new Padding(20, 15, 20, 15)
            };

            lblTotalCounted = new Label
            {
                Text = "Productos: 0",
                Location = new Point(20, 18),
                AutoSize = true,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };

            lblDiscrepancies = new Label
            {
                Text = "Discrepancias: 0",
                Location = new Point(170, 18),
                AutoSize = true,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Color.FromArgb(220, 38, 38)
            };

            lblNetCost = new Label
            {
                Text = "Diferencia Monetaria: C$ 0.00",
                Location = new Point(340, 18),
                AutoSize = true,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Color.FromArgb(16, 185, 129)
            };

            btnSaveDraft = new Button
            {
                Text = "💾 Guardar Preliminar",
                Location = new Point(620, 18),
                Size = new Size(180, 42),
                BackColor = Color.FromArgb(230, 235, 240),
                ForeColor = Color.FromArgb(51, 65, 85),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnSaveDraft.FlatAppearance.BorderSize = 0;
            btnSaveDraft.Click += (s, e) => SaveCount(false);

            btnApplyInventory = new Button
            {
                Text = "⚡ Aplicar al Inventario",
                Location = new Point(815, 18),
                Size = new Size(200, 42),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnApplyInventory.FlatAppearance.BorderSize = 0;
            btnApplyInventory.Click += (s, e) => SaveCount(true);

            pnlBottom.Controls.AddRange(new Control[] { lblTotalCounted, lblDiscrepancies, lblNetCost, btnSaveDraft, btnApplyInventory });

            // Panel Central: DataGridView
            var pnlCenter = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(15)
            };

            dgvCount = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.CellSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 34 }
            };

            dgvCount.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ID", Name = "colId", FillWeight = 10, ReadOnly = true });
            dgvCount.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", Name = "colCode", FillWeight = 18, ReadOnly = true });
            dgvCount.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", Name = "colName", FillWeight = 35, ReadOnly = true });
            dgvCount.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Unit.", Name = "colCost", FillWeight = 14, ReadOnly = true });
            dgvCount.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Stock Sistema", Name = "colSysStock", FillWeight = 14, ReadOnly = true });
            
            var colCounted = new DataGridViewTextBoxColumn
            {
                HeaderText = "Conteo Físico ✏️",
                Name = "colCounted",
                FillWeight = 15,
                ReadOnly = false
            };
            colCounted.DefaultCellStyle.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            colCounted.DefaultCellStyle.BackColor = Color.FromArgb(240, 249, 255);
            dgvCount.Columns.Add(colCounted);

            dgvCount.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Diferencia", Name = "colDiff", FillWeight = 12, ReadOnly = true });
            dgvCount.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dif. Monetaria", Name = "colCostDiff", FillWeight = 15, ReadOnly = true });

            dgvCount.CellEndEdit += DgvCount_CellEndEdit;

            pnlCenter.Controls.Add(dgvCount);

            this.Controls.Add(pnlCenter);
            this.Controls.Add(pnlBottom);
            this.Controls.Add(pnlTop);
        }

        public void LoadBranchProducts()
        {
            try
            {
                var prods = _productService.GetProductsForBranch(CurrentBranch);
                _items.Clear();

                foreach (var p in prods)
                {
                    _items.Add(new InventoryCountItemDto
                    {
                        ProductId = p.Id,
                        Barcode = p.Barcode ?? "",
                        ProductName = p.Name,
                        SystemStock = p.Stock,
                        CountedStock = p.Stock, // Inicialmente igual al sistema para facilitar verificación
                        UnitCost = p.Cost
                    });
                }

                RefreshGrid();
                txtBarcodeScan.Focus();
            }
            catch (Exception ex)
            {
                MessageBox.Show(Database.DbConfig.FormatError(ex, "Error al cargar productos"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void TxtBarcodeScan_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                string barcode = txtBarcodeScan.Text.Trim();
                if (string.IsNullOrEmpty(barcode)) return;

                var item = _items.FirstOrDefault(x => x.Barcode.Equals(barcode, StringComparison.OrdinalIgnoreCase));
                if (item != null)
                {
                    item.CountedStock++;
                    RefreshGrid();

                    // Seleccionar la fila escaneada
                    int idx = _items.IndexOf(item);
                    if (idx >= 0 && idx < dgvCount.Rows.Count)
                    {
                        dgvCount.ClearSelection();
                        dgvCount.Rows[idx].Selected = true;
                        dgvCount.FirstDisplayedScrollingRowIndex = idx;
                    }
                }
                else
                {
                    MessageBox.Show($"Producto con código '{barcode}' no encontrado en esta sucursal.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                txtBarcodeScan.Clear();
                txtBarcodeScan.Focus();
            }
        }

        private void DgvCount_CellEndEdit(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == dgvCount.Columns["colCounted"].Index)
            {
                if (int.TryParse(dgvCount.Rows[e.RowIndex].Cells["colCounted"].Value?.ToString(), out int counted))
                {
                    _items[e.RowIndex].CountedStock = Math.Max(0, counted);
                }
                RefreshGrid();
            }
        }

        private void RefreshGrid()
        {
            dgvCount.Rows.Clear();
            int discrepancies = 0;
            decimal totalCostDiff = 0;

            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                int rowIdx = dgvCount.Rows.Add(
                    it.ProductId,
                    it.Barcode,
                    it.ProductName,
                    $"C$ {it.UnitCost:N2}",
                    it.SystemStock,
                    it.CountedStock,
                    it.Difference,
                    $"C$ {it.TotalCostDiff:N2}"
                );

                var row = dgvCount.Rows[rowIdx];
                if (it.Difference < 0)
                {
                    row.Cells["colDiff"].Style.ForeColor = Color.Red;
                    row.Cells["colDiff"].Style.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                    discrepancies++;
                    totalCostDiff += it.TotalCostDiff;
                }
                else if (it.Difference > 0)
                {
                    row.Cells["colDiff"].Style.ForeColor = Color.Blue;
                    row.Cells["colDiff"].Style.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                    discrepancies++;
                    totalCostDiff += it.TotalCostDiff;
                }
                else
                {
                    row.Cells["colDiff"].Style.ForeColor = Color.FromArgb(16, 185, 129);
                }
            }

            lblTotalCounted.Text = $"Productos: {_items.Count}";
            lblDiscrepancies.Text = $"Discrepancias: {discrepancies}";
            lblNetCost.Text = $"Diferencia Monetaria: C$ {totalCostDiff:N2}";
            lblNetCost.ForeColor = totalCostDiff >= 0 ? Color.FromArgb(16, 185, 129) : Color.Red;
        }

        private void SaveCount(bool applyImmediately)
        {
            if (_items.Count == 0)
            {
                MessageBox.Show("Cargue primero los productos para realizar el conteo.", "Sin Datos", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string actionMsg = applyImmediately
                ? "¿Está seguro de aplicar este conteo directamente al inventario? Se actualizará el stock de la sucursal en el sistema."
                : "¿Desea guardar este conteo como borrador preliminar?";

            if (MessageBox.Show(actionMsg, "Confirmación", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            var dto = new InventoryCountDto
            {
                Branch = CurrentBranch,
                Notes = txtNotes.Text.Trim(),
                Items = new List<InventoryCountItemDto>(_items)
            };

            var res = _countService.SaveOrApplyCount(dto, applyImmediately);
            if (res.success)
            {
                MessageBox.Show(res.message, "Éxito", MessageBoxButtons.OK, MessageBoxIcon.Information);
                if (applyImmediately)
                {
                    LoadBranchProducts(); // Recargar con los nuevos stocks
                }
            }
            else
            {
                MessageBox.Show(res.message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
