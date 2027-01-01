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
    public class ProductOrderControl : UserControl
    {
        private readonly ProductOrderService _orderService = new();
        private readonly BranchService _branchService = new();
        private readonly ProductService _productService = new();

        private ComboBox cboFilterStatus = null!;
        private TextBox txtSearch = null!;
        private DateTimePicker dtpFrom = null!;
        private DateTimePicker dtpTo = null!;
        private Button btnRefresh = null!;
        private Button btnNewOrder = null!;
        private Button btnApplyOrder = null!;

        private Label lblKpiTotal = null!;
        private Label lblKpiPending = null!;
        private Label lblKpiApplied = null!;
        private Label lblKpiReceived = null!;

        private Label lblDetailTitle = null!;
        private Label lblDetailSummary = null!;
        private DataGridView dgvOrders = null!;
        private DataGridView dgvOrderDetails = null!;

        private readonly List<ProductOrderDto> _allOrders = new();
        private readonly List<ProductOrderDto> _orders = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

        private static bool IsSuperAdmin =>
            AuthService.CurrentUser?.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F2)
            {
                ShowCreateOrderDialog();
                return true;
            }
            if (keyData == Keys.F4)
            {
                ApplySelectedOrder();
                return true;
            }
            if (keyData == Keys.F5)
            {
                LoadOrders();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        public ProductOrderControl()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.FromArgb(241, 245, 249);
            this.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            // 1. Barra Superior (Título + Filtros limpios)
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 98,
                BackColor = Color.White,
                Padding = new Padding(16, 10, 16, 10)
            };

            var pnlTopBorder = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = Color.FromArgb(226, 232, 240)
            };

            var pnlHeaderRow = new Panel { Dock = DockStyle.Top, Height = 36 };
            var lblTitle = new Label
            {
                Text = "Pedidos a Proveedores",
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(0, 2),
                AutoSize = true
            };
            var lblSubtitle = new Label
            {
                Text = "Gestión de órdenes de compra, autorizaciones y seguimiento",
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Dock = DockStyle.Right,
                TextAlign = ContentAlignment.MiddleRight,
                AutoSize = true,
                Padding = new Padding(0, 6, 0, 0)
            };
            pnlHeaderRow.Controls.Add(lblTitle);
            pnlHeaderRow.Controls.Add(lblSubtitle);

            var flpFilters = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 38,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 4, 0, 0)
            };

            flpFilters.Controls.Add(new Label { Text = "Buscar:", AutoSize = true, Margin = new Padding(0, 6, 4, 0), Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), ForeColor = Color.FromArgb(51, 65, 85) });
            txtSearch = new TextBox
            {
                Width = 185,
                PlaceholderText = "Nº pedido, proveedor o usuario...",
                Font = new Font("Segoe UI", 9f),
                Margin = new Padding(0, 2, 12, 0)
            };
            txtSearch.TextChanged += (s, e) => ApplyClientFilters();
            flpFilters.Controls.Add(txtSearch);

            flpFilters.Controls.Add(new Label { Text = "Estado:", AutoSize = true, Margin = new Padding(0, 6, 4, 0), Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), ForeColor = Color.FromArgb(51, 65, 85) });
            cboFilterStatus = new ComboBox
            {
                Width = 135,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9f),
                Margin = new Padding(0, 2, 12, 0)
            };
            cboFilterStatus.Items.AddRange(new object[] { "Todos", "Pendientes", "Aplicados", "En Tránsito", "Recibidos" });
            cboFilterStatus.SelectedIndex = 0;
            cboFilterStatus.SelectedIndexChanged += (s, e) => LoadOrders();
            flpFilters.Controls.Add(cboFilterStatus);

            flpFilters.Controls.Add(new Label { Text = "Desde:", AutoSize = true, Margin = new Padding(0, 6, 4, 0), Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), ForeColor = Color.FromArgb(51, 65, 85) });
            dtpFrom = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Width = 110,
                Value = DateTime.Today,
                Margin = new Padding(0, 2, 10, 0)
            };
            flpFilters.Controls.Add(dtpFrom);

            flpFilters.Controls.Add(new Label { Text = "Hasta:", AutoSize = true, Margin = new Padding(0, 6, 4, 0), Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), ForeColor = Color.FromArgb(51, 65, 85) });
            dtpTo = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Width = 110,
                Value = DateTime.Today,
                Margin = new Padding(0, 2, 12, 0)
            };
            dtpTo.ValueChanged += (s, e) =>
            {
                if (dtpTo.Value.Date < dtpFrom.Value.Date)
                    MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };
            flpFilters.Controls.Add(dtpTo);

            btnRefresh = CreateActionBtn("🔄 Consultar", Color.FromArgb(37, 99, 235), 112, 30);
            btnRefresh.Margin = new Padding(0, 0, 0, 0);
            btnRefresh.Click += (s, e) => LoadOrders();
            flpFilters.Controls.Add(btnRefresh);

            pnlTop.Controls.Add(flpFilters);
            pnlTop.Controls.Add(pnlHeaderRow);
            pnlTop.Controls.Add(pnlTopBorder);

            // 2. Barra de KPIs
            var pnlKpis = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = Color.FromArgb(241, 245, 249),
                Padding = new Padding(16, 10, 16, 4)
            };

            var tlpKpis = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            for (int i = 0; i < 4; i++)
                tlpKpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

            lblKpiTotal = CreateKpiCard(tlpKpis, 0, "TOTAL PEDIDOS", "0", Color.FromArgb(37, 99, 235));
            lblKpiPending = CreateKpiCard(tlpKpis, 1, "PENDIENTES", "0", Color.FromArgb(217, 119, 6));
            lblKpiApplied = CreateKpiCard(tlpKpis, 2, "APLICADOS / TRÁNSITO", "0", Color.FromArgb(79, 70, 229));
            lblKpiReceived = CreateKpiCard(tlpKpis, 3, "RECIBIDOS", "0", Color.FromArgb(5, 150, 105));

            pnlKpis.Controls.Add(tlpKpis);

            // 3. Footer con botones de acción
            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 60,
                BackColor = Color.White,
                Padding = new Padding(16, 11, 16, 11)
            };
            pnlFooter.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(226, 232, 240) });

            var lblShortcuts = new Label
            {
                Text = "Atajos: F2 Nuevo Pedido  •  F4 Aplicar Pedido Pendiente  •  F5 Actualizar",
                Dock = DockStyle.Left,
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Padding = new Padding(0, 10, 0, 0)
            };

            var flpFooterBtns = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false
            };

            btnNewOrder = CreateActionBtn("➕ Nuevo Pedido (F2)", Color.FromArgb(37, 99, 235), 170, 36);
            btnNewOrder.Click += (s, e) => ShowCreateOrderDialog();

            btnApplyOrder = CreateActionBtn("✅ Aplicar Pedido (F4)", Color.FromArgb(16, 185, 129), 175, 36);
            btnApplyOrder.Enabled = false;
            btnApplyOrder.Click += (s, e) => ApplySelectedOrder();

            flpFooterBtns.Controls.AddRange(new Control[] { btnNewOrder, btnApplyOrder });
            pnlFooter.Controls.Add(lblShortcuts);
            pnlFooter.Controls.Add(flpFooterBtns);

            // 4. SplitContainer Central: Lista de Pedidos arriba, Detalle abajo
            var pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16, 8, 16, 12),
                BackColor = Color.FromArgb(241, 245, 249)
            };

            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 285,
                SplitterWidth = 8,
                BackColor = Color.FromArgb(241, 245, 249)
            };

            // Tarjeta superior: Lista de Pedidos
            var cardOrders = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(1)
            };

            var pnlOrdersHdr = new Panel { Dock = DockStyle.Top, Height = 36, BackColor = Color.FromArgb(248, 250, 252), Padding = new Padding(12, 0, 12, 0) };
            pnlOrdersHdr.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Color.FromArgb(226, 232, 240) });
            pnlOrdersHdr.Controls.Add(new Label
            {
                Text = "Listado de Pedidos a Proveedores",
                Dock = DockStyle.Left,
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Padding = new Padding(0, 8, 0, 0)
            });

            dgvOrders = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(241, 245, 249),
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 33 },
                Font = new Font("Segoe UI", 9f)
            };
            dgvOrders.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvOrders.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvOrders.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(51, 65, 85);
            dgvOrders.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            dgvOrders.ColumnHeadersHeight = 34;
            dgvOrders.EnableHeadersVisualStyles = false;
            dgvOrders.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            dgvOrders.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            dgvOrders.DefaultCellStyle.SelectionForeColor = Color.FromArgb(15, 23, 42);

            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nº Pedido", Name = "colId", FillWeight = 11 });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Proveedor", Name = "colSupplier", FillWeight = 30 });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha", Name = "colDate", FillWeight = 18 });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Estado", Name = "colStatus", FillWeight = 15, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Creado Por", Name = "colAdmin", FillWeight = 18 });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Aplicado Por", Name = "colAppliedBy", FillWeight = 18 });

            dgvOrders.SelectionChanged += DgvOrders_SelectionChanged;

            cardOrders.Controls.Add(dgvOrders);
            cardOrders.Controls.Add(pnlOrdersHdr);

            // Tarjeta inferior: Grilla de Detalle de Items
            var cardDetails = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(1)
            };

            var pnlDetailHeader = new Panel { Dock = DockStyle.Top, Height = 36, BackColor = Color.FromArgb(248, 250, 252), Padding = new Padding(12, 0, 12, 0) };
            pnlDetailHeader.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Color.FromArgb(226, 232, 240) });

            lblDetailTitle = new Label
            {
                Text = "Ítems del Pedido Seleccionado",
                Dock = DockStyle.Left,
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Padding = new Padding(0, 8, 0, 0)
            };
            lblDetailSummary = new Label
            {
                Text = "Seleccione un pedido para ver sus ítems",
                Dock = DockStyle.Right,
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139),
                Padding = new Padding(0, 9, 0, 0)
            };
            pnlDetailHeader.Controls.Add(lblDetailTitle);
            pnlDetailHeader.Controls.Add(lblDetailSummary);

            dgvOrderDetails = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(241, 245, 249),
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 30 },
                Font = new Font("Segoe UI", 9f)
            };
            dgvOrderDetails.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvOrderDetails.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            dgvOrderDetails.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(51, 65, 85);
            dgvOrderDetails.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            dgvOrderDetails.ColumnHeadersHeight = 32;
            dgvOrderDetails.EnableHeadersVisualStyles = false;
            dgvOrderDetails.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            dgvOrderDetails.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            dgvOrderDetails.DefaultCellStyle.SelectionForeColor = Color.FromArgb(15, 23, 42);

            dgvOrderDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", Name = "colCode", FillWeight = 18 });
            dgvOrderDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", Name = "colName", FillWeight = 44 });
            dgvOrderDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cantidad Pedida", Name = "colQty", FillWeight = 14, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvOrderDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Unitario", Name = "colCost", FillWeight = 16, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvOrderDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Subtotal", Name = "colSubtotal", FillWeight = 18, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });

            cardDetails.Controls.Add(dgvOrderDetails);
            cardDetails.Controls.Add(pnlDetailHeader);

            split.Panel1.Controls.Add(cardOrders);
            split.Panel2.Controls.Add(cardDetails);
            pnlBody.Controls.Add(split);

            this.Controls.Add(pnlBody);
            this.Controls.Add(pnlKpis);
            this.Controls.Add(pnlFooter);
            this.Controls.Add(pnlTop);
        }

        private static Label CreateKpiCard(TableLayoutPanel parent, int col, string title, string value, Color accentColor)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = new Padding(col == 0 ? 0 : 6, 0, col == 3 ? 0 : 6, 0),
                Padding = new Padding(12, 8, 12, 6)
            };
            card.Controls.Add(new Panel
            {
                Dock = DockStyle.Left,
                Width = 4,
                BackColor = accentColor
            });

            var lblT = new Label
            {
                Text = title,
                Location = new Point(16, 7),
                AutoSize = true,
                Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139)
            };
            var lblV = new Label
            {
                Text = value,
                Location = new Point(16, 23),
                AutoSize = true,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42)
            };

            card.Controls.Add(lblT);
            card.Controls.Add(lblV);
            parent.Controls.Add(card, col, 0);
            return lblV;
        }

        private static Button CreateActionBtn(string text, Color bg, int minWidth, int height)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(minWidth, height),
                Padding = new Padding(12, 0, 12, 0),
                BackColor = bg,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 0, 0),
                Tag = bg
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.EnabledChanged += (s, e) =>
            {
                if (btn.Tag is not Color baseBg) return;
                if (btn.Enabled)
                {
                    btn.BackColor = baseBg;
                    btn.ForeColor = Color.White;
                }
                else
                {
                    btn.BackColor = Color.FromArgb(226, 232, 240);
                    btn.ForeColor = Color.FromArgb(148, 163, 184);
                }
            };
            return btn;
        }

        private string GetSelectedStatusCode()
        {
            return cboFilterStatus.SelectedIndex switch
            {
                1 => "pending",
                2 => "applied",
                3 => "in_transit",
                4 => "received",
                _ => "all"
            };
        }

        private static string FormatStatusSpanish(string status) => status switch
        {
            "pending" => "PENDIENTE",
            "applied" => "APLICADO",
            "in_transit" => "EN TRÁNSITO",
            "received" => "RECIBIDO",
            _ => status.ToUpper()
        };

        public void LoadOrders()
        {
            if (dtpTo.Value.Date < dtpFrom.Value.Date)
            {
                MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                dtpTo.Focus();
                return;
            }

            try
            {
                string status = GetSelectedStatusCode();
                var orders = _orderService.GetOrders(CurrentBranch, status, dtpFrom.Value, dtpTo.Value);
                _allOrders.Clear();
                _allOrders.AddRange(orders);
                ApplyClientFilters();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Error al cargar pedidos: " + ex.Message);
            }
        }

        private void ApplyClientFilters()
        {
            string q = txtSearch?.Text?.Trim() ?? "";
            IEnumerable<ProductOrderDto> query = _allOrders;

            if (!string.IsNullOrWhiteSpace(q))
            {
                query = query.Where(o =>
                    $"#{o.Id}".Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    o.SupplierName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    (o.AdminName?.Contains(q, StringComparison.OrdinalIgnoreCase) == true) ||
                    (o.AppliedByName?.Contains(q, StringComparison.OrdinalIgnoreCase) == true));
            }

            _orders.Clear();
            _orders.AddRange(query);

            dgvOrders.Rows.Clear();
            dgvOrderDetails.Rows.Clear();
            lblDetailTitle.Text = "Ítems del Pedido Seleccionado";
            lblDetailSummary.Text = "Seleccione un pedido para ver sus ítems";
            btnApplyOrder.Enabled = false;

            int pending = 0, appliedOrTransit = 0, received = 0;

            foreach (var o in _orders)
            {
                if (o.Status == "pending") pending++;
                else if (o.Status == "applied" || o.Status == "in_transit") appliedOrTransit++;
                else if (o.Status == "received") received++;

                int rowIdx = dgvOrders.Rows.Add(
                    $"#{o.Id}",
                    o.SupplierName,
                    o.OrderDate.ToString("dd/MM/yyyy HH:mm"),
                    FormatStatusSpanish(o.Status),
                    o.AdminName ?? "N/A",
                    o.AppliedByName ?? (o.AppliedAt.HasValue ? "Aplicado" : "Pendiente")
                );

                var row = dgvOrders.Rows[rowIdx];
                row.Cells["colId"].Style.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                row.Cells["colStatus"].Style.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);

                if (o.Status == "pending")
                    row.Cells["colStatus"].Style.ForeColor = Color.FromArgb(202, 138, 4);
                else if (o.Status == "applied")
                    row.Cells["colStatus"].Style.ForeColor = Color.FromArgb(37, 99, 235);
                else if (o.Status == "in_transit")
                    row.Cells["colStatus"].Style.ForeColor = Color.FromArgb(217, 119, 6);
                else if (o.Status == "received")
                    row.Cells["colStatus"].Style.ForeColor = Color.FromArgb(16, 185, 129);
            }

            lblKpiTotal.Text = _orders.Count.ToString();
            lblKpiPending.Text = pending.ToString();
            lblKpiApplied.Text = appliedOrTransit.ToString();
            lblKpiReceived.Text = received.ToString();
        }

        private void DgvOrders_SelectionChanged(object? sender, EventArgs e)
        {
            dgvOrderDetails.Rows.Clear();
            if (dgvOrders.SelectedRows.Count == 0)
            {
                btnApplyOrder.Enabled = false;
                return;
            }

            int idx = dgvOrders.SelectedRows[0].Index;
            if (idx >= 0 && idx < _orders.Count)
            {
                var summary = _orders[idx];
                btnApplyOrder.Enabled = summary.Status == "pending";

                var order = _orderService.GetOrderWithItems(summary.Id);
                if (order != null)
                {
                    lblDetailTitle.Text = $"Ítems del Pedido #{order.Id}  •  {order.SupplierName}";
                    int totalUnits = order.Items.Sum(i => i.Quantity);
                    decimal totalAmount = order.Items.Sum(i => i.Subtotal);
                    lblDetailSummary.Text = $"{order.Items.Count} producto(s)  •  {totalUnits} unidades  •  Total Pedido: C$ {totalAmount:N2}";

                    foreach (var it in order.Items)
                    {
                        dgvOrderDetails.Rows.Add(
                            it.Barcode,
                            it.ProductName,
                            it.Quantity,
                            $"C$ {it.Price:N2}",
                            $"C$ {it.Subtotal:N2}"
                        );
                    }
                }
            }
        }

        private void ApplySelectedOrder()
        {
            if (dgvOrders.SelectedRows.Count == 0)
            {
                MessageBox.Show("Seleccione un pedido de la lista para aplicarlo.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int idx = dgvOrders.SelectedRows[0].Index;
            var order = _orders[idx];

            if (order.Status != "pending")
            {
                MessageBox.Show($"Este pedido ya se encuentra en estado '{FormatStatusSpanish(order.Status)}'. Solo los pedidos pendientes pueden aplicarse.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // Solicitar credenciales de Administrador para aplicar
            using var authDlg = new AdminAuthorizationDialog();
            if (authDlg.ShowDialog() != DialogResult.OK || authDlg.AuthorizedAdmin == null)
            {
                MessageBox.Show("Acción cancelada. Se requieren credenciales de Administrador para aplicar pedidos.", "Cancelado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var result = _orderService.ApplyOrder(order.Id, authDlg.AuthorizedAdmin);
            if (result.success)
            {
                MessageBox.Show(result.message, "¡Pedido Aplicado!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                LoadOrders();
            }
            else
            {
                MessageBox.Show(result.message, "Error al Aplicar", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ShowCreateOrderDialog()
        {
            using var dlg = new Form
            {
                Text = "Crear Nuevo Pedido a Proveedor — Soleipharma",
                ClientSize = new Size(880, 620),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.FromArgb(241, 245, 249),
                Font = new Font("Segoe UI", 9.5f),
                AutoScaleMode = AutoScaleMode.Dpi
            };

            // Header oscuro profesional
            var pnlHdr = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Color.FromArgb(15, 23, 42), Padding = new Padding(18, 10, 18, 10) };
            pnlHdr.Controls.Add(new Label
            {
                Text = "NUEVO PEDIDO A PROVEEDOR",
                Location = new Point(18, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.White
            });
            pnlHdr.Controls.Add(new Label
            {
                Text = $"Sucursal: {CurrentBranch}  •  Seleccione el proveedor y agregue los productos a solicitar",
                Location = new Point(18, 36),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(148, 163, 184)
            });

            // Panel superior de captura con TableLayoutPanel
            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 128, BackColor = Color.White, Padding = new Padding(16, 12, 16, 12) };
            pnlTop.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Color.FromArgb(226, 232, 240) });

            var tlpForm = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 6,
                RowCount = 2
            };
            tlpForm.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));       // Label 1
            tlpForm.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));   // Producto / Proveedor
            tlpForm.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));       // Label Qty
            tlpForm.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95));   // nudQty
            tlpForm.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));       // Label Cost + txtCost
            tlpForm.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));       // btnAdd

            tlpForm.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            tlpForm.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

            var lblSup = new Label { Text = "Proveedor:", AutoSize = true, Anchor = AnchorStyles.Left, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Margin = new Padding(0, 0, 8, 0) };
            var cboSup = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 9.5f), Margin = new Padding(0, 6, 0, 6) };
            var suppliers = _branchService.GetAllSuppliers();
            foreach (var s in suppliers) cboSup.Items.Add(s);
            if (cboSup.Items.Count > 0) cboSup.SelectedIndex = 0;

            tlpForm.Controls.Add(lblSup, 0, 0);
            tlpForm.Controls.Add(cboSup, 1, 0);
            tlpForm.SetColumnSpan(cboSup, 3);

            var lblProd = new Label { Text = "Producto:", AutoSize = true, Anchor = AnchorStyles.Left, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Margin = new Padding(0, 0, 8, 0) };
            var txtProd = new TextBox { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5f), PlaceholderText = "Escanear código o escribir nombre y presionar Enter...", Margin = new Padding(0, 8, 12, 6) };

            var lblQty = new Label { Text = "Cant:", AutoSize = true, Anchor = AnchorStyles.Left, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Margin = new Padding(0, 0, 6, 0) };
            var nudQty = new NumericUpDown { Dock = DockStyle.Fill, Minimum = 1, Maximum = 99999, Value = 1, Font = new Font("Segoe UI", 9.5f), Margin = new Padding(0, 8, 12, 6) };

            var pnlCostWrap = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Anchor = AnchorStyles.Left, Margin = new Padding(0, 5, 10, 0) };
            pnlCostWrap.Controls.Add(new Label { Text = "Costo C$ 🔒:", AutoSize = true, Margin = new Padding(0, 6, 6, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            var txtCost = new TextBox
            {
                Width = 95,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ReadOnly = true,
                TextAlign = HorizontalAlignment.Right,
                BackColor = Color.FromArgb(241, 245, 249)
            };
            pnlCostWrap.Controls.Add(txtCost);

            var btnAdd = CreateActionBtn("➕ Agregar", Color.FromArgb(37, 99, 235), 120, 32);
            btnAdd.Anchor = AnchorStyles.Right;
            btnAdd.Margin = new Padding(4, 5, 0, 5);

            tlpForm.Controls.Add(lblProd, 0, 1);
            tlpForm.Controls.Add(txtProd, 1, 1);
            tlpForm.Controls.Add(lblQty, 2, 1);
            tlpForm.Controls.Add(nudQty, 3, 1);
            tlpForm.Controls.Add(pnlCostWrap, 4, 1);
            tlpForm.Controls.Add(btnAdd, 5, 1);

            pnlTop.Controls.Add(tlpForm);

            // Grilla de ítems del pedido
            var dgvItems = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(241, 245, 249),
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 32 },
                Font = new Font("Segoe UI", 9f)
            };
            dgvItems.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvItems.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvItems.ColumnHeadersHeight = 32;
            dgvItems.EnableHeadersVisualStyles = false;

            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ID", Name = "colId", FillWeight = 9 });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", Name = "colCode", FillWeight = 18 });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", Name = "colName", FillWeight = 38 });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cantidad", Name = "colQty", FillWeight = 12, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Unit.", Name = "colCost", FillWeight = 15, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Subtotal", Name = "colSubtotal", FillWeight = 16, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvItems.Columns.Add(new DataGridViewButtonColumn { HeaderText = "Quitar", Text = "✕", UseColumnTextForButtonValue = true, FillWeight = 8 });

            var orderItems = new List<ProductOrderItemDto>();
            Product? currentProd = null;

            // Barra inferior
            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 64, BackColor = Color.White, Padding = new Padding(16, 12, 16, 12) };
            pnlBottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(226, 232, 240) });

            var lblTotals = new Label
            {
                Text = "0 producto(s)  •  Total Pedido: C$ 0.00",
                Dock = DockStyle.Left,
                AutoSize = true,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(0, 8, 0, 0)
            };

            var flpDlgBtns = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false
            };

            var btnSave = CreateActionBtn("💾 Guardar Pedido (Autorización)", Color.FromArgb(16, 185, 129), 240, 38);
            var btnCancel = CreateActionBtn("Cancelar", Color.FromArgb(100, 116, 139), 105, 38);
            btnCancel.DialogResult = DialogResult.Cancel;

            flpDlgBtns.Controls.AddRange(new Control[] { btnSave, btnCancel });
            pnlBottom.Controls.Add(lblTotals);
            pnlBottom.Controls.Add(flpDlgBtns);

            Action refreshOrderGrid = () =>
            {
                dgvItems.Rows.Clear();
                decimal total = 0m;
                int units = 0;
                foreach (var it in orderItems)
                {
                    dgvItems.Rows.Add(it.ProductId, it.Barcode, it.ProductName, it.Quantity, $"C$ {it.Price:N2}", $"C$ {it.Subtotal:N2}");
                    total += it.Subtotal;
                    units += it.Quantity;
                }
                lblTotals.Text = $"{orderItems.Count} producto(s)  •  {units} uds.  •  Total Pedido: C$ {total:N2}";
            };

            cboSup.SelectedIndexChanged += (s, e) =>
            {
                currentProd = null;
                txtProd.Clear();
                txtCost.Clear();
                if (orderItems.Count > 0)
                {
                    orderItems.Clear();
                    refreshOrderGrid();
                }
            };

            txtProd.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    string term = txtProd.Text.Trim();
                    if (string.IsNullOrEmpty(term)) return;
                    long? supId = (cboSup.SelectedItem as Supplier)?.Id;
                    var p = _productService.FindByBarcode(term, CurrentBranch, supId);
                    if (p == null)
                    {
                        var list = _productService.SearchProducts(term, CurrentBranch, supId);
                        if (list.Count == 1 && !ProductService.IsWildcardAll(term)) p = list[0];
                        else if (list.Count >= 1)
                        {
                            string supTitle = (cboSup.SelectedItem as Supplier)?.Name ?? "Proveedor";
                            p = SoleipharmaWin.Forms.ProductPickerDialog.Pick(
                                list,
                                $"Catálogo de Productos — {supTitle} ({CurrentBranch})",
                                term);
                        }
                    }
                    if (p != null)
                    {
                        currentProd = p;
                        txtProd.Text = $"{p.Barcode} - {p.Name}";
                        txtCost.Text = p.Cost.ToString("N2");
                        nudQty.Focus();
                    }
                    else
                    {
                        string supName = (cboSup.SelectedItem as Supplier)?.Name ?? "seleccionado";
                        MessageBox.Show($"No se encontró '{term}' asignado al proveedor '{supName}'.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            };

            btnAdd.Click += (s, e) =>
            {
                if (currentProd == null)
                {
                    MessageBox.Show("Seleccione un producto primero.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (!decimal.TryParse(txtCost.Text, out decimal cost) || cost <= 0)
                {
                    MessageBox.Show("Ingrese un costo unitario válido.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int qty = (int)nudQty.Value;
                orderItems.Add(new ProductOrderItemDto
                {
                    ProductId = currentProd.Id,
                    Barcode = currentProd.Barcode ?? "",
                    ProductName = currentProd.Name,
                    Quantity = qty,
                    Price = cost
                });

                refreshOrderGrid();
                currentProd = null;
                txtProd.Clear();
                txtCost.Clear();
                nudQty.Value = 1;
                txtProd.Focus();
            };

            dgvItems.CellContentClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == 6)
                {
                    orderItems.RemoveAt(e.RowIndex);
                    refreshOrderGrid();
                }
            };

            btnSave.Click += (s, e) =>
            {
                if (cboSup.SelectedItem is not Supplier sup)
                {
                    MessageBox.Show("Seleccione un proveedor.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (orderItems.Count == 0)
                {
                    MessageBox.Show("Agregue al menos un producto al pedido.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                using var authDlg = new AdminAuthorizationDialog();
                if (authDlg.ShowDialog() != DialogResult.OK || authDlg.AuthorizedAdmin == null)
                {
                    MessageBox.Show("El pedido no fue autorizado. Operación cancelada.", "Cancelado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                var newOrder = new ProductOrderDto
                {
                    SupplierId = sup.Id,
                    Branch = CurrentBranch,
                    Items = orderItems
                };

                var res = _orderService.CreateOrder(newOrder, authDlg.AuthorizedAdmin);
                if (res.success)
                {
                    MessageBox.Show(res.message, "¡Pedido Creado!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                    LoadOrders();
                }
                else
                {
                    MessageBox.Show(res.message, "Error al Crear Pedido", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14) };
            pnlCenter.Controls.Add(dgvItems);

            dlg.Controls.Add(pnlCenter);
            dlg.Controls.Add(pnlBottom);
            dlg.Controls.Add(pnlTop);
            dlg.Controls.Add(pnlHdr);
            dlg.CancelButton = btnCancel;

            dlg.ShowDialog();
        }
    }
}
