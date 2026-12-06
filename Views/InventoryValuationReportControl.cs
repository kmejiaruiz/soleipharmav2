using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Views
{
    public class InventoryValuationReportControl : UserControl
    {
        private readonly AuditService _auditService = new();

        private TextBox txtSearch = null!;
        private DataGridView dgv = null!;
        private Label lblKpiUnits = null!;
        private Label lblKpiCost = null!;
        private Label lblKpiSale = null!;
        private Label lblKpiProfit = null!;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

        public InventoryValuationReportControl()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                BackColor = Color.White,
                Padding = new Padding(14, 10, 14, 10)
            };

            var lblTitle = new Label
            {
                Text = "Reportes > Inventario > Valorización de Inventario",
                Location = new Point(14, 16),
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
                Padding = new Padding(0, 2, 0, 0)
            };

            txtSearch = new TextBox { Width = 220, PlaceholderText = "Buscar producto o código...", Margin = new Padding(0, 3, 8, 0) };
            txtSearch.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; LoadReport(); } };
            flpRight.Controls.Add(txtSearch);

            var btnConsult = CreateBtn("🔍 Consultar", Color.FromArgb(37, 99, 235), 110);
            btnConsult.Click += (s, e) => LoadReport();
            flpRight.Controls.Add(btnConsult);

            var btnExport = CreateBtn("Excel (CSV)", Color.FromArgb(16, 185, 129), 110);
            btnExport.Click += (s, e) => CsvExporter.ExportDataGridView(dgv, $"Valorizacion_Inventario_{CurrentBranch}");
            flpRight.Controls.Add(btnExport);

            var btnPdf = CreateBtn("PDF", Color.FromArgb(220, 38, 38), 75);
            btnPdf.Click += (s, e) => PdfReportExporter.ExportPdf(dgv, "Valorización de Inventario", CurrentBranch, $"Valorizacion_{CurrentBranch}", $"Costo Total: {lblKpiCost.Text} | Venta Total: {lblKpiSale.Text}");
            flpRight.Controls.Add(btnPdf);

            pnlTop.Controls.Add(lblTitle);
            pnlTop.Controls.Add(flpRight);

            var pnlKpi = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 76,
                ColumnCount = 4,
                RowCount = 1,
                Padding = new Padding(12, 8, 12, 4),
                BackColor = Color.FromArgb(245, 247, 250)
            };
            for (int i = 0; i < 4; i++)
                pnlKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

            pnlKpi.Controls.Add(CreateKpi("UNIDADES EN STOCK", out lblKpiUnits, Color.FromArgb(37, 99, 235)), 0, 0);
            pnlKpi.Controls.Add(CreateKpi("VALOR TOTAL AL COSTO", out lblKpiCost, Color.FromArgb(15, 23, 42)), 1, 0);
            pnlKpi.Controls.Add(CreateKpi("VALOR TOTAL A LA VENTA", out lblKpiSale, Color.FromArgb(5, 150, 105)), 2, 0);
            pnlKpi.Controls.Add(CreateKpi("UTILIDAD POTENCIAL", out lblKpiProfit, Color.FromArgb(124, 58, 237)), 3, 0);

            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 12) };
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

            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 13 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 29 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Stock", FillWeight = 8, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Unit.", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Precio Venta", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Valor Costo", FillWeight = 13, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Valor Venta", FillWeight = 13, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Utilidad Pot.", FillWeight = 13, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });

            pnlCenter.Controls.Add(dgv);
            this.Controls.Add(pnlCenter);
            this.Controls.Add(pnlKpi);
            this.Controls.Add(pnlTop);
        }

        private static Button CreateBtn(string text, Color bg, int w)
        {
            var b = new Button
            {
                Text = text,
                Size = new Size(w, 31),
                BackColor = bg,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 8, 0)
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        private static Panel CreateKpi(string title, out Label lblVal, Color accent)
        {
            var card = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(4, 0, 4, 0), Padding = new Padding(12, 6, 12, 6) };
            var bar = new Panel { Dock = DockStyle.Left, Width = 4, BackColor = accent };
            var lblT = new Label { Text = title, Location = new Point(14, 8), AutoSize = true, Font = new Font("Segoe UI", 8f, FontStyle.Bold), ForeColor = Color.FromArgb(100, 116, 139) };
            lblVal = new Label { Text = "0", Location = new Point(14, 26), AutoSize = true, Font = new Font("Segoe UI", 12.5f, FontStyle.Bold), ForeColor = accent };
            card.Controls.AddRange(new Control[] { bar, lblT, lblVal });
            return card;
        }

        public void LoadReport()
        {
            try
            {
                List<InventoryValuationDto> rows = _auditService.GetInventoryValuation(CurrentBranch, txtSearch.Text);
                dgv.Rows.Clear();

                long units = 0;
                decimal sumCost = 0m;
                decimal sumSale = 0m;
                string cur = DbConfig.CurrencySymbol;

                foreach (var r in rows)
                {
                    dgv.Rows.Add(
                        r.Barcode,
                        r.ProductName,
                        r.Stock,
                        $"{cur} {r.UnitCost:N2}",
                        $"{cur} {r.UnitPrice:N2}",
                        $"{cur} {r.TotalCostValue:N2}",
                        $"{cur} {r.TotalSaleValue:N2}",
                        $"{cur} {r.PotentialProfit:N2}"
                    );
                    units += r.Stock;
                    sumCost += r.TotalCostValue;
                    sumSale += r.TotalSaleValue;
                }

                lblKpiUnits.Text = units.ToString("N0");
                lblKpiCost.Text = $"{cur} {sumCost:N2}";
                lblKpiSale.Text = $"{cur} {sumSale:N2}";
                lblKpiProfit.Text = $"{cur} {(sumSale - sumCost):N2}";
            }
            catch (Exception ex)
            {
                MessageBox.Show(DbConfig.FormatError(ex, "Error al cargar valorización"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
