using System;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaPOS.Services;
using SoleipharmaWin.Database;
using SoleipharmaWin.Forms;
using SoleipharmaWin.Models;

namespace SoleipharmaPOS.Forms
{
    public class PosPriceCheckerDialog : Form
    {
        private readonly string _currentBranch;
        private readonly PosService _posService = new();

        private TextBox txtQuery = null!;
        private Label lblName = null!;
        private Label lblBarcode = null!;
        private Label lblPrice = null!;
        private Label lblCurrentStock = null!;
        private DataGridView dgvBranches = null!;

        public PosPriceCheckerDialog(string currentBranch)
        {
            _currentBranch = currentBranch;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            Text = $"Verificador de Precios — {_currentBranch}";
            ClientSize = new Size(560, 440);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 60,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(18, 10, 18, 10)
            };
            pnlTop.Controls.Add(new Label
            {
                Text = "Verificador Rápido de Precios y Existencias",
                Location = new Point(18, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.White
            });
            pnlTop.Controls.Add(new Label
            {
                Text = $"Consulta sin agregar al carrito  •  Sucursal actual: {_currentBranch}",
                Location = new Point(18, 35),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(148, 163, 184)
            });

            txtQuery = new TextBox
            {
                Location = new Point(18, 76),
                Size = new Size(412, 32),
                Font = new Font("Segoe UI", 11.5f),
                PlaceholderText = "Escanear código de barras o escribir nombre..."
            };
            txtQuery.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    LookupProduct();
                }
            };

            var btnLookup = new Button
            {
                Text = "Consultar",
                Location = new Point(438, 75),
                Size = new Size(104, 33),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnLookup.FlatAppearance.BorderSize = 0;
            btnLookup.Click += (_, _) => LookupProduct();

            var pnlResult = new Panel
            {
                Location = new Point(18, 120),
                Size = new Size(524, 114),
                BackColor = Color.FromArgb(248, 250, 252),
                BorderStyle = BorderStyle.FixedSingle
            };

            lblName = new Label
            {
                Text = "Escanee o busque un producto para consultar...",
                Location = new Point(14, 10),
                Size = new Size(496, 26),
                AutoEllipsis = true,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42)
            };

            lblBarcode = new Label
            {
                Text = "Código: —",
                Location = new Point(14, 40),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(100, 116, 139)
            };

            lblPrice = new Label
            {
                Text = $"{DbConfig.CurrencySymbol} 0.00",
                Location = new Point(310, 44),
                Size = new Size(198, 42),
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 22f, FontStyle.Bold),
                ForeColor = Color.FromArgb(21, 128, 61)
            };

            lblCurrentStock = new Label
            {
                Text = $"Stock en {_currentBranch}: —",
                Location = new Point(14, 68),
                AutoSize = true,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 58, 138)
            };

            pnlResult.Controls.AddRange(new Control[] { lblName, lblBarcode, lblPrice, lblCurrentStock });

            var lblBranchesTitle = new Label
            {
                Text = "Disponibilidad por Sucursal:",
                Location = new Point(18, 244),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105)
            };

            dgvBranches = new DataGridView
            {
                Location = new Point(18, 266),
                Size = new Size(524, 112),
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeight = 30,
                RowTemplate = { Height = 28 }
            };
            dgvBranches.EnableHeadersVisualStyles = false;
            dgvBranches.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(30, 41, 59);
            dgvBranches.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            dgvBranches.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.8f, FontStyle.Bold);
            dgvBranches.Columns.Add(new DataGridViewTextBoxColumn { Name = "colBranch", HeaderText = "Sucursal", FillWeight = 65 });
            dgvBranches.Columns.Add(new DataGridViewTextBoxColumn { Name = "colStk", HeaderText = "Stock", FillWeight = 35, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });

            var btnClose = new Button
            {
                Text = "Cerrar (Esc)",
                Location = new Point(402, 390),
                Size = new Size(140, 38),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel
            };
            btnClose.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

            Controls.AddRange(new Control[] { pnlTop, txtQuery, btnLookup, pnlResult, lblBranchesTitle, dgvBranches, btnClose });
            CancelButton = btnClose;
            Shown += (_, _) => txtQuery.Focus();
        }

        private void LookupProduct()
        {
            var q = txtQuery.Text.Trim();
            if (string.IsNullOrEmpty(q)) return;

            try
            {
                Product? prod = _posService.FindPosProductByBarcode(q, _currentBranch);
                if (prod == null)
                {
                    var matches = _posService.SearchPosProducts(q, _currentBranch);
                    if (matches.Count == 0)
                    {
                        MessageBox.Show("No se encontró el producto en esta sucursal.",
                            "Sin Resultados", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        txtQuery.SelectAll();
                        return;
                    }
                    prod = matches.Count == 1
                        ? matches[0]
                        : ProductPickerDialog.Pick(matches, "Seleccionar Producto a Consultar", q);
                }

                if (prod == null) return;

                lblName.Text = prod.Name;
                lblBarcode.Text = $"Código: {(string.IsNullOrWhiteSpace(prod.Barcode) ? "—" : prod.Barcode)}";
                lblPrice.Text = $"{DbConfig.CurrencySymbol} {prod.Price:N2}";
                lblCurrentStock.Text = $"Stock en {_currentBranch}: {prod.Stock} uds.";
                lblCurrentStock.ForeColor = prod.Stock > 0 ? Color.FromArgb(30, 58, 138) : Color.FromArgb(220, 38, 38);

                dgvBranches.Rows.Clear();
                var branches = _posService.GetProductStockAcrossBranches(prod.Id);
                foreach (var (br, stk) in branches)
                {
                    int idx = dgvBranches.Rows.Add(br, stk);
                    dgvBranches.Rows[idx].Cells["colStk"].Style.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                    dgvBranches.Rows[idx].Cells["colStk"].Style.ForeColor = stk > 0
                        ? Color.FromArgb(21, 128, 61)
                        : Color.FromArgb(220, 38, 38);
                }

                txtQuery.SelectAll();
                txtQuery.Focus();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al consultar precio: {ex.Message}",
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
