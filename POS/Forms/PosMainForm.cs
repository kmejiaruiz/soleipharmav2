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
        private readonly PosOfflineService _offlineService = new();
        private readonly ProductService _productService = new();
        private readonly List<PosCartItem> _cart = new();
        private bool _isOfflineMode = false;

        private Label lblBranchBadge = null!;
        private Label lblCashLockBadge = null!;
        private Label lblUser = null!;
        private Label lblSession = null!;
        private Label lblSyncStatus = null!;
        private Label lblClock = null!;
        private TextBox txtSearch = null!;
        private DataGridView dgvCart = null!;
        private Label lblItemsVal = null!;
        private Label lblUnitsVal = null!;
        private Label lblSubtotalVal = null!;
        private Label lblDiscountVal = null!;
        private Label lblTaxVal = null!;
        private Label lblTotalVal = null!;
        private Button btnPay = null!;
        private Button btnClearCart = null!;
        private Button btnSuspended = null!;
        private Button btnDiscount = null!;
        private Button btnDbToggle = null!;
        private Panel pnlReturnBanner = null!;
        private Label lblReturnBanner = null!;
        private Panel pnlCashBlockedBanner = null!;
        private Label lblCashBlockedBanner = null!;
        private Button btnSearch = null!;
        private long? _activeReturnOrderId = null;
        private User? _returnAuthorizedAdmin = null;
        private long? _discountAuthorizedBy = null;
        private bool _isCashLimitLocked = false;
        private bool _allowCloseWithItems = false;
        private System.Windows.Forms.Timer _syncTimer = null!;
        private System.Windows.Forms.Timer _clockTimer = null!;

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
                : AppConfig.Current.BusinessName.Trim();
            var cur = DbConfig.CurrencySymbol;

            Text = $"{bizName} — Punto de Venta (POS) | Sucursal: {_branch}";
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
            WindowState = FormWindowState.Maximized;
            MinimumSize = new Size(960, 620);
            BackColor = Color.FromArgb(241, 245, 249);
            Font = new Font("Segoe UI", 10F);
            KeyPreview = true;
            KeyDown += PosMainForm_KeyDown;
            FormClosing += PosMainForm_FormClosing;
            Load += (_, _) =>
            {
                var area = Screen.FromControl(this).WorkingArea;
                MaximizedBounds = area;
                Bounds = area;
                WindowState = FormWindowState.Maximized;
                TrySyncCacheAndOfflineOrdersOnStartup();
                RefreshCashLimitStatus();
            };

            // ── 1. HEADER SUPERIOR RESPONSIVO (2 FILAS) ──────────────────────
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.FromArgb(15, 23, 42)
            };

            var tlpHeaderRow1 = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(16, 10, 16, 8)
            };
            tlpHeaderRow1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpHeaderRow1.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tlpHeaderRow1.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var flpLeftBrand = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                BackColor = Color.Transparent,
                Margin = new Padding(0)
            };

            var lblBrand = new Label
            {
                Text = $"{bizName} POS",
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Margin = new Padding(0, 4, 12, 2)
            };

            lblBranchBadge = new Label
            {
                Text = $"SUCURSAL: {_branch.ToUpper()}",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(125, 211, 252),
                BackColor = Color.FromArgb(30, 41, 59),
                AutoSize = true,
                Padding = new Padding(10, 5, 10, 5),
                Margin = new Padding(0, 4, 14, 2)
            };

            var tlpUserInfo = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 1, 0, 0)
            };
            lblUser = new Label
            {
                Text = $"Cajero: {_currentUser.DisplayName} ({_currentUser.Username})",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(241, 245, 249),
                AutoSize = true,
                Margin = new Padding(0)
            };
            lblSession = new Label
            {
                Text = $"Caja #CS-{_session.Id:D4}  •  Apertura: {_session.OpenedAt:dd/MM/yyyy HH:mm}",
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(148, 163, 184),
                AutoSize = true,
                Margin = new Padding(0)
            };
            tlpUserInfo.Controls.Add(lblUser, 0, 0);
            tlpUserInfo.Controls.Add(lblSession, 0, 1);

            flpLeftBrand.Controls.AddRange(new Control[] { lblBrand, lblBranchBadge, tlpUserInfo });

            lblCashLockBadge = new Label
            {
                Text = "🔓 Caja Normal",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                BackColor = Color.FromArgb(22, 163, 74),
                ForeColor = Color.White,
                AutoSize = true,
                Padding = new Padding(10, 6, 10, 6),
                Margin = new Padding(12, 3, 0, 2),
                Visible = true
            };
            flpLeftBrand.Controls.Add(lblCashLockBadge);

            var flpCriticalActions = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Anchor = AnchorStyles.Right,
                Margin = new Padding(8, 2, 0, 0)
            };

            var btnCloseRegister = CreateTopButton("Cerrar Caja (F8)", Color.FromArgb(217, 119, 6));
            btnCloseRegister.Click += BtnCloseRegister_Click;

            var btnExit = CreateTopButton("Salir", Color.FromArgb(185, 28, 28));
            btnExit.Click += (_, _) => Close();

            flpCriticalActions.Controls.AddRange(new Control[] { btnCloseRegister, btnExit });

            tlpHeaderRow1.Controls.Add(flpLeftBrand, 0, 0);
            tlpHeaderRow1.Controls.Add(flpCriticalActions, 1, 0);

            var flpToolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                BackColor = Color.FromArgb(30, 41, 59),
                Padding = new Padding(12, 6, 12, 6)
            };

            var btnPriceCheck = CreateTopButton("Precios (F3)", Color.FromArgb(79, 70, 229));
            btnPriceCheck.Click += (_, _) => OpenPriceChecker();

            btnSuspended = CreateTopButton("Espera (F6)", Color.FromArgb(109, 40, 217));
            btnSuspended.Click += (_, _) => HandleSuspendedSaleAction();

            btnDiscount = CreateTopButton("Descuento (F7)", Color.FromArgb(13, 148, 136));
            btnDiscount.Click += (_, _) => OpenDiscountModal();

            var btnHistory = CreateTopButton("Facturas / Reimprimir", Color.FromArgb(14, 116, 144));
            btnHistory.Click += (_, _) => OpenSalesHistory();

            var btnSync = CreateTopButton("Sincronizar Stock (F5)", Color.FromArgb(37, 99, 235));
            btnSync.Click += (_, _) => SyncCartStock(manual: true);

            var btnWithdraw = CreateTopButton("Retiro Caja (F9)", Color.FromArgb(190, 24, 93));
            btnWithdraw.Click += (_, _) => ExecutePosWithdrawal();

            var btnUpdate = CreateTopButton("Actualizar", Color.FromArgb(51, 65, 85));
            btnUpdate.Click += async (_, _) => await CheckPosUpdateManualAsync();

            var btnReassignBranch = CreateTopButton("Cambiar Sucursal", Color.FromArgb(71, 85, 105));
            btnReassignBranch.Click += BtnReassignBranch_Click;

            btnDbToggle = CreateTopButton("Desconectar BD", Color.FromArgb(100, 116, 139));
            btnDbToggle.Click += BtnDbToggle_Click;

            bool isSuperAdminUser = _currentUser.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;
            var btnCashLimit = CreateTopButton("Límite Efectivo", Color.FromArgb(180, 83, 9));
            btnCashLimit.Visible = isSuperAdminUser;
            btnCashLimit.Click += (_, _) => OpenCashLimitConfigModal();

            var btnAdminMode = CreateTopButton("Modo Admin", Color.FromArgb(30, 64, 175));
            btnAdminMode.Click += (_, _) => OpenAdminMode();

            flpToolbar.Controls.AddRange(new Control[]
            {
                btnPriceCheck, btnSuspended, btnDiscount, btnHistory,
                btnSync, btnWithdraw, btnUpdate, btnReassignBranch, btnDbToggle, btnCashLimit, btnAdminMode
            });

            pnlTop.Controls.Add(flpToolbar);
            pnlTop.Controls.Add(tlpHeaderRow1);

            // ── 2. FOOTER INFERIOR ───────────────────────────────────────────
            var pnlStatus = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 30,
                BackColor = Color.FromArgb(226, 232, 240),
                Padding = new Padding(18, 0, 18, 0)
            };
            pnlStatus.Paint += (_, e) =>
            {
                using var pen = new Pen(Color.FromArgb(203, 213, 225));
                e.Graphics.DrawLine(pen, 0, 0, pnlStatus.Width, 0);
            };

            lblSyncStatus = new Label
            {
                Text = "● Stock sincronizado con Trastienda",
                Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(21, 128, 61),
                Dock = DockStyle.Left,
                AutoSize = true,
                Padding = new Padding(0, 6, 0, 0)
            };

            lblClock = new Label
            {
                Text = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"),
                Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105),
                Dock = DockStyle.Right,
                AutoSize = true,
                Padding = new Padding(0, 6, 0, 0)
            };

            pnlStatus.Controls.Add(lblSyncStatus);
            pnlStatus.Controls.Add(lblClock);

            // ── 3. CUERPO PRINCIPAL (2 COLUMNAS RESPONSIVAS: CARRITO + RESUMEN) ─
            var tlpBody = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(14, 12, 14, 12),
                BackColor = Color.FromArgb(241, 245, 249)
            };
            tlpBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 72F));
            tlpBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28F));
            tlpBody.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            // ── COLUMNA IZQUIERDA: BÚSQUEDA + CARRITO ────────────────────────
            var pnlLeftCol = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 0, 14, 0)
            };

            // Tarjeta de búsqueda
            var pnlSearchCard = new Panel
            {
                Dock = DockStyle.Top,
                Height = 96,
                BackColor = Color.White,
                Padding = new Padding(16, 12, 16, 12)
            };
            pnlSearchCard.Paint += DrawCardBorder;

            var tlpSearch = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 2
            };
            tlpSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165F));
            tlpSearch.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145F));
            tlpSearch.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
            tlpSearch.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));

            var lblSearchTitle = new Label
            {
                Text = "BUSCAR PRODUCTO, ESCANEAR CÓDIGO (F2) O VER INVENTARIO (F1)",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            tlpSearch.SetColumnSpan(lblSearchTitle, 3);

            txtSearch = new TextBox
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Height = 36,
                Font = new Font("Segoe UI", 12F),
                Margin = new Padding(0, 6, 10, 6),
                PlaceholderText = "Escanear código o escribir nombre del producto y presionar Enter..."
            };
            txtSearch.KeyDown += TxtSearch_KeyDown;

            btnSearch = new Button
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Text = "Buscar (Enter)",
                Height = 38,
                Margin = new Padding(0, 5, 8, 5),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSearch.FlatAppearance.BorderSize = 0;
            btnSearch.Click += (_, _) => SearchAndAddProduct();

            btnClearCart = new Button
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Text = "Cancelar Doc.",
                Height = 38,
                Margin = new Padding(0, 5, 0, 5),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(71, 85, 105),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnClearCart.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnClearCart.Click += (_, _) =>
            {
                if (_cart.Count == 0) return;
                using var auth = new AdminAuthorizationDialog(
                    requireSuperAdmin: false,
                    customTitle: "Cancelar Documento",
                    customSubtitle: "Ingrese credenciales para cancelar el documento actual.",
                    customUserLabel: "Usuario o Correo:",
                    customButtonText: "✔ Confirmar",
                    customAuthenticator: _isOfflineMode ? _offlineService.AuthenticateOffline : null);
                if (auth.ShowDialog(this) != DialogResult.OK || auth.AuthorizedAdmin == null)
                    return;

                _cart.Clear();
                _activeReturnOrderId = null;
                _returnAuthorizedAdmin = null;
                _discountAuthorizedBy = null;
                RefreshCartGrid();
                txtSearch.Focus();
            };

            tlpSearch.Controls.Add(lblSearchTitle, 0, 0);
            tlpSearch.Controls.Add(txtSearch, 0, 1);
            tlpSearch.Controls.Add(btnSearch, 1, 1);
            tlpSearch.Controls.Add(btnClearCart, 2, 1);
            pnlSearchCard.Controls.Add(tlpSearch);

            // Espaciador entre búsqueda y tabla
            var pnlSpacer = new Panel { Dock = DockStyle.Top, Height = 12, BackColor = Color.Transparent };

            // Banner de Modo Devolución (oculto normalmente)
            pnlReturnBanner = new Panel
            {
                Dock = DockStyle.Top,
                Height = 40,
                BackColor = Color.FromArgb(254, 243, 199),
                Visible = false,
                Padding = new Padding(14, 0, 14, 0)
            };
            lblReturnBanner = new Label
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(146, 64, 14),
                TextAlign = ContentAlignment.MiddleLeft
            };
            pnlReturnBanner.Controls.Add(lblReturnBanner);

            // Banner de Bloqueo por Exceso de Efectivo (oculto normalmente)
            pnlCashBlockedBanner = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.FromArgb(254, 226, 226),
                Visible = false,
                Padding = new Padding(14, 0, 14, 0)
            };
            lblCashBlockedBanner = new Label
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(185, 28, 28),
                TextAlign = ContentAlignment.MiddleLeft,
                Text = "🔒 CAJA BLOQUEADA POR EXCESO DE EFECTIVO — Realice un retiro de caja (F9) para continuar."
            };
            pnlCashBlockedBanner.Controls.Add(lblCashBlockedBanner);

            // Tarjeta del Grid
            var pnlGridCard = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(1)
            };
            pnlGridCard.Paint += DrawCardBorder;

            dgvCart = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(226, 232, 240),
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                Font = new Font("Segoe UI", 10F),
                ColumnHeadersHeight = 40,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                RowTemplate = { Height = 42 }
            };
            dgvCart.EnableHeadersVisualStyles = false;
            dgvCart.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dgvCart.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(30, 41, 59);
            dgvCart.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            dgvCart.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            dgvCart.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
            dgvCart.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            dgvCart.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            dgvCart.DefaultCellStyle.SelectionForeColor = Color.FromArgb(15, 23, 42);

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
                FillWeight = 36
            });
            dgvCart.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colStock",
                HeaderText = "Stock",
                ReadOnly = true,
                FillWeight = 10,
                DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter }
            });
            dgvCart.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colQty",
                HeaderText = "Cant.",
                ReadOnly = false,
                FillWeight = 11,
                DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter }
            });
            dgvCart.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colPrice",
                HeaderText = "Precio Unit.",
                ReadOnly = true,
                FillWeight = 12,
                DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight }
            });
            dgvCart.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colDisc",
                HeaderText = "Desc.%",
                ReadOnly = true,
                FillWeight = 9,
                DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter }
            });
            dgvCart.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colSubtotal",
                HeaderText = "Subtotal",
                ReadOnly = true,
                FillWeight = 13,
                DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 10F, FontStyle.Bold) }
            });
            dgvCart.Columns.Add(new DataGridViewButtonColumn
            {
                Name = "colRemove",
                HeaderText = "",
                Text = "✕",
                UseColumnTextForButtonValue = true,
                FillWeight = 6,
                FlatStyle = FlatStyle.Flat
            });

            dgvCart.CellEndEdit += DgvCart_CellEndEdit;
            dgvCart.CellContentClick += DgvCart_CellContentClick;
            dgvCart.KeyDown += DgvCart_KeyDown;

            pnlGridCard.Controls.Add(dgvCart);
            pnlLeftCol.Controls.Add(pnlGridCard);
            pnlLeftCol.Controls.Add(pnlReturnBanner);
            pnlLeftCol.Controls.Add(pnlCashBlockedBanner);
            pnlLeftCol.Controls.Add(pnlSpacer);
            pnlLeftCol.Controls.Add(pnlSearchCard);

            // ── COLUMNA DERECHA: PANEL DE RESUMEN Y COBRO ────────────────────
            var pnlRightCard = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(16),
                AutoScroll = true
            };
            pnlRightCard.Paint += DrawCardBorder;

            var lblSummaryHeader = new Label
            {
                Text = "RESUMEN DE VENTA",
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(0, 0, 0, 8)
            };

            var pnlDividerTop = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(226, 232, 240) };

            var tlpBreakdown = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 5,
                Padding = new Padding(0, 8, 0, 8)
            };
            tlpBreakdown.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tlpBreakdown.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            for (int r = 0; r < 5; r++)
                tlpBreakdown.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            lblItemsVal = AddSummaryRow(tlpBreakdown, 0, "Líneas:", "0");
            lblUnitsVal = AddSummaryRow(tlpBreakdown, 1, "Unidades:", "0");
            lblSubtotalVal = AddSummaryRow(tlpBreakdown, 2, "Subtotal:", $"{cur} 0.00");
            lblDiscountVal = AddSummaryRow(tlpBreakdown, 3, "Descuento:", $"-{cur} 0.00");
            lblDiscountVal.ForeColor = Color.FromArgb(220, 38, 38);
            lblTaxVal = AddSummaryRow(tlpBreakdown, 4, "IVA:", $"{cur} 0.00");

            // Caja destacada de TOTAL
            var pnlTotalBox = new Panel
            {
                Dock = DockStyle.Top,
                Height = 96,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(14, 10, 14, 10)
            };
            var lblTotalTitle = new Label
            {
                Text = "TOTAL A PAGAR",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(148, 163, 184),
                Dock = DockStyle.Top,
                Height = 20
            };
            lblTotalVal = new Label
            {
                Text = $"{cur} 0.00",
                Font = new Font("Segoe UI", 24F, FontStyle.Bold),
                ForeColor = Color.FromArgb(52, 211, 153),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };
            pnlTotalBox.Controls.Add(lblTotalVal);
            pnlTotalBox.Controls.Add(lblTotalTitle);

            var pnlBtnSpacer = new Panel { Dock = DockStyle.Top, Height = 12 };

            btnPay = new Button
            {
                Text = "COBRAR VENTA (F4)",
                Dock = DockStyle.Top,
                Height = 58,
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnPay.FlatAppearance.BorderSize = 0;
            btnPay.Click += (_, _) => OpenCheckout();

            var pnlShortcutsSpacer = new Panel { Dock = DockStyle.Top, Height = 12 };

            var pnlShortcuts = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(12, 10, 12, 10)
            };
            pnlShortcuts.Paint += DrawCardBorder;

            var lblShortcutsTitle = new Label
            {
                Text = "ATAJOS DE TECLADO",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105),
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(0, 0, 0, 4)
            };
            var lblShortcutsBody = new Label
            {
                Text = "F1      Ver todo el inventario\n" +
                       "F2      Buscar / Escanear producto\n" +
                       "F3      Verificador de precios\n" +
                       "F4      Cobrar / Procesar\n" +
                       "F5      Sincronizar stock\n" +
                       "F6      Venta en espera / Reanudar\n" +
                       "F7      Aplicar descuento\n" +
                       "F8      Cerrar caja (envía a Trastienda)\n" +
                       "F9      Retiro parcial de caja",
                Font = new Font("Segoe UI", 8.3F),
                ForeColor = Color.FromArgb(100, 116, 139),
                Dock = DockStyle.Top,
                AutoSize = true
            };
            pnlShortcuts.Controls.Add(lblShortcutsBody);
            pnlShortcuts.Controls.Add(lblShortcutsTitle);

            pnlRightCard.Controls.Add(pnlShortcuts);
            pnlRightCard.Controls.Add(pnlShortcutsSpacer);
            pnlRightCard.Controls.Add(btnPay);
            pnlRightCard.Controls.Add(pnlBtnSpacer);
            pnlRightCard.Controls.Add(pnlTotalBox);
            pnlRightCard.Controls.Add(tlpBreakdown);
            pnlRightCard.Controls.Add(pnlDividerTop);
            pnlRightCard.Controls.Add(lblSummaryHeader);

            tlpBody.Controls.Add(pnlLeftCol, 0, 0);
            tlpBody.Controls.Add(pnlRightCard, 1, 0);

            Controls.Add(tlpBody);
            Controls.Add(pnlStatus);
            Controls.Add(pnlTop);

            _syncTimer = new System.Windows.Forms.Timer { Interval = 15000 };
            _syncTimer.Tick += (_, _) => SyncCartStock(manual: false);
            _syncTimer.Start();

            _clockTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _clockTimer.Tick += (_, _) => lblClock.Text = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");
            _clockTimer.Start();

            Shown += (_, _) => txtSearch.Focus();
            FormClosed += (_, _) =>
            {
                _syncTimer?.Stop();
                _syncTimer?.Dispose();
                _clockTimer?.Stop();
                _clockTimer?.Dispose();
            };
        }

        private static void DrawCardBorder(object? sender, PaintEventArgs e)
        {
            if (sender is not Control c) return;
            using var pen = new Pen(Color.FromArgb(203, 213, 225));
            e.Graphics.DrawRectangle(pen, 0, 0, c.Width - 1, c.Height - 1);
        }

        private static Label AddSummaryRow(TableLayoutPanel tlp, int row, string caption, string initialVal)
        {
            var lblCap = new Label
            {
                Text = caption,
                Font = new Font("Segoe UI", 9.8F),
                ForeColor = Color.FromArgb(100, 116, 139),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            var lblVal = new Label
            {
                Text = initialVal,
                Font = new Font("Segoe UI", 10.2F, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };
            tlp.Controls.Add(lblCap, 0, row);
            tlp.Controls.Add(lblVal, 1, row);
            return lblVal;
        }

        private static Button CreateTopButton(string text, Color backColor)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                Height = 34,
                Margin = new Padding(8, 0, 0, 0),
                Padding = new Padding(12, 0, 12, 0),
                BackColor = backColor,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private void PosMainForm_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F1)
            {
                OpenInventoryCatalogModal();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F2)
            {
                txtSearch.Focus();
                txtSearch.SelectAll();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F3)
            {
                OpenPriceChecker();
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
            else if (e.KeyCode == Keys.F6)
            {
                HandleSuspendedSaleAction();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F7)
            {
                OpenDiscountModal();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F8)
            {
                BtnCloseRegister_Click(null, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F9)
            {
                ExecutePosWithdrawal();
                e.Handled = true;
            }
        }

        private async System.Threading.Tasks.Task CheckPosUpdateManualAsync()
        {
            try
            {
                var updSvc = new UpdateService();
                var res = await updSvc.CheckForUpdatesAsync(AppConfig.Current.PosUpdateSourceUrl);
                if (!string.IsNullOrEmpty(res.ErrorMessage))
                {
                    MessageBox.Show(res.ErrorMessage, "Actualización POS", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (!res.UpdateAvailable)
                {
                    MessageBox.Show($"El POS está actualizado en la última versión (v{res.CurrentVersion}).",
                        "Actualización POS", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                if (_cart.Count > 0)
                {
                    MessageBox.Show("Hay una nueva versión disponible, pero debe finalizar o cancelar la venta actual antes de actualizar.",
                        "Actualización Disponible", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                using var dlg = new UpdateDialog(res);
                dlg.ShowDialog(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al buscar actualizaciones: {ex.Message}", "Actualización POS", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void HandleSuspendedSaleAction()
        {
            if (_activeReturnOrderId.HasValue)
            {
                MessageBox.Show("No puede suspender un comprobante de devolución.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_cart.Count > 0)
            {
                string note = PromptReferenceNote();
                if (note == "\0CANCEL") return;

                var (ok, _, msg) = _posService.SuspendSale(_session.Id, _currentUser.Id, _currentUser.DisplayName, _branch, note, _cart);
                if (!ok)
                {
                    MessageBox.Show(msg, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                _cart.Clear();
                _discountAuthorizedBy = null;
                RefreshCartGrid();
                MessageBox.Show(msg, "Venta en Espera", MessageBoxButtons.OK, MessageBoxIcon.Information);
                txtSearch.Focus();
                return;
            }

            using var dlg = new PosSuspendedSalesDialog(_branch);
            if (dlg.ShowDialog(this) != DialogResult.OK || dlg.ResumedSale == null)
            {
                RefreshSuspendedButtonBadge();
                return;
            }

            _cart.Clear();
            _cart.AddRange(dlg.ResumedSale.Items);
            _discountAuthorizedBy = null;
            SyncCartStock(manual: false);
            RefreshCartGrid();
            txtSearch.Focus();
        }

        private static string PromptReferenceNote()
        {
            using var f = new Form
            {
                Text = "Poner Venta en Espera (F6)",
                ClientSize = new Size(380, 155),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };
            var lbl = new Label { Text = "Referencia o nombre del cliente (opcional):", Location = new Point(16, 16), AutoSize = true };
            var tb = new TextBox { Location = new Point(16, 42), Width = 348, PlaceholderText = "Ej: Cliente mostrador 1" };
            var btnCancel = new Button { Text = "Cancelar", Location = new Point(16, 94), Size = new Size(110, 38), DialogResult = DialogResult.Cancel };
            var btnOk = new Button
            {
                Text = "✔ Suspender Venta",
                Location = new Point(138, 94),
                Size = new Size(226, 38),
                BackColor = Color.FromArgb(109, 40, 217),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.OK
            };
            btnOk.FlatAppearance.BorderSize = 0;
            f.Controls.AddRange(new Control[] { lbl, tb, btnCancel, btnOk });
            f.AcceptButton = btnOk;
            f.CancelButton = btnCancel;
            return f.ShowDialog() == DialogResult.OK ? tb.Text.Trim() : "\0CANCEL";
        }

        private void OpenDiscountModal()
        {
            if (_cart.Count == 0 || _activeReturnOrderId.HasValue)
            {
                MessageBox.Show("Agregue productos a una venta normal para aplicar descuentos.",
                    "Sin Productos", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int selIdx = dgvCart.CurrentRow != null ? dgvCart.CurrentRow.Index : -1;
            PosCartItem? selItem = (selIdx >= 0 && selIdx < _cart.Count) ? _cart[selIdx] : null;
            decimal grossTotal = _cart.Sum(x => x.GrossLineTotal);

            using var dlg = new PosDiscountDialog(selItem?.ProductName, selItem?.GrossLineTotal ?? 0m, grossTotal);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            using var auth = new AdminAuthorizationDialog(
                requireSuperAdmin: false,
                customTitle: "Autorizar Descuento",
                customSubtitle: $"Aplicar {dlg.DiscountPercent:0.##}% de descuento. Ingrese credenciales.",
                customUserLabel: "Usuario o Correo:",
                customButtonText: "✔ Autorizar",
                customAuthenticator: _isOfflineMode ? _offlineService.AuthenticateOffline : null);
            if (auth.ShowDialog(this) != DialogResult.OK || auth.AuthorizedAdmin == null)
                return;

            _discountAuthorizedBy = auth.AuthorizedAdmin.Id;

            if (dlg.ApplyToAllItems)
            {
                foreach (var it in _cart)
                    it.DiscountPercent = dlg.DiscountPercent;
            }
            else if (selItem != null)
            {
                selItem.DiscountPercent = dlg.DiscountPercent;
            }

            RefreshCartGrid();
            txtSearch.Focus();
        }

        private void OpenPriceChecker()
        {
            using var dlg = new PosPriceCheckerDialog(_branch);
            dlg.ShowDialog(this);
            txtSearch.Focus();
        }

        private void ExecutePosWithdrawal()
        {
            if (_isOfflineMode)
            {
                MessageBox.Show("Debe reconectar la base de datos antes de registrar un retiro de caja.",
                    "Modo Offline", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using var auth = new AdminAuthorizationDialog(
                requireSuperAdmin: false,
                customTitle: "Retiro de Efectivo POS",
                customSubtitle: "Ingrese credenciales para autorizar el retiro parcial de caja.",
                customUserLabel: "Usuario o Correo:",
                customButtonText: "✔ Continuar");
            if (auth.ShowDialog(this) != DialogResult.OK || auth.AuthorizedAdmin == null)
                return;

            using var dlg = new CashWithdrawalDialog(_session, hideSystemExpected: true);
            if (dlg.ShowDialog(this) != DialogResult.OK)
                return;

            var cashSvc = new CashService();
            var res = cashSvc.RegisterWithdrawal(
                _session.Id,
                auth.AuthorizedAdmin.Id,
                dlg.WithdrawnAmount,
                dlg.SelectedDenominations,
                dlg.ReasonText);

            if (!res.success)
            {
                MessageBox.Show(res.message, "Error en Retiro", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            RefreshCashLimitStatus();
            MessageBox.Show(
                $"Retiro de {DbConfig.CurrencySymbol} {dlg.WithdrawnAmount:N2} registrado correctamente (#RET-{res.withdrawalId:D5}).",
                "Retiro Registrado", MessageBoxButtons.OK, MessageBoxIcon.Information);
            txtSearch.Focus();
        }

        private bool EnsureNotCashLocked()
        {
            if (!_isCashLimitLocked) return true;
            MessageBox.Show(
                "La caja se encuentra bloqueada por exceso de efectivo.\n\nRealice un retiro de caja (F9) para continuar facturando.",
                "Caja Bloqueada por Exceso de Efectivo",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return false;
        }

        private void OpenInventoryCatalogModal()
        {
            if (!EnsureNotCashLocked()) return;
            try
            {
                var allProducts = _isOfflineMode
                    ? _offlineService.SearchCachedProducts("%%%%%", _branch)
                    : _posService.SearchPosProducts("%%%%%", _branch);
                if (allProducts.Count == 0)
                {
                    MessageBox.Show($"No hay productos cargados en el inventario de {_branch}.",
                        "Inventario Vacío", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                var initialFilter = txtSearch.Text.Trim();
                var selected = ProductPickerDialog.Pick(
                    allProducts,
                    $"Inventario — Sucursal: {_branch}",
                    initialFilter);

                if (selected == null) return;

                AddProductToCart(selected);
                txtSearch.Clear();
                txtSearch.Focus();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar el inventario: {ex.Message}",
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
            if (!EnsureNotCashLocked()) return;
            var query = txtSearch.Text.Trim();
            if (string.IsNullOrEmpty(query)) return;

            try
            {
                Product? selected = _isOfflineMode
                    ? _offlineService.FindCachedByBarcode(query, _branch)
                    : _posService.FindPosProductByBarcode(query, _branch);

                if (selected == null)
                {
                    var matches = _isOfflineMode
                        ? _offlineService.SearchCachedProducts(query, _branch)
                        : _posService.SearchPosProducts(query, _branch);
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
            int alreadyInCart = existing?.Quantity ?? 0;
            int remaining = product.Stock - alreadyInCart;

            if (remaining <= 0)
            {
                MessageBox.Show($"Stock máximo alcanzado para \"{product.Name}\" ({product.Stock} disponibles).",
                    "Stock Insuficiente", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                RefreshCartGrid();
                return;
            }

            using var qtyDlg = new PosQuantityDialog(product, remaining);
            if (qtyDlg.ShowDialog(this) != DialogResult.OK)
                return;

            int qtyToAdd = qtyDlg.SelectedQuantity;

            if (existing != null)
            {
                existing.AvailableStock = product.Stock;
                existing.UnitPrice = product.Price;
                existing.TaxPercent = product.TaxPercent;
                existing.Quantity += qtyToAdd;
            }
            else
            {
                _cart.Add(new PosCartItem
                {
                    ProductId = product.Id,
                    Barcode = product.Barcode ?? string.Empty,
                    ProductName = product.Name,
                    AvailableStock = product.Stock,
                    Quantity = qtyToAdd,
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

        private void RemoveCartItemAt(int index)
        {
            if (index < 0 || index >= _cart.Count) return;
            var item = _cart[index];

            using var auth = new AdminAuthorizationDialog(
                requireSuperAdmin: false,
                customTitle: "Eliminar Artículo",
                customSubtitle: $"Producto: {item.ProductName}",
                customUserLabel: "Usuario o Correo:",
                customButtonText: "✔ Eliminar",
                customAuthenticator: _isOfflineMode ? _offlineService.AuthenticateOffline : null);
            if (auth.ShowDialog(this) != DialogResult.OK || auth.AuthorizedAdmin == null)
                return;

            _cart.RemoveAt(index);
            RefreshCartGrid();
            txtSearch.Focus();
        }

        private void DgvCart_CellContentClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _cart.Count) return;
            if (dgvCart.Columns[e.ColumnIndex].Name == "colRemove")
            {
                RemoveCartItemAt(e.RowIndex);
            }
        }

        private void DgvCart_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete && dgvCart.CurrentRow != null)
            {
                var idx = dgvCart.CurrentRow.Index;
                if (idx >= 0 && idx < _cart.Count)
                {
                    RemoveCartItemAt(idx);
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
            if (_isOfflineMode)
            {
                UpdateOfflineStatusUi();
                if (manual)
                {
                    MessageBox.Show("El POS se encuentra en modo desconectado (Offline). Use 'Conectar BD' para sincronizar con Trastienda.",
                        "Modo Offline", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return;
            }

            try
            {
                foreach (var item in _cart)
                    SyncSingleItemStock(item);

                _offlineService.RefreshLocalCache(_posService, _branch);

                if (_cart.Count > 0)
                    RefreshCartGrid();

                RefreshCashLimitStatus();

                int pend = _offlineService.GetPendingOrdersCount(_branch);
                lblSyncStatus.Text = pend > 0
                    ? $"● BD Conectada ({DateTime.Now:HH:mm:ss}) | Pendientes sync: {pend}"
                    : $"● Stock sincronizado con Trastienda ({DateTime.Now:HH:mm:ss})";
                lblSyncStatus.ForeColor = Color.FromArgb(21, 128, 61);

                if (manual)
                {
                    if (pend > 0)
                    {
                        var (synced, failed, err) = _offlineService.SyncPendingOrders(_posService, _branch);
                        MessageBox.Show($"Stock sincronizado.\nVentas offline sincronizadas: {synced}" + (failed > 0 ? $"\nFallidas: {failed} ({err})" : ""),
                            "Sincronización", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    else
                    {
                        MessageBox.Show("Stock sincronizado correctamente con Trastienda.",
                            "Sincronización", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                lblSyncStatus.Text = "● Sin conexión a BD (Facturación Offline activa)";
                lblSyncStatus.ForeColor = Color.FromArgb(217, 119, 6);
                if (manual)
                {
                    MessageBox.Show($"No se pudo conectar con la base de datos: {ex.Message}\nPuede seguir facturando en modo offline.",
                        "Sin Conexión", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void TrySyncCacheAndOfflineOrdersOnStartup()
        {
            try
            {
                if (DbConfig.TestConnection(out _))
                {
                    var (synced, _, _) = _offlineService.SyncPendingOrders(_posService, _branch);
                    _offlineService.RefreshLocalCache(_posService, _branch);
                    lblSyncStatus.Text = synced > 0
                        ? $"● BD Conectada ({synced} venta(s) offline sincronizada(s))"
                        : $"● Stock sincronizado con Trastienda ({DateTime.Now:HH:mm:ss})";
                    lblSyncStatus.ForeColor = Color.FromArgb(21, 128, 61);
                }
                else
                {
                    _isOfflineMode = true;
                    UpdateOfflineStatusUi();
                }
            }
            catch
            {
                // Mantener funcionamiento normal si falla caché inicial
            }
        }

        private void UpdateOfflineStatusUi()
        {
            int pend = _offlineService.GetPendingOrdersCount(_branch);
            if (_isOfflineMode)
            {
                btnDbToggle.Text = "Conectar BD";
                btnDbToggle.BackColor = Color.FromArgb(22, 163, 74);
                lblSyncStatus.Text = pend > 0
                    ? $"● BD Desconectada (Offline) • Ventas en cola: {pend}"
                    : "● BD Desconectada (Modo Offline activo)";
                lblSyncStatus.ForeColor = Color.FromArgb(220, 38, 38);
            }
            else
            {
                btnDbToggle.Text = "Desconectar BD";
                btnDbToggle.BackColor = Color.FromArgb(100, 116, 139);
                lblSyncStatus.Text = pend > 0
                    ? $"● BD Conectada ({DateTime.Now:HH:mm:ss}) • Pendientes sync: {pend}"
                    : $"● Stock sincronizado con Trastienda ({DateTime.Now:HH:mm:ss})";
                lblSyncStatus.ForeColor = Color.FromArgb(21, 128, 61);
            }
        }

        private void BtnDbToggle_Click(object? sender, EventArgs e)
        {
            bool goingOnline = _isOfflineMode;
            using var auth = new AdminAuthorizationDialog(
                requireSuperAdmin: false,
                customTitle: goingOnline ? "Conectar Base de Datos" : "Desconectar Base de Datos",
                customSubtitle: goingOnline
                    ? "Ingrese credenciales para reconectar la base de datos y sincronizar ventas."
                    : "Ingrese credenciales para desconectar la base de datos y facturar offline.",
                customUserLabel: "Usuario o Correo:",
                customButtonText: "✔ Confirmar",
                customAuthenticator: _isOfflineMode ? _offlineService.AuthenticateOffline : null);

            if (auth.ShowDialog(this) != DialogResult.OK || auth.AuthorizedAdmin == null)
                return;

            if (!goingOnline)
            {
                try
                {
                    if (DbConfig.TestConnection(out _))
                        _offlineService.RefreshLocalCache(_posService, _branch);
                }
                catch { }

                _isOfflineMode = true;
                UpdateOfflineStatusUi();
                MessageBox.Show(
                    "Base de datos desconectada.\n\nEl POS continuará buscando en el catálogo local y guardando las facturas en cola hasta que vuelva a conectar la BD.",
                    "Modo Offline Activado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (!DbConfig.TestConnection(out string dbErr))
            {
                MessageBox.Show($"No se pudo conectar con la base de datos:\n{dbErr}",
                    "Error de Conexión", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            var (synced, failed, lastErr) = _offlineService.SyncPendingOrders(_posService, _branch);
            try { _offlineService.RefreshLocalCache(_posService, _branch); } catch { }

            _isOfflineMode = false;
            UpdateOfflineStatusUi();

            string syncNote = synced > 0 || failed > 0
                ? $"\n\nVentas offline sincronizadas: {synced}" + (failed > 0 ? $"\nPendientes con error: {failed} ({lastErr})" : "")
                : string.Empty;

            MessageBox.Show($"Base de datos conectada correctamente.{syncNote}",
                "BD Conectada", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void RefreshCartGrid()
        {
            var cur = DbConfig.CurrencySymbol;
            dgvCart.Rows.Clear();
            foreach (var item in _cart)
            {
                var rowIdx = dgvCart.Rows.Add(
                    item.Barcode,
                    item.ProductName,
                    item.AvailableStock,
                    item.Quantity,
                    $"{cur} {item.UnitPrice:N2}",
                    item.DiscountPercent > 0 ? $"{item.DiscountPercent:0.##}%" : "—",
                    $"{cur} {item.LineTotal:N2}",
                    "✕"
                );
                dgvCart.Rows[rowIdx].Cells["colQty"].Style.BackColor = Color.FromArgb(239, 246, 255);
                dgvCart.Rows[rowIdx].Cells["colQty"].Style.ForeColor = Color.FromArgb(30, 58, 138);
                dgvCart.Rows[rowIdx].Cells["colQty"].Style.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
                dgvCart.Rows[rowIdx].Cells["colDisc"].Style.ForeColor = item.DiscountPercent > 0 ? Color.FromArgb(13, 148, 136) : Color.FromArgb(148, 163, 184);
                dgvCart.Rows[rowIdx].Cells["colRemove"].Style.ForeColor = Color.FromArgb(220, 38, 38);
                dgvCart.Rows[rowIdx].Cells["colRemove"].Style.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
            }

            var total = _cart.Sum(x => x.LineTotal);
            var discount = _cart.Sum(x => x.DiscountAmount);
            var tax = _cart.Sum(x => x.LineTax);
            var subtotal = total - tax;
            var units = _cart.Sum(x => x.Quantity);

            lblItemsVal.Text = _cart.Count.ToString();
            lblUnitsVal.Text = units.ToString();
            lblSubtotalVal.Text = $"{cur} {subtotal:N2}";
            lblDiscountVal.Text = $"-{cur} {discount:N2}";
            lblTaxVal.Text = $"{cur} {tax:N2}";
            lblTotalVal.Text = $"{cur} {total:N2}";
            RefreshSuspendedButtonBadge();

            btnPay.Enabled = _cart.Count > 0 && !_isCashLimitLocked;
            if (_activeReturnOrderId.HasValue)
            {
                btnPay.Text = "PROCESAR DEVOLUCIÓN (F4)";
                btnPay.BackColor = (_cart.Count > 0 && !_isCashLimitLocked) ? Color.FromArgb(217, 119, 6) : Color.FromArgb(148, 163, 184);
                pnlReturnBanner.Visible = true;
                lblReturnBanner.Text = $"MODO COMPROBANTE DE DEVOLUCIÓN — Factura #{_activeReturnOrderId.Value} cargada. Presione F4 para confirmar e imprimir 3 vouchers.";
            }
            else
            {
                btnPay.Text = "COBRAR VENTA (F4)";
                btnPay.BackColor = (_cart.Count > 0 && !_isCashLimitLocked) ? Color.FromArgb(16, 185, 129) : Color.FromArgb(148, 163, 184);
                pnlReturnBanner.Visible = false;
            }
            btnClearCart.Enabled = _cart.Count > 0;
            btnDiscount.Enabled = _cart.Count > 0 && !_activeReturnOrderId.HasValue && !_isCashLimitLocked;
        }

        private void OpenAdminMode()
        {
            using var auth = new AdminAuthorizationDialog(
                requireSuperAdmin: false,
                customTitle: "Acceso Administrativo POS",
                customSubtitle: "Ingrese credenciales administrativas para acceder a ajustes y validaciones.",
                customUserLabel: "Usuario o Correo:",
                customButtonText: "✔ Ingresar",
                customAuthenticator: _isOfflineMode ? _offlineService.AuthenticateOffline : null);
            if (auth.ShowDialog(this) != DialogResult.OK || auth.AuthorizedAdmin == null)
                return;

            using var dlg = new PosAdminModeDialog(auth.AuthorizedAdmin, _session, _branch);
            if (dlg.ShowDialog(this) != DialogResult.OK)
                return;

            if (dlg.BranchChanged)
            {
                _branch = AppConfig.Current.BranchName;
                MessageBox.Show(
                    $"Sucursal reasignada a \"{_branch}\". Se reiniciará la sesión del POS para aplicar la sucursal.",
                    "Sucursal Actualizada", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _allowCloseWithItems = true;
                DialogResult = DialogResult.Retry;
                Close();
                return;
            }

            if (dlg.CloseRegisterRequested)
            {
                var (success, message) = _posService.SendSessionToPendingClose(_session.Id, auth.AuthorizedAdmin);
                if (!success)
                {
                    MessageBox.Show(message, "Error al cerrar caja", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                MessageBox.Show(
                    "Caja enviada a Trastienda en estado \"POR CERRAR\".",
                    "Caja Enviada a Trastienda", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _allowCloseWithItems = true;
                DialogResult = DialogResult.Retry;
                Close();
                return;
            }

            RefreshCashLimitStatus();
            UpdateOfflineStatusUi();
        }

        private void OpenCashLimitConfigModal()
        {
            if (!_currentUser.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true)
                return;

            decimal currentLimit = CashService.GetPosMaxCashLimit();
            using var dlg = new Form
            {
                Text = "Límite de Efectivo en Caja POS (Superadmin)",
                ClientSize = new Size(430, 215),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };

            var lblTitle = new Label
            {
                Text = $"Límite Máximo de Efectivo ({DbConfig.CurrencySymbol}) — 0 = Sin límite:",
                Location = new Point(20, 20),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42)
            };

            var nud = new NumericUpDown
            {
                Location = new Point(20, 48),
                Width = 390,
                DecimalPlaces = 2,
                ThousandsSeparator = true,
                Minimum = 0m,
                Maximum = 10000000m,
                Increment = 500m,
                Value = Math.Clamp(currentLimit, 0m, 10000000m),
                Font = new Font("Segoe UI", 13f, FontStyle.Bold)
            };

            var lblHint = new Label
            {
                Text = "Al 50% se mostrará candado amarillo; al 100% candado rojo y se bloqueará la caja hasta retirar efectivo en Trastienda.",
                Location = new Point(20, 92),
                Size = new Size(390, 40),
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(100, 116, 139)
            };

            var btnCancel = new Button
            {
                Text = "Cancelar",
                Location = new Point(20, 152),
                Size = new Size(125, 40),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel
            };
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

            var btnSave = new Button
            {
                Text = "✔ Guardar Límite",
                Location = new Point(158, 152),
                Size = new Size(252, 40),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += (_, _) =>
            {
                CashService.SavePosMaxCashLimit(nud.Value);
                RefreshCashLimitStatus();
                dlg.DialogResult = DialogResult.OK;
                dlg.Close();
            };

            dlg.Controls.AddRange(new Control[] { lblTitle, nud, lblHint, btnCancel, btnSave });
            dlg.AcceptButton = btnSave;
            dlg.CancelButton = btnCancel;
            dlg.ShowDialog(this);
        }

        private void RefreshCashLimitStatus()
        {
            if (_isOfflineMode) return;
            try
            {
                decimal maxLimit = CashService.GetPosMaxCashLimit();
                if (maxLimit <= 0m)
                {
                    _isCashLimitLocked = false;
                    bool isSuper = _currentUser.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;
                    lblCashLockBadge.Text = "🔓 Sin Límite";
                    lblCashLockBadge.BackColor = Color.FromArgb(51, 65, 85);
                    lblCashLockBadge.ForeColor = Color.FromArgb(203, 213, 225);
                    lblCashLockBadge.Visible = isSuper;
                    pnlCashBlockedBanner.Visible = false;
                    txtSearch.Enabled = true;
                    btnSearch.Enabled = true;
                    return;
                }

                decimal currentCash = _posService.GetSessionExpectedCash(_session.Id);
                decimal warningThreshold = maxLimit * 0.50m;

                if (currentCash >= maxLimit)
                {
                    _isCashLimitLocked = true;
                    lblCashLockBadge.Text = "🔒 BLOQUEO POR EXCESO DE EFECTIVO";
                    lblCashLockBadge.BackColor = Color.FromArgb(220, 38, 38);
                    lblCashLockBadge.ForeColor = Color.White;
                    lblCashLockBadge.Visible = true;

                    lblCashBlockedBanner.Text = "🔒 CAJA BLOQUEADA POR EXCESO DE EFECTIVO — Realice un retiro de caja (F9) para continuar facturando.";
                    pnlCashBlockedBanner.Visible = true;

                    txtSearch.Enabled = false;
                    btnSearch.Enabled = false;
                    btnPay.Enabled = false;
                    btnPay.BackColor = Color.FromArgb(148, 163, 184);
                    btnDiscount.Enabled = false;
                }
                else if (currentCash >= warningThreshold)
                {
                    _isCashLimitLocked = false;
                    lblCashLockBadge.Text = "🔒 Alerta de Efectivo (Cerca del límite)";
                    lblCashLockBadge.BackColor = Color.FromArgb(254, 243, 199);
                    lblCashLockBadge.ForeColor = Color.FromArgb(180, 83, 9);
                    lblCashLockBadge.Visible = true;

                    pnlCashBlockedBanner.Visible = false;
                    txtSearch.Enabled = true;
                    btnSearch.Enabled = true;
                    btnPay.Enabled = _cart.Count > 0;
                    btnDiscount.Enabled = _cart.Count > 0 && !_activeReturnOrderId.HasValue;
                }
                else
                {
                    _isCashLimitLocked = false;
                    lblCashLockBadge.Text = "🔓 Caja OK";
                    lblCashLockBadge.BackColor = Color.FromArgb(22, 163, 74);
                    lblCashLockBadge.ForeColor = Color.White;
                    lblCashLockBadge.Visible = true;

                    pnlCashBlockedBanner.Visible = false;
                    txtSearch.Enabled = true;
                    btnSearch.Enabled = true;
                    btnPay.Enabled = _cart.Count > 0;
                    btnDiscount.Enabled = _cart.Count > 0 && !_activeReturnOrderId.HasValue;
                }
            }
            catch { }
        }

        private void RefreshSuspendedButtonBadge()
        {
            int count = _posService.GetSuspendedSalesCount(_branch);
            btnSuspended.Text = count > 0 ? $"Espera (F6) [{count}]" : "Espera (F6)";
        }

        private void OpenSalesHistory()
        {
            if (_cart.Count > 0)
            {
                MessageBox.Show("Finalice o cancele el documento actual antes de abrir el historial para devolución.",
                    "Documento Activo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using var dlg = new PosSalesHistoryDialog(_branch);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            if (dlg.SelectedReturnOrderId > 0 && dlg.ItemsLoadedForReturn.Count > 0 && dlg.ReturnAuthorizedAdmin != null)
            {
                _activeReturnOrderId = dlg.SelectedReturnOrderId;
                _returnAuthorizedAdmin = dlg.ReturnAuthorizedAdmin;
                _cart.Clear();
                _cart.AddRange(dlg.ItemsLoadedForReturn);
                RefreshCartGrid();
            }
        }

        private void OpenCheckout()
        {
            if (!_activeReturnOrderId.HasValue && !EnsureNotCashLocked())
                return;

            if (_cart.Count == 0)
            {
                MessageBox.Show("Agregue al menos un producto antes de continuar.",
                    "Carrito Vacío", MessageBoxButtons.OK, MessageBoxIcon.Information);
                txtSearch.Focus();
                return;
            }

            // Si está en modo Comprobante de Devolución, procesar devolución e imprimir 3 vouchers
            if (_activeReturnOrderId.HasValue && _returnAuthorizedAdmin != null)
            {
                long orderIdRet = _activeReturnOrderId.Value;
                var itemsRet = _cart.Select(x => new PosCartItem
                {
                    ProductId = x.ProductId,
                    Barcode = x.Barcode,
                    ProductName = x.ProductName,
                    AvailableStock = x.AvailableStock,
                    Quantity = x.Quantity,
                    UnitPrice = x.UnitPrice,
                    TaxPercent = x.TaxPercent
                }).ToList();

                decimal totalRet = itemsRet.Sum(x => x.LineTotal);
                var (okRet, retId, msgRet) = _posService.ProcessReturn(
                    orderIdRet,
                    _session.Id,
                    _currentUser.Id,
                    _returnAuthorizedAdmin,
                    _branch,
                    itemsRet);

                if (!okRet)
                {
                    MessageBox.Show(msgRet, "Error en Devolución", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                var authName = _returnAuthorizedAdmin.DisplayName;
                _activeReturnOrderId = null;
                _returnAuthorizedAdmin = null;
                _cart.Clear();
                RefreshCartGrid();

                PosPrintService.PreviewReturnVouchers(new PosReturnReceiptDto
                {
                    ReturnId = retId,
                    OrderId = orderIdRet,
                    Branch = _branch,
                    CashierName = _currentUser.DisplayName,
                    AuthorizedByName = authName,
                    CreatedAt = DateTime.Now,
                    Items = itemsRet,
                    TotalReturned = totalRet
                });

                txtSearch.Focus();
                return;
            }

            if (!_isOfflineMode)
                SyncCartStock(manual: false);

            var total = _cart.Sum(x => x.LineTotal);
            decimal usdRate = _isOfflineMode ? AppConfig.Current.UsdExchangeRate : CashService.GetUsdExchangeRate();
            using var dlg = new PosCheckoutDialog(total, usdRate);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            decimal cashForDb = dlg.PaymentMethod == "efectivo" || dlg.PaymentMethod == "mixto" ? dlg.CashApplied : 0m;
            decimal cardForDb = dlg.PaymentMethod == "tarjeta" || dlg.PaymentMethod == "mixto" ? dlg.CardApplied : 0m;
            decimal amountPaid = dlg.PaymentMethod == "efectivo" || dlg.PaymentMethod == "mixto"
                ? Math.Round(dlg.CashApplied + dlg.CardApplied + dlg.ChangeAmount, 2)
                : total;

            if (_isOfflineMode)
            {
                CompleteSaleOffline(dlg.PaymentMethod, cashForDb, cardForDb, amountPaid, dlg.ChangeAmount);
                return;
            }

            var (success, orderId, message) = _posService.CompleteSale(
                _session.Id,
                _currentUser.Id,
                _currentUser.DisplayName,
                _branch,
                dlg.PaymentMethod,
                cashForDb,
                cardForDb,
                _cart,
                amountPaid,
                dlg.ChangeAmount,
                _discountAuthorizedBy);

            if (!success)
            {
                if (message.Contains("conectar", StringComparison.OrdinalIgnoreCase) ||
                    message.Contains("Unable to connect", StringComparison.OrdinalIgnoreCase))
                {
                    var askOff = MessageBox.Show(
                        "Se perdió la conexión con la base de datos.\n\n¿Desea registrar esta factura en modo offline para sincronizarla al reconectar?",
                        "Sin Conexión a BD", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                    if (askOff == DialogResult.Yes)
                    {
                        _isOfflineMode = true;
                        UpdateOfflineStatusUi();
                        CompleteSaleOffline(dlg.PaymentMethod, cashForDb, cardForDb, amountPaid, dlg.ChangeAmount);
                    }
                    return;
                }

                MessageBox.Show(message, "No se pudo completar la venta",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                SyncCartStock(manual: false);
                return;
            }

            _cart.Clear();
            _discountAuthorizedBy = null;
            RefreshCartGrid();
            RefreshCashLimitStatus();

            // Abrir gaveta de efectivo automáticamente si hubo pago en efectivo
            if (dlg.PaymentMethod == "efectivo" || dlg.PaymentMethod == "mixto")
                PosPrintService.OpenCashDrawer();

            var (orderSummary, orderItems) = _posService.GetOrderDetails(orderId);
            if (orderSummary != null)
            {
                using var summaryDlg = new PosSaleSummaryDialog(orderSummary, orderItems);
                summaryDlg.ShowDialog(this);
            }
            else
            {
                MessageBox.Show($"Venta #{orderId} registrada correctamente.",
                    "Venta Completada", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }

            txtSearch.Focus();
        }

        private void CompleteSaleOffline(string paymentMethod, decimal cashForDb, decimal cardForDb, decimal amountPaid, decimal changeAmount)
        {
            var (ok, summary, items, msg) = _offlineService.SaveOfflineOrder(
                _session.Id,
                _currentUser.Id,
                _currentUser.DisplayName,
                _branch,
                paymentMethod,
                cashForDb,
                cardForDb,
                amountPaid,
                changeAmount,
                _discountAuthorizedBy,
                _cart);

            if (!ok || summary == null)
            {
                MessageBox.Show(msg, "Error en Venta Offline", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _cart.Clear();
            _discountAuthorizedBy = null;
            RefreshCartGrid();
            RefreshCashLimitStatus();
            UpdateOfflineStatusUi();

            if (paymentMethod == "efectivo" || paymentMethod == "mixto")
                PosPrintService.OpenCashDrawer();

            using var summaryDlg = new PosSaleSummaryDialog(summary, items);
            summaryDlg.ShowDialog(this);
            txtSearch.Focus();
        }

        private void PosMainForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            if (!_allowCloseWithItems && _cart.Count > 0)
            {
                e.Cancel = true;
                MessageBox.Show(
                    "No puede salir del POS mientras tenga productos escaneados en el carrito.\n\nCobre la venta (F4) o cancele el documento actual antes de salir.",
                    "Venta en Curso",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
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

            using var auth = new AdminAuthorizationDialog(
                requireSuperAdmin: false,
                customTitle: "Cerrar Caja POS",
                customSubtitle: "Ingrese credenciales para enviar la caja a cierre en Trastienda.",
                customUserLabel: "Usuario o Correo:",
                customButtonText: "✔ Autorizar Cierre");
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

            _allowCloseWithItems = true;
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

            _allowCloseWithItems = true;
            DialogResult = DialogResult.Retry;
            Close();
        }
    }
}
