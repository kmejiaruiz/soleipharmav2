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
        private Button btnRefresh = null!;
        private Button btnNewOrder = null!;
        private Button btnApplyOrder = null!;
        private DataGridView dgvOrders = null!;
        private DataGridView dgvOrderDetails = null!;

        private readonly List<ProductOrderDto> _orders = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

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
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            // Barra Superior
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 70,
                BackColor = Color.White,
                Padding = new Padding(15, 12, 15, 12)
            };

            var lblTitle = new Label
            {
                Text = "Pedidos a Proveedores",
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                Location = new Point(15, 20),
                AutoSize = true
            };

            var lblFilter = new Label
            {
                Text = "Estado:",
                Location = new Point(230, 24),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };

            cboFilterStatus = new ComboBox
            {
                Location = new Point(285, 20),
                Width = 140,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5f)
            };
            cboFilterStatus.Items.AddRange(new object[] { "all", "pending", "applied", "received" });
            cboFilterStatus.SelectedIndex = 0;
            cboFilterStatus.SelectedIndexChanged += (s, e) => LoadOrders();

            btnRefresh = new Button
            {
                Text = "🔄 Actualizar",
                Location = new Point(435, 19),
                Size = new Size(110, 32),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(241, 245, 249),
                Cursor = Cursors.Hand
            };
            btnRefresh.Click += (s, e) => LoadOrders();

            btnApplyOrder = new Button
            {
                Text = "✅ Aplicar Pedido (Admin)",
                Location = new Point(780, 16),
                Size = new Size(200, 38),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnApplyOrder.FlatAppearance.BorderSize = 0;
            btnApplyOrder.Click += (s, e) => ApplySelectedOrder();

            btnNewOrder = new Button
            {
                Text = "➕ Nuevo Pedido",
                Location = new Point(995, 16),
                Size = new Size(160, 38),
                BackColor = Color.FromArgb(0, 122, 255),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnNewOrder.FlatAppearance.BorderSize = 0;
            btnNewOrder.Click += (s, e) => ShowCreateOrderDialog();

            pnlTop.Controls.AddRange(new Control[] {
                lblTitle, lblFilter, cboFilterStatus, btnRefresh,
                btnApplyOrder, btnNewOrder
            });

            // SplitContainer Central: Lista de Pedidos arriba, Detalle abajo
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 320,
                Padding = new Padding(15)
            };

            // Grilla de Pedidos
            dgvOrders = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 34 }
            };

            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nº Pedido", Name = "colId", FillWeight = 12 });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Proveedor", Name = "colSupplier", FillWeight = 30 });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha", Name = "colDate", FillWeight = 18 });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Estado", Name = "colStatus", FillWeight = 16 });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Creado Por", Name = "colAdmin", FillWeight = 20 });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Aplicado Por", Name = "colAppliedBy", FillWeight = 20 });

            dgvOrders.SelectionChanged += DgvOrders_SelectionChanged;

            // Grilla de Detalle de Items
            var pnlDetailHeader = new Panel { Dock = DockStyle.Top, Height = 30, BackColor = Color.Transparent };
            var lblDetailTitle = new Label { Text = "Ítems del Pedido Seleccionado:", Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Location = new Point(5, 5), AutoSize = true };
            pnlDetailHeader.Controls.Add(lblDetailTitle);

            dgvOrderDetails = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 30 }
            };

            dgvOrderDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", Name = "colCode", FillWeight = 20 });
            dgvOrderDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", Name = "colName", FillWeight = 45 });
            dgvOrderDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cantidad Pedida", Name = "colQty", FillWeight = 15 });
            dgvOrderDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Unitario", Name = "colCost", FillWeight = 18 });
            dgvOrderDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Subtotal", Name = "colSubtotal", FillWeight = 18 });

            var pnlBottomContainer = new Panel { Dock = DockStyle.Fill };
            pnlBottomContainer.Controls.Add(dgvOrderDetails);
            pnlBottomContainer.Controls.Add(pnlDetailHeader);

            split.Panel1.Controls.Add(dgvOrders);
            split.Panel2.Controls.Add(pnlBottomContainer);

            this.Controls.Add(split);
            this.Controls.Add(pnlTop);
        }

        public void LoadOrders()
        {
            try
            {
                string status = cboFilterStatus.SelectedItem?.ToString() ?? "all";
                var orders = _orderService.GetOrders(CurrentBranch, status);
                _orders.Clear();
                _orders.AddRange(orders);

                dgvOrders.Rows.Clear();
                dgvOrderDetails.Rows.Clear();

                foreach (var o in _orders)
                {
                    int rowIdx = dgvOrders.Rows.Add(
                        $"#{o.Id}",
                        o.SupplierName,
                        o.OrderDate.ToString("dd/MM/yyyy HH:mm"),
                        o.Status.ToUpper(),
                        o.AdminName ?? "N/A",
                        o.AppliedByName ?? (o.AppliedAt.HasValue ? "Aplicado" : "Pendiente")
                    );

                    var row = dgvOrders.Rows[rowIdx];
                    if (o.Status == "pending")
                    {
                        row.Cells["colStatus"].Style.ForeColor = Color.FromArgb(202, 138, 4); // Amarillo
                        row.Cells["colStatus"].Style.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                    }
                    else if (o.Status == "applied")
                    {
                        row.Cells["colStatus"].Style.ForeColor = Color.FromArgb(37, 99, 235); // Azul
                        row.Cells["colStatus"].Style.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                    }
                    else if (o.Status == "received")
                    {
                        row.Cells["colStatus"].Style.ForeColor = Color.FromArgb(16, 185, 129); // Verde
                        row.Cells["colStatus"].Style.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Error al cargar pedidos: " + ex.Message);
            }
        }

        private void DgvOrders_SelectionChanged(object? sender, EventArgs e)
        {
            dgvOrderDetails.Rows.Clear();
            if (dgvOrders.SelectedRows.Count == 0) return;

            int idx = dgvOrders.SelectedRows[0].Index;
            if (idx >= 0 && idx < _orders.Count)
            {
                var order = _orderService.GetOrderWithItems(_orders[idx].Id);
                if (order != null)
                {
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
                MessageBox.Show($"Este pedido ya se encuentra en estado '{order.Status.ToUpper()}'. Solo los pedidos pendientes pueden aplicarse.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                Text = "Crear Nuevo Pedido a Proveedor",
                Size = new Size(820, 600),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.FromArgb(245, 247, 250)
            };

            // Proveedor
            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 130, BackColor = Color.White, Padding = new Padding(15) };

            var lblSup = new Label { Text = "Proveedor:", Location = new Point(15, 15), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var cboSup = new ComboBox { Location = new Point(15, 38), Width = 350, DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 9.5f) };
            var suppliers = _branchService.GetAllSuppliers();
            foreach (var s in suppliers) cboSup.Items.Add(s);
            if (cboSup.Items.Count > 0) cboSup.SelectedIndex = 0;

            // Búsqueda de productos
            var lblProd = new Label { Text = "Producto:", Location = new Point(15, 75), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var txtProd = new TextBox { Location = new Point(15, 95), Width = 350, Font = new Font("Segoe UI", 9.5f), PlaceholderText = "Escanear código o escribir nombre..." };

            var lblQty = new Label { Text = "Cantidad:", Location = new Point(380, 75), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var nudQty = new NumericUpDown { Location = new Point(380, 95), Width = 90, Minimum = 1, Maximum = 99999, Value = 1, Font = new Font("Segoe UI", 9.5f) };

            var lblCost = new Label { Text = "Costo Unit. (C$):", Location = new Point(485, 75), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var txtCost = new TextBox { Location = new Point(485, 95), Width = 110, Font = new Font("Segoe UI", 9.5f) };

            var btnAdd = new Button
            {
                Text = "➕ Agregar",
                Location = new Point(610, 93),
                Size = new Size(110, 30),
                BackColor = Color.FromArgb(0, 122, 255),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };

            pnlTop.Controls.AddRange(new Control[] { lblSup, cboSup, lblProd, txtProd, lblQty, nudQty, lblCost, txtCost, btnAdd });

            // Grilla de ítems del pedido
            var dgvItems = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 32 }
            };

            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ID", Name = "colId", FillWeight = 10 });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", Name = "colCode", FillWeight = 20 });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", Name = "colName", FillWeight = 40 });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cantidad", Name = "colQty", FillWeight = 15 });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Unit.", Name = "colCost", FillWeight = 18 });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Subtotal", Name = "colSubtotal", FillWeight = 18 });

            var orderItems = new List<ProductOrderItemDto>();
            Product? currentProd = null;

            txtProd.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    string term = txtProd.Text.Trim();
                    if (string.IsNullOrEmpty(term)) return;
                    var p = _productService.FindByBarcode(term, CurrentBranch);
                    if (p == null)
                    {
                        var list = _productService.SearchProducts(term, CurrentBranch);
                        if (list.Count > 0) p = list[0];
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
                        MessageBox.Show($"No se encontró producto con '{term}'.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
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

                dgvItems.Rows.Add(currentProd.Id, currentProd.Barcode, currentProd.Name, qty, $"C$ {cost:N2}", $"C$ {(qty * cost):N2}");
                currentProd = null;
                txtProd.Clear();
                txtCost.Clear();
                nudQty.Value = 1;
                txtProd.Focus();
            };

            // Barra inferior
            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 65, BackColor = Color.White, Padding = new Padding(15) };
            var btnSave = new Button
            {
                Text = "💾 Guardar Pedido (Requiere Credenciales)",
                Dock = DockStyle.Right,
                Width = 320,
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;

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

            pnlBottom.Controls.Add(btnSave);

            dlg.Controls.Add(dgvItems);
            dlg.Controls.Add(pnlBottom);
            dlg.Controls.Add(pnlTop);

            dlg.ShowDialog();
        }
    }
}
