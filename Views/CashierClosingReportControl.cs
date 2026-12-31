using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Text.Json;
using System.Windows.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Views
{
    public class CashierClosingReportControl : UserControl
    {
        private readonly CashService _cashService = new();

        private DateTimePicker dtpFrom = null!;
        private DateTimePicker dtpTo = null!;
        private Button btnRefresh = null!;
        private Button btnPrintTicket = null!;
        private DataGridView dgvCashiers = null!;

        private Label lblKpiGross = null!;
        private Label lblKpiCash = null!;
        private Label lblKpiWithdrawals = null!;
        private Label lblKpiNet = null!;

        private List<CashierSalesSummaryDto> _rows = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

        public CashierClosingReportControl()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f);

            // Header de filtros
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 60,
                BackColor = Color.White,
                Padding = new Padding(14, 10, 14, 10)
            };

            var lblTitle = new Label
            {
                Text = "Reportes > Caja > Cierre por Cajero",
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

            flpRight.Controls.Add(new Label { Text = "Desde:", AutoSize = true, Margin = new Padding(6, 7, 4, 0) });
            dtpFrom = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Width = 115,
                Value = DateTime.Today,
                Margin = new Padding(0, 3, 10, 0)
            };
            flpRight.Controls.Add(dtpFrom);

            flpRight.Controls.Add(new Label { Text = "Hasta:", AutoSize = true, Margin = new Padding(4, 7, 4, 0) });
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
            flpRight.Controls.Add(dtpTo);

            btnRefresh = new Button
            {
                Text = "Consultar",
                Size = new Size(100, 32),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(4, 1, 8, 0)
            };
            btnRefresh.FlatAppearance.BorderSize = 0;
            btnRefresh.Click += (s, e) => LoadReport();
            flpRight.Controls.Add(btnRefresh);

            btnPrintTicket = new Button
            {
                Text = "Ticket Térmico",
                Size = new Size(125, 32),
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Enabled = false,
                Margin = new Padding(0, 1, 0, 0)
            };
            btnPrintTicket.FlatAppearance.BorderSize = 0;
            btnPrintTicket.Click += (s, e) => PrintSelectedCashierTicket();
            flpRight.Controls.Add(btnPrintTicket);

            var btnExportCsv = new Button
            {
                Text = "📊 Excel (CSV)",
                Size = new Size(120, 32),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 1, 0, 0)
            };
            btnExportCsv.FlatAppearance.BorderSize = 0;
            btnExportCsv.Click += (s, e) => CsvExporter.ExportDataGridView(dgvCashiers, $"Cierre_Cajeros_{CurrentBranch}");
            flpRight.Controls.Add(btnExportCsv);

            pnlTop.Controls.Add(lblTitle);
            pnlTop.Controls.Add(flpRight);

            // Tarjetas resumen (Total Bruto, Efectivo, Retiros, Total Neto)
            var pnlKpi = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 82,
                ColumnCount = 4,
                RowCount = 1,
                Padding = new Padding(12, 10, 12, 4),
                BackColor = Color.FromArgb(245, 247, 250)
            };
            for (int i = 0; i < 4; i++)
                pnlKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

            pnlKpi.Controls.Add(CreateKpiCard("TOTAL BRUTO VENTAS", out lblKpiGross, Color.FromArgb(37, 99, 235)), 0, 0);
            pnlKpi.Controls.Add(CreateKpiCard("VENTAS EN EFECTIVO", out lblKpiCash, Color.FromArgb(5, 150, 105)), 1, 0);
            pnlKpi.Controls.Add(CreateKpiCard("TOTAL RETIROS (-)", out lblKpiWithdrawals, Color.FromArgb(217, 119, 6)), 2, 0);
            pnlKpi.Controls.Add(CreateKpiCard("TOTAL NETO EN CAJA", out lblKpiNet, Color.FromArgb(15, 23, 42)), 3, 0);

            // Tabla por cajero
            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 6, 12, 12) };

            dgvCashiers = new DataGridView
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
            dgvCashiers.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvCashiers.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvCashiers.ColumnHeadersHeight = 32;
            dgvCashiers.EnableHeadersVisualStyles = false;

            dgvCashiers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sesión", FillWeight = 9, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgvCashiers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cajero", FillWeight = 11 });
            dgvCashiers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nombre", FillWeight = 16 });
            dgvCashiers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sucursal", FillWeight = 12 });
            dgvCashiers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Ventas", FillWeight = 6, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgvCashiers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Apertura", FillWeight = 10, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvCashiers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Efectivo", FillWeight = 10, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvCashiers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tarj / Transf", FillWeight = 10, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvCashiers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Total Bruto", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvCashiers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Devoluc. (-)", FillWeight = 10, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, ForeColor = Color.FromArgb(185, 28, 28) } });
            dgvCashiers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Retiros Totaliz. (-)", FillWeight = 10, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvCashiers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Total Neto Caja", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvCashiers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Estado", Name = "colStatus", FillWeight = 9, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });

            dgvCashiers.SelectionChanged += (s, e) =>
            {
                var sel = GetSelectedRow();
                btnPrintTicket.Enabled = sel != null && sel.LatestSessionId.HasValue;
            };
            dgvCashiers.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0) OpenInteractiveDetailForSelected();
            };
            dgvCashiers.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    OpenInteractiveDetailForSelected();
                }
            };

            pnlCenter.Controls.Add(dgvCashiers);

            this.Controls.Add(pnlCenter);
            this.Controls.Add(pnlKpi);
            this.Controls.Add(pnlTop);
        }

        private static Panel CreateKpiCard(string title, out Label lblValue, Color accent)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = new Padding(4, 0, 4, 0),
                Padding = new Padding(12, 8, 12, 8)
            };

            var bar = new Panel { Dock = DockStyle.Left, Width = 4, BackColor = accent };
            var lblT = new Label
            {
                Text = title,
                Location = new Point(14, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139)
            };
            lblValue = new Label
            {
                Text = "C$ 0.00",
                Location = new Point(14, 30),
                AutoSize = true,
                Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
                ForeColor = accent
            };

            card.Controls.AddRange(new Control[] { bar, lblT, lblValue });
            return card;
        }

        public void LoadReport()
        {
            if (dtpTo.Value.Date < dtpFrom.Value.Date)
            {
                MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                dtpTo.Focus();
                return;
            }

            try
            {
                _rows = _cashService.GetCashierClosingReport(CurrentBranch, dtpFrom.Value, dtpTo.Value);
                dgvCashiers.Rows.Clear();

                decimal sumGross = 0, sumCash = 0, sumWithdrawals = 0, sumNet = 0;

                foreach (var r in _rows)
                {
                    sumGross += r.GrossTotal;
                    sumCash += r.CashSales;
                    sumWithdrawals += r.TotalWithdrawals;
                    sumNet += r.NetCashBox;

                    string stText = r.SessionStatus switch
                    {
                        "open" => "ABIERTA",
                        "por_cerrar" => "POR CERRAR",
                        "closed" => "CERRADA",
                        _ => "SIN CAJA"
                    };

                    int idx = dgvCashiers.Rows.Add(
                        r.LatestSessionId.HasValue ? $"#CS-{r.LatestSessionId.Value:D4}" : "—",
                        r.Username,
                        r.FullName,
                        r.Branch,
                        r.OrdersCount,
                        $"C$ {r.OpeningAmount:N2}",
                        $"C$ {r.CashSales:N2}",
                        $"C$ {(r.CardSales + r.TransferSales):N2}",
                        $"C$ {r.GrossTotal:N2}",
                        $"C$ {r.TotalReturns:N2}",
                        $"C$ {r.TotalWithdrawals:N2}",
                        $"C$ {r.NetCashBox:N2}",
                        stText
                    );

                    var stCell = dgvCashiers.Rows[idx].Cells["colStatus"];
                    stCell.Style.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
                    stCell.Style.ForeColor = r.SessionStatus == "open"
                        ? Color.FromArgb(5, 150, 105)
                        : (r.SessionStatus == "closed" ? Color.FromArgb(37, 99, 235) : Color.Gray);
                }

                lblKpiGross.Text = $"C$ {sumGross:N2}";
                lblKpiCash.Text = $"C$ {sumCash:N2}";
                lblKpiWithdrawals.Text = $"C$ {sumWithdrawals:N2}";
                lblKpiNet.Text = $"C$ {sumNet:N2}";
            }
            catch (Exception ex)
            {
                MessageBox.Show(Database.DbConfig.FormatError(ex, "Error al cargar cierre por cajero"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private CashierSalesSummaryDto? GetSelectedRow()
        {
            if (dgvCashiers.SelectedRows.Count == 0) return null;
            int idx = dgvCashiers.SelectedRows[0].Index;
            if (idx < 0 || idx >= _rows.Count) return null;
            return _rows[idx];
        }

        private void PrintSelectedCashierTicket()
        {
            var sel = GetSelectedRow();
            if (sel?.LatestSessionId == null) return;

            var session = _cashService.GetSessionById(sel.LatestSessionId.Value);
            if (session == null) return;

            var denoms = new Dictionary<int, int>();
            if (!string.IsNullOrWhiteSpace(session.ClosingDenominationsJson))
            {
                try
                {
                    denoms = JsonSerializer.Deserialize<Dictionary<int, int>>(session.ClosingDenominationsJson) ?? new();
                }
                catch { }
            }

            ReportPrinter.PreviewCashClosingThermal(session, session.TotalWithdrawals, denoms);
        }

        private void OpenInteractiveDetailForSelected()
        {
            var sel = GetSelectedRow();
            if (sel == null) return;

            try
            {
                var orders = _cashService.GetCashierOrders(sel.UserId, CurrentBranch, dtpFrom.Value, dtpTo.Value, sel.LatestSessionId);
                using var dlg = new Forms.CashierDetailDialog(sel, dtpFrom.Value, dtpTo.Value, orders);
                dlg.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show(Database.DbConfig.FormatError(ex, "Error al cargar detalle del cajero"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
