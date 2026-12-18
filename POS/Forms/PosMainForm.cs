using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SoleipharmaPOS.Services;
using SoleipharmaWin.Database;
using SoleipharmaWin.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaPOS.Forms
{
    public class PosMainForm : Form
    {
        private readonly User _currentUser;
        private readonly CashSessionDto _session;
        private string _branch;
        private readonly PosService _posService = new();
        private readonly ProductService _productService = new();
        private readonly List<PosCartItem> _cart = new();

        private Label lblBranch = null!;
        private Label lblUser = null!;
        private Label lblSession = null!;
        private Label lblSyncStatus = null!;
        private TextBox txtSearch = null!;
        private DataGridView dgvCart = null!;
        private Label lblItemsCount = null!;
        private Label lblSubtotal = null!;
        private Label lblTax = null!;
        private Label lblTotal = null!;
        private Button btnPay = null!;
        private System.Windows.Forms.Timer _syncTimer = null!;

        public PosMainForm(User currentUser, CashSessionDto session, string branch)
        {
            _currentUser = currentUser;
            _session = session;
            _branch = branch;
            InitializeComponents();
            RefreshCartGrid();
        }

        private void InitializeComponents()
        {
            var bizName = string.IsNullOrWhiteSpace(AppConfig.Current.BusinessName)
                ? "SOLEIPHARMA"
                : AppConfig.Current.BusinessName;

            Text = $"{bizName} — Punto de Venta (POS) | Sucursal: {_branch}";
            WindowState = FormWindowState.Maximized;
            MinimumSize = new Size(1024, 680);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(241, 245, 249);
            Font = new Font("Segoe UI", 10F);
            KeyPreview = true;
            KeyDown += PosMainForm_KeyDown;

            // ── TOP BAR ──────────────────────────────────────────────────────
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(16, 10, 16, 10)
            };

            var lblBrand = new Label
            {
                Text = $"{bizName} POS",
                Font = new Font("Segoe UI", 15F, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(16, 10)
            };

            lblBranch = new Label
            {
                Text = $"Sucursal: {_branch} (Bloqueada)",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(56, 189, 248),
                AutoSize = true,
                Location = new Point(18, 39)
            };

            lblUser = new Label
            {
                Text = $"Cajero: {_currentUser.DisplayName} ({_currentUser.Username})",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(226, 232, 240),
                AutoSize = true,
                Location = new Point(340, 14)
            };

            lblSession = new Label
            {
                Text = $"Caja #CS-{_session.Id:D4} | Apertura: {_session.OpenedAt:dd/MM/yyyy HH:mm}",
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(148, 163, 184),
                AutoSize = true,
                Location = new Point(340, 38)
            };

            var pnlTopButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 6, 0, 0)
            };

            var btnSync = CreateTopButton("Sincronizar Stock (F5)", Color.FromArgb(30, 64, 175));
            btnSync.Click += (_, _) => SyncCartStock(manual: true);

            var btnReassignBranch = CreateTopButton("Cambiar Sucursal", Color.FromArgb(71, 85, 105));
            btnReassignBranch.Click += BtnReassignBranch_Click;

            var btnCloseRegister = CreateTopButton("Cerrar Caja (F8)", Color.FromArgb(217, 119, 6));
            btnCloseRegister.Click += BtnCloseRegister_Click;

            var btnExit = CreateTopButton("Salir", Color.FromArgb(185, 28, 28));
            btnExit.Click += (_, _) => Close();

            pnlTopButtons.Controls.AddRange(new Control[] { btnSync, btnReassignBranch, btnCloseRegister, btnExit });
            pnlTop.Controls.AddRange(new Control[] { lblBrand, lblBranch, lblUser, lblSession, pnlTopButtons });

            // ── SEARCH BAR ───────────────────────────────────────────────────
            var pnlSearch = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = Color.White,
                Padding = new Padding(16, 12, 16, 12)
            };
            pnlSearch.Paint += (_, e) =>
            {
                using var pen = new Pen(Color.FromArgb(226, 232, 240));
                e.Graphics.DrawLine(pen, 0, pnlSearch.Height - 1, pnlSearch.Width, pnlSearch.Height - 1);
            };

            var lblSearchIcon = new Label
            {
                Text = "Buscar / Escanear (F2):",
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                AutoSize = true,
                Location = new Point(16, 22)
            };

            txtSearch = new TextBox
            {
                Location = new Point(210, 17),
                Size = new Size(520, 32),
                Font = new Font("Segoe UI", 12F),
                PlaceholderText = "Escanear código de barras o escribir nombre del producto..."
            };
            txtSearch.KeyDown += TxtSearch_KeyDown;

            var btnSearch = new Button
            {
                Text = "Buscar Producto",
                Location = new Point(742, 16),
                Size = new Size(160, 34),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSearch.FlatAppearance.BorderSize = 0;
            btnSearch.Click += (_, _) => SearchAndAddProduct();

            lblSyncStatus = new Label
            {
                Text = "Stock sincronizado con Trastienda",
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(22, 163, 74),
                AutoSize = true,
                Location = new Point(920, 23)
            };

            pnlSearch.Controls.AddRange(new Control[] { lblSearchIcon, txtSearch, btnSearch, lblSyncStatus });

            // ── BOTTOM SUMMARY & PAY BAR ─────────────────────────────────────
            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 104,
                BackColor = Color.White,
                Padding = new Padding(20, 12, 20, 12)
            };
            pnlBottom.Paint += (_, e) =>
            {
                using var pen = new Pen(Color.FromArgb(203, 213, 225), 2);
                e.Graphics.DrawLine(pen, 0, 0, pnlBottom.Width, 0);
            };

            lblItemsCount = new Label
            {
                Text = "Artículos: 0",
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105),
                AutoSize = true,
                Location = new Point(20, 18)
            };

            var lblHint = new Label
            {
                Text = "F2: Buscar | F4: Cobrar | F5: Sincronizar Stock | F8: Cerrar Caja | Supr: Quitar artículo",
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(100, 116, 139),
                AutoSize = true,
                Location = new Point(20, 52)
            };

            lblSubtotal = new Label
            {
                Text = "Subtotal: C$ 0.00",
                Font = new Font("Segoe UI", 10.5F),
                ForeColor = Color.FromArgb(71, 85, 105),
                AutoSize = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(560, 16)
            };

            lblTax = new Label
            {
                Text = "IVA: C$ 0.00",
                Font = new Font("Segoe UI", 10.5F),
                ForeColor = Color.FromArgb(71, 85, 105),
                AutoSize = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(560, 44)
            };

            lblTotal = new Label
            {
                Text = "C$ 0.00",
                Font = new Font("Segoe UI", 24F, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                AutoSize = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(740, 24)
            };

            btnPay = new Button
            {
                Text = "COBRAR (F4)",
                Size = new Size(210, 68),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(pnlBottom.Width - 230, 18),
                BackColor = Color.FromArgb(22, 163, 74),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnPay.FlatAppearance.BorderSize = 0;
            btnPay.Click += (_, _) => OpenCheckout();

            pnlBottom.Controls.AddRange(new Control[]
            {
                lblItemsCount, lblHint, lblSubtotal, lblTax, lblTotal, btnPay
            });
            pnlBottom.Resize += (_, _) =>
            {
                btnPay.Left = pnlBottom.Width - btnPay.Width - 20;
                lblTotal.Left = btnPay.Left - lblTotal.Width - 28;
                lblSubtotal.Left = lblTotal.Left - 200;
                lblTax.Left = lblTotal.Left - 200;
            };

            // ── CART GRID ────────────────────────────────────────────────────
            var pnlGridWrap = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16)
            };

            dgvCart = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                Font = new Font("Segoe UI", 10.5F),
                ColumnHeadersHeight = 38,
                RowTemplate = { Height = 36 }
            };
            dgvCart.EnableHeadersVisualStyles = false;
            dgvCart.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(30, 41, 59);
            dgvCart.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            dgvCart.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 10F, FontStyle.Bold);

            dgvCart.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colBarcode",
                HeaderText = "Código",
                ReadOnly = true,
                FillWeight = 16
            });
            dgvCart.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colName",
                HeaderText = "Producto",
                ReadOnly = true,
                FillWeight = 38
            });
            dgvCart.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colStock",
                HeaderText = "Stock Disp.",
                ReadOnly = true,
                FillWeight = 11
            });
            dgvCart.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colQty",
                HeaderText = "Cantidad (Editable)",
                ReadOnly = false,
                FillWeight = 13
            });
            dgvCart.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colPrice",
                HeaderText = "Precio Unit.",
                ReadOnly = true,
                FillWeight = 12
            });
            dgvCart.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colSubtotal",
                HeaderText = "Subtotal",
                ReadOnly = true,
                FillWeight = 13
            });
            dgvCart.Columns.Add(new DataGridViewButtonColumn
            {
                Name = "colRemove",
                HeaderText = "Quitar",
                Text = "✕",
                UseColumnTextForButtonValue = true,
                FillWeight = 8
            });

            dgvCart.CellEndEdit += DgvCart_CellEndEdit;
            dgvCart.CellContentClick += DgvCart_CellContentClick;
            dgvCart.KeyDown += DgvCart_KeyDown;

            pnlGridWrap.Controls.Add(dgvCart);

            Controls.Add(pnlGridWrap);
            Controls.Add(pnlBottom);
            Controls.Add(pnlSearch);
            Controls.Add(pnlTop);

            _syncTimer = new System.Windows.Forms.Timer { Interval = 15000 };
            _syncTimer.Tick += (_, _) => SyncCartStock(manual: false);
            _syncTimer.Start();

            Shown += (_, _) => txtSearch.Focus();
            FormClosed += (_, _) => _syncTimer?.Stop();
        }

        private static Button CreateTopButton(string text, Color backColor)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                Height = 34,
                Margin = new Padding(8, 0, 0, 0),
                Padding = new Padding(10, 0, 10, 0),
                BackColor = backColor,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private void PosMainForm_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F2)
            {
                txtSearch.Focus();
                txtSearch.SelectAll();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F4)
            {
                OpenCheckout();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F5)
            {
                SyncCartStock(manual: true);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F8)
            {
                BtnCloseRegister_Click(null, EventArgs.Empty);
                e.Handled = true;
            }
        }

        private void TxtSearch_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                SearchAndAddProduct();
            }
        }

        private void SearchAndAddProduct()
        {
            var query = txtSearch.Text.Trim();
            if (string.IsNullOrEmpty(query)) return;

            try
            {
                Product? selected = _productService.FindByBarcode(query, _branch);

                if (selected == null)
                {
                    var matches = _productService.SearchProducts(query, _branch);
                    if (matches.Count == 0)
                    {
                        MessageBox.Show("No se encontraron productos con ese código o nombre en esta sucursal.",
                            "Producto no encontrado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        txtSearch.SelectAll();
                        return;
                    }

                    selected = matches.Count == 1
                        ? matches[0]
                        : ProductPickerDialog.Pick(matches, "Seleccionar Producto", query);
                }

                if (selected == null) return;

                AddProductToCart(selected);
                txtSearch.Clear();
                txtSearch.Focus();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error buscando producto: {ex.Message}", "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void AddProductToCart(Product product)
        {
            if (product.Stock <= 0)
            {
                MessageBox.Show($"El producto \"{product.Name}\" no tiene stock disponible en {_branch}.",
                    "Sin Stock", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var existing = _cart.FirstOrDefault(x => x.ProductId == product.Id);
            if (existing != null)
            {
                existing.AvailableStock = product.Stock;
                existing.UnitPrice = product.Price;
                existing.TaxPercent = product.TaxPercent;

                if (existing.Quantity + 1 > existing.AvailableStock)
                {
                    MessageBox.Show($"Stock máximo alcanzado para \"{product.Name}\" ({existing.AvailableStock} disponibles).",
                        "Stock Insuficiente", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    RefreshCartGrid();
                    return;
                }

                existing.Quantity += 1;
            }
            else
            {
                _cart.Add(new PosCartItem
                {
                    ProductId = product.Id,
                    Barcode = product.Barcode ?? string.Empty,
                    ProductName = product.Name,
                    AvailableStock = product.Stock,
                    Quantity = 1,
                    UnitPrice = product.Price,
                    TaxPercent = product.TaxPercent
                });
            }

            RefreshCartGrid();
        }

        private void DgvCart_CellEndEdit(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _cart.Count) return;
            if (dgvCart.Columns[e.ColumnIndex].Name != "colQty") return;

            var item = _cart[e.RowIndex];
            var raw = dgvCart.Rows[e.RowIndex].Cells["colQty"].Value?.ToString()?.Trim();

            if (!int.TryParse(raw, out var newQty) || newQty <= 0)
            {
                MessageBox.Show("La cantidad debe ser un número entero mayor a 0.",
                    "Cantidad Inválida", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                RefreshCartGrid();
                return;
            }

            // Sincronizar stock en vivo antes de aceptar la nueva cantidad
            SyncSingleItemStock(item);

            if (newQty > item.AvailableStock)
            {
                MessageBox.Show($"Stock insuficiente para \"{item.ProductName}\". Disponible en {_branch}: {item.AvailableStock}.",
                    "Stock Insuficiente", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                item.Quantity = Math.Max(1, Math.Min(item.Quantity, item.AvailableStock));
            }
            else
            {
                item.Quantity = newQty;
            }

            RefreshCartGrid();
        }

        private void DgvCart_CellContentClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _cart.Count) return;
            if (dgvCart.Columns[e.ColumnIndex].Name == "colRemove")
            {
                _cart.RemoveAt(e.RowIndex);
                RefreshCartGrid();
            }
        }

        private void DgvCart_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete && dgvCart.CurrentRow != null)
            {
                var idx = dgvCart.CurrentRow.Index;
                if (idx >= 0 && idx < _cart.Count)
                {
                    _cart.RemoveAt(idx);
                    RefreshCartGrid();
                    e.Handled = true;
                }
            }
        }

        private void SyncSingleItemStock(PosCartItem item)
        {
            try
            {
                var matches = _productService.SearchProducts(item.ProductName, _branch);
                var fresh = matches.FirstOrDefault(p => p.Id == item.ProductId);
                if (fresh != null)
                {
                    item.AvailableStock = fresh.Stock;
                    item.UnitPrice = fresh.Price;
                    item.TaxPercent = fresh.TaxPercent;
                }
            }
            catch
            {
                // Ignorar error transitorio de red durante edición
            }
        }

        private void SyncCartStock(bool manual)
        {
            try
            {
                foreach (var item in _cart)
                    SyncSingleItemStock(item);

                if (_cart.Count > 0)
                    RefreshCartGrid();

                lblSyncStatus.Text = $"Sincronizado: {DateTime.Now:HH:mm:ss}";
                lblSyncStatus.ForeColor = Color.FromArgb(22, 163, 74);

                if (manual)
                {
                    MessageBox.Show("Stock sincronizado correctamente con Trastienda.",
                        "Sincronización", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                lblSyncStatus.Text = "Error de sincronización";
                lblSyncStatus.ForeColor = Color.FromArgb(220, 38, 38);
                if (manual)
                {
                    MessageBox.Show($"No se pudo sincronizar el stock: {ex.Message}",
                        "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void RefreshCartGrid()
        {
            dgvCart.Rows.Clear();
            foreach (var item in _cart)
            {
                var rowIdx = dgvCart.Rows.Add(
                    item.Barcode,
                    item.ProductName,
                    item.AvailableStock,
                    item.Quantity,
                    $"C$ {item.UnitPrice:N2}",
                    $"C$ {item.LineTotal:N2}",
                    "✕"
                );
                dgvCart.Rows[rowIdx].Cells["colQty"].Style.BackColor = Color.FromArgb(254, 249, 195);
                dgvCart.Rows[rowIdx].Cells["colQty"].Style.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
            }

            var total = _cart.Sum(x => x.LineTotal);
            var tax = _cart.Sum(x => x.LineTax);
            var subtotal = total - tax;
            var units = _cart.Sum(x => x.Quantity);

            lblItemsCount.Text = $"Artículos: {_cart.Count} ({units} unid.)";
            lblSubtotal.Text = $"Subtotal: C$ {subtotal:N2}";
            lblTax.Text = $"IVA: C$ {tax:N2}";
            lblTotal.Text = $"C$ {total:N2}";

            // Reposicionar labels de totales a la derecha
            lblTotal.Left = btnPay.Left - lblTotal.Width - 28;
            lblSubtotal.Left = lblTotal.Left - 200;
            lblTax.Left = lblTotal.Left - 200;

            btnPay.Enabled = _cart.Count > 0;
        }

        private void OpenCheckout()
        {
            if (_cart.Count == 0)
            {
                MessageBox.Show("Agregue al menos un producto antes de cobrar.",
                    "Carrito Vacío", MessageBoxButtons.OK, MessageBoxIcon.Information);
                txtSearch.Focus();
                return;
            }

            // Sincronizar stock antes de abrir el modal de cobro
            SyncCartStock(manual: false);

            var total = _cart.Sum(x => x.LineTotal);
            using var dlg = new PosCheckoutDialog(total);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            var (success, orderId, message) = _posService.CompleteSale(
                _session.Id,
                _currentUser.Id,
                _currentUser.DisplayName,
                _branch,
                dlg.PaymentMethod,
                dlg.CashApplied,
                dlg.CardApplied,
                _cart);

            if (!success)
            {
                MessageBox.Show(message, "No se pudo completar la venta",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                SyncCartStock(manual: false);
                return;
            }

            var changeMsg = dlg.ChangeAmount > 0
                ? $"\nVuelto a entregar: C$ {dlg.ChangeAmount:N2}"
                : string.Empty;

            _cart.Clear();
            RefreshCartGrid();

            MessageBox.Show($"Venta #{orderId} registrada correctamente.{changeMsg}",
                "Venta Completada", MessageBoxButtons.OK, MessageBoxIcon.Information);

            txtSearch.Focus();
        }

        private void BtnCloseRegister_Click(object? sender, EventArgs e)
        {
            if (_cart.Count > 0)
            {
                var confirm = MessageBox.Show(
                    "Hay productos pendientes en el carrito. ¿Desea continuar con el cierre de caja?",
                    "Carrito con Productos", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (confirm != DialogResult.Yes) return;
            }

            // Requiere credenciales de admin o superadmin sin mostrar montos de caja
            using var auth = new AdminAuthorizationDialog(requireSuperAdmin: false);
            if (auth.ShowDialog(this) != DialogResult.OK || auth.AuthorizedAdmin == null)
                return;

            var (success, message) = _posService.SendSessionToPendingClose(_session.Id, auth.AuthorizedAdmin);
            if (!success)
            {
                MessageBox.Show(message, "Error al cerrar caja",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            MessageBox.Show(
                "Caja enviada a Trastienda en estado \"POR CERRAR\".\n\nEl administrador deberá ingresar el efectivo contado en Trastienda para finalizar el cierre.",
                "Caja Enviada a Trastienda", MessageBoxButtons.OK, MessageBoxIcon.Information);

            DialogResult = DialogResult.Retry;
            Close();
        }

        private void BtnReassignBranch_Click(object? sender, EventArgs e)
        {
            if (_cart.Count > 0)
            {
                MessageBox.Show("Vacíe o complete la venta actual antes de cambiar de sucursal.",
                    "Operación Pendiente", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using var auth = new AdminAuthorizationDialog(requireSuperAdmin: true);
            if (auth.ShowDialog(this) != DialogResult.OK || auth.AuthorizedAdmin == null)
                return;

            using var setup = new PosSetupDialog(reassignMode: true);
            if (setup.ShowDialog(this) != DialogResult.OK)
                return;

            _branch = AppConfig.Current.BranchName;
            MessageBox.Show(
                $"Sucursal reasignada a \"{_branch}\". Se reiniciará la sesión del POS para aplicar la sucursal.",
                "Sucursal Actualizada", MessageBoxButtons.OK, MessageBoxIcon.Information);

            DialogResult = DialogResult.Retry;
            Close();
        }
    }
}
