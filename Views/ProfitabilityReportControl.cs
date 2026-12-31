using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Views
{
    public class ProfitabilityReportControl : UserControl
    {
        private readonly CashService _cashService = new();
        private List<ProfitabilityRowDto> _rows = new();

        private TextBox txtSearch = null!;
        private DateTimePicker dtpFrom = null!;
        private DateTimePicker dtpTo = null!;
        private Button btnRefresh = null!;
        private Button btnPrint = null!;
        private DataGridView dgv = null!;
        private Label lblSummary = null!;

        public string CurrentBranch { get; set; } = "Principal";

        public ProfitabilityReportControl()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            Dock = DockStyle.Fill;
            BackColor = Color.FromArgb(245, 247, 250);
            Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 60,
                BackColor = Color.White,
                Padding = new Padding(14, 10, 14, 10)
            };

            var lblTitle = new Label
            {
                Text = "Reportes > Inventario > Utilidad y Márgenes Reales",
                Location = new Point(14, 17),
                AutoSize = true,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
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

            txtSearch = new TextBox
            {
                Width = 180,
                Margin = new Padding(0, 3, 8, 0),
                PlaceholderText = "Filtrar producto o categoría..."
            };
            txtSearch.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; LoadReport(); } };
            flpRight.Controls.Add(txtSearch);

            flpRight.Controls.Add(new Label { Text = "Desde:", AutoSize = true, Margin = new Padding(4, 7, 4, 0) });
            dtpFrom = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Width = 110,
                Value = DateTime.Today.AddDays(-30),
                Margin = new Padding(0, 3, 8, 0)
            };
            flpRight.Controls.Add(dtpFrom);

            flpRight.Controls.Add(new Label { Text = "Hasta:", AutoSize = true, Margin = new Padding(4, 7, 4, 0) });
            dtpTo = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Width = 110,
                Value = DateTime.Today,
                Margin = new Padding(0, 3, 8, 0)
            };
            flpRight.Controls.Add(dtpTo);

            btnRefresh = new Button
            {
                Text = "Consultar",
                Size = new Size(96, 32),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(4, 1, 8, 0)
            };
            btnRefresh.FlatAppearance.BorderSize = 0;
            btnRefresh.Click += (_, _) => LoadReport();
            flpRight.Controls.Add(btnRefresh);

            btnPrint = new Button
            {
                Text = "Imprimir Reporte",
                Size = new Size(132, 32),
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 0, 0)
            };
            btnPrint.FlatAppearance.BorderSize = 0;
            btnPrint.Click += (_, _) =>
            {
                if (_rows.Count == 0)
                {
                    MessageBox.Show("No hay ventas en el período seleccionado para imprimir.",
                        "Sin Datos", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                PdfReportExporter.ShowPreview(dgv, "Reporte de Utilidad y Márgenes Reales", CurrentBranch, lblSummary.Text);
            };
            flpRight.Controls.Add(btnPrint);

            pnlTop.Controls.Add(lblTitle);
            pnlTop.Controls.Add(flpRight);

            var pnlGrid = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };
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
                RowTemplate = { Height = 30 },
                Font = new Font("Segoe UI", 9f)
            };
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgv.ColumnHeadersHeight = 32;
            dgv.EnableHeadersVisualStyles = false;

            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 10 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 22 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Categoría", FillWeight = 11 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sucursal", FillWeight = 10 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Vend.", FillWeight = 6, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dev.", FillWeight = 6, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Neto", FillWeight = 6, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Venta Neta", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Total", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Utilidad Neta", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Margen %", FillWeight = 9, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });

            pnlGrid.Controls.Add(dgv);

            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 46,
                BackColor = Color.White,
                Padding = new Padding(14, 11, 14, 11)
            };
            lblSummary = new Label
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Text = "Venta Neta: C$ 0.00   |   Costo Total: C$ 0.00   |   Utilidad Neta: C$ 0.00   |   Margen Prom.: 0.00%"
            };
            pnlFooter.Controls.Add(lblSummary);

            Controls.Add(pnlGrid);
            Controls.Add(pnlFooter);
            Controls.Add(pnlTop);
        }

        public void LoadReport()
        {
            if (dtpTo.Value.Date < dtpFrom.Value.Date)
            {
                MessageBox.Show("Hasta tiene que ser mayor o igual que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                var curUser = AuthService.CurrentUser;
                bool isSuper = curUser?.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;
                string? branchParam = (isSuper && CurrentBranch.Equals("Todas", StringComparison.OrdinalIgnoreCase)) ? null : CurrentBranch;

                _rows = _cashService.GetProfitabilityReport(branchParam, dtpFrom.Value, dtpTo.Value, txtSearch.Text);
                dgv.Rows.Clear();

                decimal totSales = 0m;
                decimal totCost = 0m;
                decimal totProfit = 0m;

                foreach (var r in _rows)
                {
                    totSales += r.NetSalesAmount;
                    totCost += r.TotalCost;
                    totProfit += r.NetProfit;

                    int idx = dgv.Rows.Add(
                        string.IsNullOrWhiteSpace(r.Barcode) ? "—" : r.Barcode,
                        r.ProductName,
                        r.Category,
                        r.Branch,
                        r.QtySold,
                        r.QtyReturned,
                        r.NetQty,
                        $"C$ {r.NetSalesAmount:N2}",
                        $"C$ {r.TotalCost:N2}",
                        $"C$ {r.NetProfit:N2}",
                        $"{r.MarginPercent:N2}%"
                    );

                    var profitColor = r.NetProfit >= 0 ? Color.FromArgb(21, 128, 61) : Color.FromArgb(185, 28, 28);
                    dgv.Rows[idx].Cells[9].Style.ForeColor = profitColor;
                    dgv.Rows[idx].Cells[10].Style.ForeColor = profitColor;
                }

                decimal avgMargin = totSales > 0 ? Math.Round((totProfit / totSales) * 100m, 2) : 0m;
                lblSummary.Text = $"Venta Neta: C$ {totSales:N2}   |   Costo Total: C$ {totCost:N2}   |   Utilidad Neta: C$ {totProfit:N2}   |   Margen Prom.: {avgMargin:N2}%";
                lblSummary.ForeColor = totProfit >= 0 ? Color.FromArgb(21, 128, 61) : Color.FromArgb(185, 28, 28);
            }
            catch (Exception ex)
            {
                MessageBox.Show(DbConfig.FormatError(ex, "Error al cargar reporte de utilidad"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
