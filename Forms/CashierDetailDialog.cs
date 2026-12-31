using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Forms
{
    public class CashierDetailDialog : Form
    {
        private readonly CashService _cashService = new();
        private readonly CashierSalesSummaryDto _summary;
        private readonly DateTime _dateFrom;
        private readonly DateTime _dateTo;
        private readonly List<CashierOrderDetailDto> _allOrders;
        private List<CashierOrderDetailDto> _filteredOrders = new();
        private List<PosReturnReportDto> _sessionReturns = new();

        private TextBox txtSearch = null!;
        private ComboBox cboPayMethod = null!;
        private DataGridView dgvOrders = null!;
        private DataGridView dgvItems = null!;
        private DataGridView dgvReturns = null!;
        private Label lblOrderItemsTitle = null!;
        private Label lblFilteredTotal = null!;

        public CashierDetailDialog(
            CashierSalesSummaryDto summary,
            DateTime dateFrom,
            DateTime dateTo,
            List<CashierOrderDetailDto> orders)
        {
            _summary = summary;
            _dateFrom = dateFrom;
            _dateTo = dateTo;
            _allOrders = orders;
            InitializeComponent();
            ApplyFilter();
            LoadReturns();
        }

        private void InitializeComponent()
        {
            this.Text = $"Detalle Desglosado de Caja - {_summary.FullName} ({_summary.Username})";
            this.ClientSize = new Size(1040, 680);
            this.StartPosition = FormStartPosition.CenterParent;
            this.MinimumSize = new Size(880, 560);
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f);

            // 1. Header oscuro
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(18, 10, 18, 10)
            };

            var lblTitle = new Label
            {
                Text = $"{_summary.FullName.ToUpper()}  ({_summary.Username})",
                Location = new Point(18, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = Color.White
            };

            string stLabel = _summary.SessionStatus == "open" ? "CAJA ABIERTA" : (_summary.SessionStatus == "closed" ? "CAJA CERRADA" : "SIN CAJA");
            var lblSub = new Label
            {
                Text = $"Sucursal: {_summary.Branch}   |   Período: {_dateFrom:dd/MM/yyyy} al {_dateTo:dd/MM/yyyy}   |   Estado: {stLabel}",
                Location = new Point(18, 38),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(148, 163, 184)
            };
            pnlHeader.Controls.AddRange(new Control[] { lblTitle, lblSub });

            // 2. Tarjetas KPI desglosadas
            var pnlKpis = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 76,
                ColumnCount = 7,
                RowCount = 1,
                Padding = new Padding(12, 8, 12, 4),
                BackColor = Color.FromArgb(245, 247, 250)
            };
            for (int i = 0; i < 7; i++)
                pnlKpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 14.28f));

            pnlKpis.Controls.Add(CreateCard("APERTURA (+)", $"C$ {_summary.OpeningAmount:N2}", Color.FromArgb(71, 85, 105)), 0, 0);
            pnlKpis.Controls.Add(CreateCard("EFECTIVO (+)", $"C$ {_summary.CashSales:N2}", Color.FromArgb(5, 150, 105)), 1, 0);
            pnlKpis.Controls.Add(CreateCard("TARJ. / TRANSF.", $"C$ {(_summary.CardSales + _summary.TransferSales):N2}", Color.FromArgb(14, 165, 233)), 2, 0);
            pnlKpis.Controls.Add(CreateCard("TOTAL BRUTO", $"C$ {_summary.GrossTotal:N2}", Color.FromArgb(37, 99, 235)), 3, 0);
            pnlKpis.Controls.Add(CreateCard("RETIROS (-)", $"C$ {_summary.TotalWithdrawals:N2}", Color.FromArgb(217, 119, 6)), 4, 0);
            pnlKpis.Controls.Add(CreateCard("DEVOLUC. (-)", $"C$ {_summary.TotalReturns:N2}", Color.FromArgb(220, 38, 38)), 5, 0);
            pnlKpis.Controls.Add(CreateCard("TOTAL NETO CAJA", $"C$ {_summary.NetCashBox:N2}", _summary.NetCashBox < 0 ? Color.FromArgb(185, 28, 28) : Color.FromArgb(15, 23, 42)), 6, 0);

            // 3. Barra de filtros de ventas
            var pnlFilter = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.White,
                Padding = new Padding(14, 8, 14, 6),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };

            pnlFilter.Controls.Add(new Label { Text = "Buscar Venta / Cliente:", AutoSize = true, Margin = new Padding(0, 5, 6, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            txtSearch = new TextBox { Width = 220, PlaceholderText = "Ej: #00012 o Consumidor...", Margin = new Padding(0, 2, 14, 0) };
            txtSearch.TextChanged += (s, e) => ApplyFilter();
            pnlFilter.Controls.Add(txtSearch);

            pnlFilter.Controls.Add(new Label { Text = "Método de Pago:", AutoSize = true, Margin = new Padding(0, 5, 6, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            cboPayMethod = new ComboBox { Width = 150, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 2, 14, 0) };
            cboPayMethod.Items.AddRange(new object[] { "Todos", "efectivo", "tarjeta", "transferencia" });
            cboPayMethod.SelectedIndex = 0;
            cboPayMethod.SelectedIndexChanged += (s, e) => ApplyFilter();
            pnlFilter.Controls.Add(cboPayMethod);

            lblFilteredTotal = new Label
            {
                Text = "",
                AutoSize = true,
                Margin = new Padding(10, 5, 0, 0),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(37, 99, 235)
            };
            pnlFilter.Controls.Add(lblFilteredTotal);

            // 4. Pestañas: Ventas del Turno y Devoluciones en esta Caja
            var tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Padding = new Point(12, 6)
            };
            var tabSales = new TabPage("Ventas del Turno");
            var tabReturns = new TabPage($"Devoluciones en esta Caja (C$ {_summary.TotalReturns:N2})");

            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 220,
                Padding = new Padding(8)
            };

            dgvOrders = CreateGrid();
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "N° Venta", FillWeight = 12 });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha y Hora", FillWeight = 20 });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cliente", FillWeight = 30 });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Método de Pago", FillWeight = 16 });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Artículos", FillWeight = 10, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Total", FillWeight = 14, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvOrders.SelectionChanged += (s, e) => LoadSelectedOrderItems();
            split.Panel1.Controls.Add(dgvOrders);

            lblOrderItemsTitle = new Label
            {
                Text = "Productos de la venta seleccionada:",
                Dock = DockStyle.Top,
                Height = 26,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85)
            };

            dgvItems = CreateGrid();
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 18 });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 42 });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cantidad", FillWeight = 12, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Precio Unit.", FillWeight = 14, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Subtotal", FillWeight = 14, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });

            split.Panel2.Controls.Add(dgvItems);
            split.Panel2.Controls.Add(lblOrderItemsTitle);
            tabSales.Controls.Add(split);

            dgvReturns = CreateGrid();
            dgvReturns.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "N° Dev.", FillWeight = 10 });
            dgvReturns.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Factura", FillWeight = 10 });
            dgvReturns.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha Dev.", FillWeight = 14 });
            dgvReturns.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Caja Origen", FillWeight = 13 });
            dgvReturns.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Autorizó", FillWeight = 15 });
            dgvReturns.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Artículos Devueltos", FillWeight = 26 });
            dgvReturns.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Monto Devuelto", FillWeight = 12, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = Color.FromArgb(185, 28, 28) } });
            tabReturns.Controls.Add(dgvReturns);

            tabs.TabPages.Add(tabSales);
            tabs.TabPages.Add(tabReturns);

            // 5. Footer con botón Imprimir Reporte y Cerrar
            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 58,
                BackColor = Color.White,
                Padding = new Padding(14, 10, 14, 10)
            };

            var btnPrint = new Button
            {
                Text = "Imprimir Reporte",
                Dock = DockStyle.Left,
                Width = 155,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnPrint.FlatAppearance.BorderSize = 0;
            btnPrint.Click += (s, e) => ReportPrinter.PreviewCashierSalesReport(_summary, _dateFrom, _dateTo, _allOrders, _sessionReturns);

            var btnClose = new Button
            {
                Text = "Cerrar",
                Dock = DockStyle.Right,
                Width = 115,
                BackColor = Color.FromArgb(226, 232, 240),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel,
                Cursor = Cursors.Hand
            };
            btnClose.FlatAppearance.BorderSize = 0;

            pnlFooter.Controls.Add(btnPrint);
            pnlFooter.Controls.Add(btnClose);

            this.Controls.Add(tabs);
            this.Controls.Add(pnlFilter);
            this.Controls.Add(pnlKpis);
            this.Controls.Add(pnlHeader);
            this.Controls.Add(pnlFooter);
            this.CancelButton = btnClose;
        }

        private static Panel CreateCard(string title, string value, Color accent)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = new Padding(3, 0, 3, 0)
            };
            var bar = new Panel { Dock = DockStyle.Left, Width = 4, BackColor = accent };
            var lblT = new Label
            {
                Text = title,
                Location = new Point(10, 8),
                AutoSize = true,
                Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139)
            };
            var lblV = new Label
            {
                Text = value,
                Location = new Point(10, 26),
                AutoSize = true,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = accent
            };
            card.Controls.AddRange(new Control[] { bar, lblT, lblV });
            return card;
        }

        private static DataGridView CreateGrid()
        {
            var g = new DataGridView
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
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            g.ColumnHeadersHeight = 30;
            g.EnableHeadersVisualStyles = false;
            return g;
        }

        private void LoadReturns()
        {
            try
            {
                _sessionReturns = _cashService.GetSessionReturns(_summary.LatestSessionId, _dateFrom, _dateTo, _summary.Branch);
                dgvReturns.Rows.Clear();
                foreach (var r in _sessionReturns)
                {
                    string origBox = r.OriginalSessionId.HasValue
                        ? (r.IsFromPreviousSession ? $"#CS-{r.OriginalSessionId.Value:D4} (Ant.)" : $"#CS-{r.OriginalSessionId.Value:D4}")
                        : "—";
                    dgvReturns.Rows.Add(
                        $"#DEV-{r.ReturnId:D4}",
                        $"#{r.OrderId}",
                        r.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                        origBox,
                        r.AuthorizedByName,
                        r.ItemsSummary,
                        $"-C$ {r.TotalReturned:N2}"
                    );
                }
            }
            catch { }
        }

        private void ApplyFilter()
        {
            string q = txtSearch.Text.Trim().ToLowerInvariant();
            string method = cboPayMethod.SelectedItem?.ToString() ?? "Todos";

            _filteredOrders = _allOrders.Where(o =>
            {
                bool matchMethod = method == "Todos" || o.PaymentMethod.Equals(method, StringComparison.OrdinalIgnoreCase);
                bool matchQ = string.IsNullOrEmpty(q)
                    || o.OrderId.ToString().Contains(q)
                    || $"#{o.OrderId:d5}".Contains(q)
                    || o.ClientName.ToLowerInvariant().Contains(q);
                return matchMethod && matchQ;
            }).ToList();

            dgvOrders.Rows.Clear();
            foreach (var o in _filteredOrders)
            {
                dgvOrders.Rows.Add(
                    $"#{o.OrderId:D5}",
                    o.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                    o.ClientName,
                    o.PaymentMethod.ToUpper(),
                    o.ItemsCount,
                    $"C$ {o.Total:N2}"
                );
            }

            decimal totalFiltered = _filteredOrders.Sum(o => o.Total);
            lblFilteredTotal.Text = $"Mostrando {_filteredOrders.Count} venta(s)  •  Subtotal: C$ {totalFiltered:N2}";

            LoadSelectedOrderItems();
        }

        private void LoadSelectedOrderItems()
        {
            dgvItems.Rows.Clear();
            if (dgvOrders.SelectedRows.Count == 0)
            {
                lblOrderItemsTitle.Text = "Productos de la venta seleccionada:";
                return;
            }

            int idx = dgvOrders.SelectedRows[0].Index;
            if (idx < 0 || idx >= _filteredOrders.Count) return;

            var order = _filteredOrders[idx];
            lblOrderItemsTitle.Text = $"Productos de la venta #{order.OrderId:D5} ({order.ClientName} - {order.PaymentMethod.ToUpper()}):";

            try
            {
                var items = _cashService.GetOrderItems(order.OrderId);
                foreach (var it in items)
                {
                    dgvItems.Rows.Add(
                        it.Barcode,
                        it.ProductName,
                        it.Quantity,
                        $"C$ {it.UnitPrice:N2}",
                        $"C$ {it.Subtotal:N2}"
                    );
                }
            }
            catch { }
        }
    }
}
