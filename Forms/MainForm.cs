using System;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;
using SoleipharmaWin.Views;

namespace SoleipharmaWin.Forms
{
    public class MainForm : Form
    {
        private readonly BranchService _branchService = new();
        private readonly User? _currentUser;

        private MenuStrip menuMain = null!;
        private Panel pnlHeader = null!;
        private Panel pnlContent = null!;
        private StatusStrip statusStripMain = null!;

        private ComboBox cboBranches = null!;
        private Label lblBranchFixed = null!;
        private ToolStripStatusLabel lblStatusBranch = null!;
        private ToolStripStatusLabel lblStatusDb = null!;
        private ToolStripStatusLabel lblStatusAction = null!;
        private ToolStripProgressBar statusProgress = null!;
        private Button btnReconnect = null!;
        private Label lblUserInfo = null!;
        private Button btnLogout = null!;

        private ToolStripMenuItem _menuArchivo = null!;
        private ToolStripMenuItem _menuOrders = null!;
        private ToolStripMenuItem _menuGoodsEntry = null!;
        private ToolStripMenuItem _menuTransfers = null!;
        private ToolStripMenuItem _menuInventoryCount = null!;
        private ToolStripMenuItem _menuInventario = null!;
        private ToolStripMenuItem _menuReportes = null!;
        private ToolStripMenuItem _menuUsers = null!;
        private ToolStripMenuItem _menuVer = null!;
        private ToolStripMenuItem _itemDarkMode = null!;
        private ToolStripMenuItem _menuAcerca = null!;

        private ToolStripMenuItem _itemRetiros = null!;
        private ToolStripMenuItem _itemSubdepositos = null!;
        private ToolStripMenuItem _itemBusinessSettings = null!;
        private ToolStripMenuItem _itemBackupDb = null!;
        private ToolStripMenuItem _itemDbSettings = null!;
        private ToolStripMenuItem _itemBranchesAdmin = null!;
        private ToolStripMenuItem _itemEntradaBonif = null!;
        private ToolStripMenuItem _itemCaja = null!;
        private ToolStripMenuItem _itemCierrePorCajero = null!;
        private ToolStripMenuItem _itemDevolucionesCaja = null!;
        private ToolStripMenuItem _itemRepInv = null!;
        private ToolStripMenuItem _itemValInv = null!;
        private ToolStripMenuItem _itemProfitability = null!;
        private ToolStripMenuItem _itemControlEntradas = null!;
        private ToolStripMenuItem _itemAuditLog = null!;

        private ProductOrderControl _orderView = null!;
        private GoodsEntryControl _goodsEntryView = null!;
        private BonusEntryControl _bonusEntryView = null!;
        private BranchTransferControl _transferView = null!;
        private InventoryCountControl _inventoryCountView = null!;
        private InventoryControl _inventoryView = null!;
        private UsersControl _usersView = null!;
        private CashWithdrawalsControl _cashWithdrawalsView = null!;
        private CashierClosingReportControl _cashierClosingView = null!;
        private PosReturnsReportControl _posReturnsReportView = null!;
        private InventoryValuationReportControl _inventoryValuationView = null!;
        private ProfitabilityReportControl _profitabilityView = null!;
        private GoodsEntryKardexControl _entryKardexReportView = null!;
        private SubdepositsControl _subdepositsView = null!;
        private AuditLogControl _auditLogView = null!;

        private string _currentBranch = "Principal";
        private bool? _lastDbConnected = null;
        private bool _checkingDb = false;
        private System.Windows.Forms.Timer? _dbMonitorTimer;
        private System.Windows.Forms.Timer? _inactivityTimer;
        private System.Windows.Forms.Timer? _sessionCheckTimer;
        private DateTime _lastActivityUtc = DateTime.UtcNow;
        private bool _isLockScreenOpen = false;
        private InactivityMessageFilter? _activityFilter;
        private ContextMenuStrip _refreshContextMenu = null!;

        public bool UserRequestedLogout { get; private set; } = false;

        public MainForm(User? user = null)
        {
            _currentUser = user ?? AuthService.CurrentUser;
            InitializeComponent();
            CheckDbConnection(showAlertOnFailure: false);
            LoadBranches();
            ApplyUserPermissions();
            StartDbMonitor();
            StartInactivityMonitor();
            ApplyCurrentTheme();
            this.Shown += (s, e) => ShowPendingTransfersAlertIfAny();
        }

        private string _activeViewTitle = "Trastienda e Inventario";

        private static string GetBrandName() =>
            string.IsNullOrWhiteSpace(AppConfig.Current.BusinessName)
                ? "Soleipharma"
                : AppConfig.Current.BusinessName.Trim();

        private void InitializeComponent()
        {
            this.Text = $"{GetBrandName()} - {_activeViewTitle}";
            this.AutoScaleMode = AutoScaleMode.Dpi;
            this.Size = new Size(1300, 800);
            this.WindowState = FormWindowState.Maximized;
            this.Load += (s, e) => { this.WindowState = FormWindowState.Maximized; };
            try { this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            this.StartPosition = FormStartPosition.CenterScreen;
            this.MinimumSize = new Size(960, 580);
            this.BackColor = Color.FromArgb(240, 244, 248);
            this.Font = new Font("Segoe UI", 9.5f);

            // 1. Panel Superior Compacto
            pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = Color.White,
                Padding = new Padding(12, 6, 12, 4)
            };

            var tlpHeader = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.White,
                Margin = new Padding(0)
            };
            tlpHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tlpHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tlpHeader.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var flpLeft = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };

            var lblBrand = new Label
            {
                Text = string.IsNullOrWhiteSpace(AppConfig.Current.BusinessName)
                    ? "SOLEIPHARMA"
                    : AppConfig.Current.BusinessName.Trim().ToUpperInvariant(),
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                AutoSize = true,
                Margin = new Padding(4, 3, 18, 0)
            };

            var lblBranchTitle = new Label
            {
                Text = "Sucursal:",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                AutoSize = true,
                Margin = new Padding(0, 6, 6, 0)
            };

            cboBranches = new ComboBox
            {
                Width = 170,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5f),
                Margin = new Padding(0, 3, 14, 0)
            };
            cboBranches.SelectedIndexChanged += CboBranches_SelectedIndexChanged;

            lblBranchFixed = new Label
            {
                Text = "Principal",
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 58, 138),
                BackColor = Color.FromArgb(239, 246, 255),
                Padding = new Padding(8, 4, 8, 4),
                Margin = new Padding(0, 2, 14, 0),
                Visible = false
            };

            btnReconnect = new Button
            {
                Text = "Reconectar",
                Size = new Size(105, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 2, 0, 0)
            };
            btnReconnect.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnReconnect.Click += (s, e) => RunWithStatusProgress("Reconectando a la base de datos...", () =>
            {
                if (!CheckDbConnection(showAlertOnFailure: true))
                    return;
                LoadBranches();
                _goodsEntryView.LoadSuppliers();
                _goodsEntryView.LoadAppliedOrders();
                _orderView.LoadOrders();
            });

            flpLeft.Controls.AddRange(new Control[] { lblBrand, lblBranchTitle, cboBranches, lblBranchFixed, btnReconnect });

            var flpRight = new FlowLayoutPanel
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Height = 34,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent,
                Margin = new Padding(8, 0, 0, 0),
                Padding = new Padding(0)
            };

            btnLogout = new Button
            {
                Text = "Cerrar Sesión",
                Size = new Size(125, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(254, 242, 242),
                ForeColor = Color.FromArgb(220, 38, 38),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(10, 1, 0, 0)
            };
            btnLogout.FlatAppearance.BorderSize = 0;
            btnLogout.Click += (s, e) =>
            {
                if (MessageBox.Show("¿Está seguro de cerrar sesión?", "Cerrar Sesión", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    UserRequestedLogout = true;
                    AuthService.Logout();
                    this.Close();
                }
            };

            string userDisplay = _currentUser != null
                ? $"Usuario: {_currentUser.DisplayName} ({_currentUser.Role})"
                : "Usuario: Invitado";

            lblUserInfo = new Label
            {
                Text = userDisplay,
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 58, 138),
                BackColor = Color.FromArgb(239, 246, 255),
                Padding = new Padding(10, 5, 10, 5),
                Margin = new Padding(0, 2, 0, 0)
            };

            flpRight.Controls.AddRange(new Control[] { btnLogout, lblUserInfo });

            tlpHeader.Controls.Add(flpLeft, 0, 0);
            tlpHeader.Controls.Add(flpRight, 1, 0);
            pnlHeader.Controls.Add(tlpHeader);

            // 2. Barra de Opciones Nativa de Windows Forms (MenuStrip)
            menuMain = new MenuStrip
            {
                Dock = DockStyle.Top,
                RenderMode = ToolStripRenderMode.System,
                LayoutStyle = ToolStripLayoutStyle.Flow,
                Font = new Font("Segoe UI", 9.5f)
            };

            _menuArchivo = new ToolStripMenuItem("Archivo");
            _itemRetiros = new ToolStripMenuItem("Retiros");
            _itemRetiros.Click += (s, e) => RunWithStatusProgress("Cargando retiros...", () =>
            {
                _cashWithdrawalsView.CurrentBranch = _currentBranch;
                _cashWithdrawalsView.LoadOpenSessions();
                ShowView(_cashWithdrawalsView, null, "Archivo > Retiros");
            });
            _itemSubdepositos = new ToolStripMenuItem("Solicitud Subdepósitos");
            _itemSubdepositos.Click += (s, e) => RunWithStatusProgress("Cargando subdepósitos...", () =>
            {
                _subdepositsView.CurrentBranch = _currentBranch;
                _subdepositsView.LoadData();
                ShowView(_subdepositsView, null, "Archivo > Solicitud Subdepósitos");
            });
            _itemBusinessSettings = new ToolStripMenuItem("Configuración del Negocio");
            _itemBusinessSettings.Click += (s, e) => ShowBusinessSettingsDialog(lblBrand);
            _itemBackupDb = new ToolStripMenuItem("Respaldar Base de Datos...");
            _itemBackupDb.Click += (s, e) => BackupDatabase();
            _itemDbSettings = new ToolStripMenuItem("Conexión MySQL");
            _itemDbSettings.Click += (s, e) => ShowDbSettingsDialog();
            _itemBranchesAdmin = new ToolStripMenuItem("Administrar Sucursales");
            _itemBranchesAdmin.Click += (s, e) =>
            {
                if (!IsSuperAdminUser()) return;
                using var dlg = new BranchesAdminDialog();
                dlg.ShowDialog(this);
                if (dlg.Changed)
                    LoadBranches();
            };

            _menuArchivo.DropDownItems.AddRange(new ToolStripItem[]
            {
                _itemRetiros,
                _itemSubdepositos,
                new ToolStripSeparator(),
                _itemBusinessSettings,
                _itemBranchesAdmin,
                _itemBackupDb,
                _itemDbSettings
            });

            Action openOrders = () => RunWithStatusProgress("Cargando pedidos...", () =>
            {
                _orderView.LoadOrders();
                ShowView(_orderView, _menuOrders, "Pedidos a Proveedor");
            });
            Action openGoodsEntry = () => RunWithStatusProgress("Cargando entradas de mercadería...", () =>
            {
                _goodsEntryView.LoadSuppliers();
                _goodsEntryView.LoadAppliedOrders();
                _goodsEntryView.LoadHistory();
                ShowView(_goodsEntryView, _menuGoodsEntry, "Entrada de Mercadería");
            });
            Action openTransfers = () => RunWithStatusProgress("Cargando traslados...", () =>
            {
                _transferView.LoadTransfers();
                ShowView(_transferView, _menuTransfers, "Traslados");
            });
            Action openCount = () => RunWithStatusProgress("Cargando conteo por sucursal...", () =>
            {
                _inventoryCountView.LoadBranchProducts();
                ShowView(_inventoryCountView, _menuInventoryCount, "Conteo por Sucursal");
            });
            Action openInventory = () => RunWithStatusProgress("Cargando inventario...", () =>
            {
                _inventoryView.CurrentBranch = _currentBranch;
                _inventoryView.LoadInventory();
                _inventoryView.LoadSuppliers();
                _inventoryView.LoadReturnsHistory();
                _inventoryView.RefreshActiveTab();
                ShowView(_inventoryView, _menuInventario, "Inventario > Inventario");
            });
            Action openUsers = () => RunWithStatusProgress("Cargando usuarios...", () =>
            {
                _usersView.InitializeFilters();
                ShowView(_usersView, _menuUsers, "Usuarios");
            });

            _menuOrders = new ToolStripMenuItem("Pedidos a Proveedor");
            _menuOrders.Click += (s, e) => openOrders();

            _menuGoodsEntry = new ToolStripMenuItem("Entrada de Mercadería");
            var itemEntradaFactura = new ToolStripMenuItem("Entrada de Mercadería (Factura)");
            itemEntradaFactura.Click += (s, e) => openGoodsEntry();
            _itemEntradaBonif = new ToolStripMenuItem("Entradas por Bonificación");
            _itemEntradaBonif.Click += (s, e) => RunWithStatusProgress("Cargando entradas por bonificación...", () =>
            {
                _bonusEntryView.CurrentBranch = _currentBranch;
                _bonusEntryView.LoadSuppliers();
                _bonusEntryView.LoadHistory();
                ShowView(_bonusEntryView, _menuGoodsEntry, "Entrada de Mercadería > Bonificaciones");
            });
            _menuGoodsEntry.DropDownItems.AddRange(new ToolStripItem[] { itemEntradaFactura, _itemEntradaBonif });

            _menuTransfers = new ToolStripMenuItem("Traslados");
            _menuTransfers.Click += (s, e) => openTransfers();

            _menuInventoryCount = new ToolStripMenuItem("Conteo por Sucursal");
            _menuInventoryCount.Click += (s, e) => openCount();

            _menuInventario = new ToolStripMenuItem("Inventario");
            var itemInventarioGeneral = new ToolStripMenuItem("Inventario General");
            itemInventarioGeneral.Click += (s, e) => openInventory();
            _menuInventario.DropDownItems.Add(itemInventarioGeneral);

            _menuReportes = new ToolStripMenuItem("Reportes");
            _itemCaja = new ToolStripMenuItem("Caja");
            _itemCierrePorCajero = new ToolStripMenuItem("Cierre por Cajero");
            _itemCierrePorCajero.Click += (s, e) => RunWithStatusProgress("Generando reporte de cierre...", () =>
            {
                _cashierClosingView.CurrentBranch = _currentBranch;
                _cashierClosingView.LoadReport();
                ShowView(_cashierClosingView, null, "Reportes > Caja > Cierre por Cajero");
            });
            _itemDevolucionesCaja = new ToolStripMenuItem("Devoluciones POS");
            _itemDevolucionesCaja.Click += (s, e) => RunWithStatusProgress("Cargando devoluciones POS...", () =>
            {
                _posReturnsReportView.CurrentBranch = _currentBranch;
                _posReturnsReportView.LoadReport();
                ShowView(_posReturnsReportView, null, "Reportes > Caja > Devoluciones POS");
            });
            _itemCaja.DropDownItems.Add(_itemCierrePorCajero);
            _itemCaja.DropDownItems.Add(_itemDevolucionesCaja);
            _menuReportes.DropDownItems.Add(_itemCaja);

            _itemRepInv = new ToolStripMenuItem("Inventario");
            _itemValInv = new ToolStripMenuItem("Valorización de Inventario");
            _itemValInv.Click += (s, e) => RunWithStatusProgress("Cargando valorización de inventario...", () =>
            {
                _inventoryValuationView.CurrentBranch = _currentBranch;
                _inventoryValuationView.LoadReport();
                ShowView(_inventoryValuationView, null, "Reportes > Inventario > Valorización de Inventario");
            });
            _itemRepInv.DropDownItems.Add(_itemValInv);

            _itemControlEntradas = new ToolStripMenuItem("Control de Entradas de Mercadería");
            _itemControlEntradas.Click += (s, e) => RunWithStatusProgress("Cargando control de entradas...", () =>
            {
                _entryKardexReportView.CurrentBranch = _currentBranch;
                _entryKardexReportView.LoadEntries();
                ShowView(_entryKardexReportView, null, "Reportes > Inventario > Control de Entradas de Mercadería");
            });
            _itemProfitability = new ToolStripMenuItem("Utilidad y Márgenes Reales");
            _itemProfitability.Click += (s, e) => RunWithStatusProgress("Calculando utilidades...", () =>
            {
                _profitabilityView.CurrentBranch = _currentBranch;
                _profitabilityView.LoadReport();
                ShowView(_profitabilityView, null, "Reportes > Inventario > Utilidad y Márgenes Reales");
            });
            _itemRepInv.DropDownItems.Add(_itemControlEntradas);
            _itemRepInv.DropDownItems.Add(_itemProfitability);
            _menuReportes.DropDownItems.Add(_itemRepInv);

            _itemAuditLog = new ToolStripMenuItem("Auditoría del Sistema (Superadmin)");
            _itemAuditLog.Click += (s, e) =>
            {
                using var auth = new AdminAuthorizationDialog(requireSuperAdmin: true);
                if (auth.ShowDialog() != DialogResult.OK) return;
                RunWithStatusProgress("Cargando auditoría del sistema...", () =>
                {
                    _auditLogView.CurrentBranch = _currentBranch;
                    _auditLogView.LoadAudit();
                    ShowView(_auditLogView, null, "Reportes > Auditoría del Sistema");
                });
            };
            _menuReportes.DropDownItems.Add(new ToolStripSeparator());
            _menuReportes.DropDownItems.Add(_itemAuditLog);

            _menuUsers = new ToolStripMenuItem("Usuarios");
            _menuUsers.Click += (s, e) => openUsers();

            _menuVer = new ToolStripMenuItem("Ver");
            _itemDarkMode = new ToolStripMenuItem("Modo Oscuro")
            {
                CheckOnClick = true,
                Checked = UiHelper.IsDarkMode
            };
            _itemDarkMode.CheckedChanged += (s, e) =>
            {
                UiHelper.SetDarkMode(_itemDarkMode.Checked);
                ApplyCurrentTheme();
            };
            _menuVer.DropDownItems.Add(_itemDarkMode);

            _menuAcerca = new ToolStripMenuItem("Acerca de...");
            _menuAcerca.Click += (s, e) => ShowAboutDialog();

            menuMain.Items.AddRange(new ToolStripItem[]
            {
                _menuArchivo, _menuOrders, _menuGoodsEntry, _menuTransfers, _menuInventoryCount, _menuInventario, _menuReportes, _menuUsers, _menuVer, _menuAcerca
            });
            this.MainMenuStrip = menuMain;

            this.KeyPreview = true;
            this.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.F5)
                {
                    e.SuppressKeyPress = true;
                    RefreshActiveView();
                }
            };

            // 3. Panel Contenedor de Vistas (Content) - inicia vacío en gris
            pnlContent = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(226, 232, 240),
                Tag = "content-bg"
            };

            // Instanciar vistas de trastienda
            _orderView = new ProductOrderControl();
            _goodsEntryView = new GoodsEntryControl();
            _bonusEntryView = new BonusEntryControl();
            _transferView = new BranchTransferControl();
            _inventoryCountView = new InventoryCountControl();
            _inventoryView = new InventoryControl();
            _usersView = new UsersControl();
            _cashWithdrawalsView = new CashWithdrawalsControl();
            _cashierClosingView = new CashierClosingReportControl();
            _posReturnsReportView = new PosReturnsReportControl();
            _inventoryValuationView = new InventoryValuationReportControl();
            _profitabilityView = new ProfitabilityReportControl();
            _entryKardexReportView = new GoodsEntryKardexControl();
            _subdepositsView = new SubdepositsControl();
            _auditLogView = new AuditLogControl();

            _refreshContextMenu = new ContextMenuStrip { Font = new Font("Segoe UI", 9.5f) };
            var itemRefreshView = new ToolStripMenuItem("Refrescar");
            itemRefreshView.Click += (s, e) => RefreshActiveView();
            _refreshContextMenu.Items.Add(itemRefreshView);
            pnlContent.ContextMenuStrip = _refreshContextMenu;

            // 4. Barra de Estado Nativa en el Footer (StatusStrip)
            statusStripMain = new StatusStrip
            {
                Dock = DockStyle.Bottom,
                RenderMode = ToolStripRenderMode.System,
                SizingGrip = false,
                Font = new Font("Segoe UI", 9f)
            };
            lblStatusBranch = new ToolStripStatusLabel($"Sucursal: {_currentBranch}")
            {
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };
            var lblStatusSep = new ToolStripStatusLabel("|")
            {
                ForeColor = Color.FromArgb(148, 163, 184)
            };
            lblStatusDb = new ToolStripStatusLabel("Conectando...")
            {
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.Orange
            };
            lblStatusAction = new ToolStripStatusLabel(string.Empty)
            {
                Spring = true,
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Color.FromArgb(100, 116, 139)
            };
            statusProgress = new ToolStripProgressBar
            {
                Style = ProgressBarStyle.Marquee,
                MarqueeAnimationSpeed = 25,
                Size = new Size(150, 16),
                Visible = false
            };
            statusStripMain.Items.AddRange(new ToolStripItem[]
            {
                lblStatusBranch, lblStatusSep, lblStatusDb, lblStatusAction, statusProgress
            });

            this.Controls.Add(pnlContent);
            this.Controls.Add(pnlHeader);
            this.Controls.Add(menuMain);
            this.Controls.Add(statusStripMain);
        }

        private void ApplyUserPermissions()
        {
            if (_currentUser != null)
            {
                bool isCajero = _currentUser.Role?.Equals("cajero", StringComparison.OrdinalIgnoreCase) == true;
                if (isCajero)
                {
                    menuMain.Visible = false;
                    pnlContent.Controls.Clear();
                }

                bool isAdminOrSuper = _currentUser.Role?.Equals("admin", StringComparison.OrdinalIgnoreCase) == true ||
                                      _currentUser.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;
                bool showUsers = isAdminOrSuper && _currentUser.HasPermission("usuarios");
                _menuUsers.Available = showUsers;

                if (!isCajero)
                {
                    bool showRetiros = _currentUser.HasPermission("archivo.retiros");
                    bool showSubdep = _currentUser.HasPermission("archivo.subdepositos");
                    bool showNegocio = _currentUser.HasPermission("archivo.negocio");
                    bool showRespaldo = _currentUser.HasPermission("archivo.respaldo");
                    bool showMysql = _currentUser.HasPermission("archivo.mysql");

                    bool isSuper = IsSuperAdminUser();
                    _itemRetiros.Available = showRetiros;
                    _itemSubdepositos.Available = showSubdep;
                    _itemBusinessSettings.Available = showNegocio;
                    _itemBranchesAdmin.Available = isSuper;
                    _itemBackupDb.Available = showRespaldo;
                    _itemDbSettings.Available = showMysql;
                    _menuArchivo.Available = showRetiros || showSubdep || showNegocio || isSuper || showRespaldo || showMysql;

                    bool showOrders = _currentUser.HasPermission("pedidos");
                    bool showEntries = _currentUser.HasPermission("entradas");
                    bool showTransfers = _currentUser.HasPermission("traslados");
                    bool showCount = _currentUser.HasPermission("conteo");

                    _menuOrders.Available = showOrders;
                    _menuGoodsEntry.Available = showEntries;
                    _menuTransfers.Available = showTransfers;
                    _menuInventoryCount.Available = showCount;

                    _inventoryView.ApplyUserPermissions(_currentUser);
                    bool showInv = _currentUser.HasPermission("inventario");
                    _menuInventario.Available = showInv;

                    bool showCierre = _currentUser.HasPermission("reportes.cierre_cajero");
                    bool showValInv = _currentUser.HasPermission("reportes.valorizacion");
                    bool showCtrlEnt = _currentUser.HasPermission("reportes.control_entradas");
                    bool showAudit = _currentUser.HasPermission("reportes.auditoria");

                    _itemCierrePorCajero.Available = showCierre;
                    _itemCaja.Available = showCierre;
                    _itemValInv.Available = showValInv;
                    _itemControlEntradas.Available = showCtrlEnt;
                    _itemRepInv.Available = showValInv || showCtrlEnt;
                    _itemAuditLog.Available = showAudit;
                    _menuReportes.Available = showCierre || showValInv || showCtrlEnt || showAudit;
                }

                bool isSuperAdmin = _currentUser.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;
                cboBranches.Visible = isSuperAdmin;
                cboBranches.Enabled = isSuperAdmin;
                btnReconnect.Visible = isSuperAdmin;
                lblBranchFixed.Visible = !isSuperAdmin;

                if (!isSuperAdmin)
                {
                    string assignedBranch = !string.IsNullOrWhiteSpace(_currentUser.Branch)
                        ? _currentUser.Branch.Trim()
                        : (string.IsNullOrWhiteSpace(AppConfig.Current.BranchName) ? "Principal" : AppConfig.Current.BranchName.Trim());
                    lblBranchFixed.Text = assignedBranch;
                    ApplyBranchToViews(assignedBranch);
                }
            }
        }

        private void SetActiveMenuItem(ToolStripMenuItem? activeItem)
        {
            foreach (ToolStripItem item in menuMain.Items)
            {
                if (item is ToolStripMenuItem mi)
                    mi.Checked = (mi == activeItem);
            }
        }

        private void ShowView(UserControl view, ToolStripMenuItem? activeItem, string? viewTitle = null)
        {
            SetActiveMenuItem(activeItem);
            _activeViewTitle = string.IsNullOrWhiteSpace(viewTitle) ? "Trastienda e Inventario" : viewTitle;
            this.Text = $"{GetBrandName()} - {_activeViewTitle}";
            pnlContent.Controls.Clear();
            view.Dock = DockStyle.Fill;
            AttachRefreshContextMenu(view);
            UiHelper.ApplyTheme(view);
            pnlContent.Controls.Add(view);
        }

        private void ApplyCurrentTheme()
        {
            UiHelper.ApplyTheme(this);
            foreach (Control c in pnlContent.Controls)
                UiHelper.ApplyTheme(c);
        }

        private void ShowAboutDialog()
        {
            using var dlg = new Form
            {
                Text = $"Acerca de {GetBrandName()}",
                ClientSize = new Size(460, 310),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = UiHelper.Surface,
                ForeColor = UiHelper.TextPrimary,
                Font = new Font("Segoe UI", 9.5f),
                AutoScaleMode = AutoScaleMode.Dpi
            };

            var pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 18, 20, 14),
                BackColor = UiHelper.Surface
            };

            var lblApp = new Label
            {
                Text = $"{GetBrandName()} — Trastienda e Inventario",
                Location = new Point(20, 18),
                AutoSize = true,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = UiHelper.TextPrimary
            };

            var lblVer = new Label
            {
                Text = $"Versión: v{UpdateService.GetCurrentVersionString()}",
                Location = new Point(20, 48),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(37, 99, 235)
            };

            var sep = new Panel
            {
                Location = new Point(20, 78),
                Size = new Size(420, 1),
                BackColor = UiHelper.Border
            };

            string userText = _currentUser != null
                ? $"{_currentUser.DisplayName} ({_currentUser.Username} • {_currentUser.Role})"
                : "No autenticado";
            string dbText = string.IsNullOrWhiteSpace(AppConfig.Current.DbServer)
                ? "MySQL Local"
                : $"{AppConfig.Current.DbServer}:{AppConfig.Current.DbPort} / {AppConfig.Current.DbName}";

            var lblInfo = new Label
            {
                Location = new Point(20, 92),
                Size = new Size(420, 145),
                Font = new Font("Segoe UI", 9f),
                ForeColor = UiHelper.TextSecondary,
                Text =
                    $"Sistema de gestión farmacéutica para control de inventario,\n" +
                    $"pedidos a proveedor, entradas de mercadería, traslados,\n" +
                    $"cuentas por pagar, caja y reportes administrativos.\n\n" +
                    $"Sucursal activa: {_currentBranch}\n" +
                    $"Usuario conectado: {userText}\n" +
                    $"Base de datos: {dbText}\n" +
                    $"Entorno: .NET {Environment.Version}"
            };

            pnlBody.Controls.AddRange(new Control[] { lblApp, lblVer, sep, lblInfo });

            var pnlFoot = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 50,
                BackColor = UiHelper.SurfaceAlt,
                Padding = new Padding(16, 8, 16, 8)
            };
            pnlFoot.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UiHelper.Border });

            var lblCopy = new Label
            {
                Text = $"© {DateTime.Now.Year} {GetBrandName()}",
                Dock = DockStyle.Left,
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = UiHelper.TextMuted,
                Padding = new Padding(0, 8, 0, 0)
            };

            var btnClose = new Button
            {
                Text = "Aceptar",
                Dock = DockStyle.Right,
                Width = 95,
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                DialogResult = DialogResult.OK,
                Cursor = Cursors.Hand
            };
            btnClose.FlatAppearance.BorderSize = 0;

            pnlFoot.Controls.Add(lblCopy);
            pnlFoot.Controls.Add(btnClose);

            dlg.Controls.Add(pnlBody);
            dlg.Controls.Add(pnlFoot);
            dlg.AcceptButton = btnClose;
            dlg.CancelButton = btnClose;
            dlg.ShowDialog(this);
        }

        private void AttachRefreshContextMenu(Control root)
        {
            if (root is TextBoxBase || root is ComboBox || root is NumericUpDown)
                return;

            if (root.ContextMenuStrip == null)
                root.ContextMenuStrip = _refreshContextMenu;

            foreach (Control child in root.Controls)
                AttachRefreshContextMenu(child);
        }

        private bool CheckDbConnection(bool showAlertOnFailure = false)
        {
            bool ok = DbConfig.TestConnection(out _);
            UpdateDbStatusUi(ok, showAlertOnFailure);
            return ok;
        }

        private void UpdateDbStatusUi(bool ok, bool showAlertOnFailure)
        {
            bool disconnectedNow = !ok && (_lastDbConnected == true || showAlertOnFailure);
            _lastDbConnected = ok;

            if (ok)
            {
                lblStatusDb.Text = "● Conectada";
                lblStatusDb.ForeColor = Color.FromArgb(16, 185, 129);
            }
            else
            {
                lblStatusDb.Text = "● Desconectada";
                lblStatusDb.ForeColor = Color.FromArgb(239, 68, 68);
                if (disconnectedNow)
                {
                    MessageBox.Show(
                        DbConfig.ConnectionErrorMessage,
                        "Conexión a Base de Datos",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            }
        }

        private void RunWithStatusProgress(string statusText, Action work)
        {
            if (statusStripMain != null && !this.IsDisposed)
            {
                lblStatusAction.Text = statusText;
                statusProgress.Visible = true;
                statusStripMain.Refresh();
                Application.DoEvents();
            }

            try
            {
                work();
            }
            finally
            {
                if (statusStripMain != null && !this.IsDisposed)
                {
                    statusProgress.Visible = false;
                    lblStatusAction.Text = string.Empty;
                    statusStripMain.Refresh();
                }
            }
        }

        private void StartDbMonitor()
        {
            _dbMonitorTimer = new System.Windows.Forms.Timer { Interval = 10000 };
            _dbMonitorTimer.Tick += async (s, e) =>
            {
                if (_checkingDb || this.IsDisposed || !this.IsHandleCreated) return;
                _checkingDb = true;
                try
                {
                    bool ok = await System.Threading.Tasks.Task.Run(() => DbConfig.TestConnection(out _));
                    if (!this.IsDisposed && this.IsHandleCreated)
                    {
                        UpdateDbStatusUi(ok, showAlertOnFailure: false);
                    }
                }
                finally
                {
                    _checkingDb = false;
                }
            };
            _dbMonitorTimer.Start();
            this.FormClosing += (s, e) => _dbMonitorTimer?.Stop();
        }

        private bool IsSuperAdminUser() =>
            _currentUser?.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;

        private void ApplyBranchToViews(string branch)
        {
            _currentBranch = branch;
            if (lblStatusBranch != null)
                lblStatusBranch.Text = $"Sucursal: {_currentBranch}";
            _orderView.CurrentBranch = _currentBranch;
            _goodsEntryView.CurrentBranch = _currentBranch;
            _bonusEntryView.CurrentBranch = _currentBranch;
            _transferView.CurrentBranch = _currentBranch;
            _inventoryCountView.CurrentBranch = _currentBranch;
            _inventoryView.CurrentBranch = _currentBranch;
            _usersView.CurrentBranch = _currentBranch;
            _cashWithdrawalsView.CurrentBranch = _currentBranch;
            _cashierClosingView.CurrentBranch = _currentBranch;
            _posReturnsReportView.CurrentBranch = _currentBranch;
            _inventoryValuationView.CurrentBranch = _currentBranch;
            _profitabilityView.CurrentBranch = _currentBranch;
            _entryKardexReportView.CurrentBranch = _currentBranch;
            _subdepositsView.CurrentBranch = _currentBranch;
            _auditLogView.CurrentBranch = _currentBranch;
        }

        private void LoadBranches()
        {
            if (_currentUser != null && !IsSuperAdminUser())
            {
                string assigned = !string.IsNullOrWhiteSpace(_currentUser.Branch)
                    ? _currentUser.Branch.Trim()
                    : (string.IsNullOrWhiteSpace(AppConfig.Current.BranchName) ? "Principal" : AppConfig.Current.BranchName.Trim());
                lblBranchFixed.Text = assigned;
                ApplyBranchToViews(assigned);
                return;
            }

            try
            {
                var branches = _branchService.GetAllBranches();
                cboBranches.Items.Clear();

                if (branches.Count == 0)
                {
                    cboBranches.Items.Add("Principal");
                }
                else
                {
                    foreach (var b in branches)
                    {
                        cboBranches.Items.Add(b.Name);
                    }
                }
                int defaultIdx = 0;
                if (!string.IsNullOrWhiteSpace(AppConfig.Current.BranchName))
                {
                    int cfgIdx = cboBranches.FindStringExact(AppConfig.Current.BranchName);
                    if (cfgIdx >= 0) defaultIdx = cfgIdx;
                }
                cboBranches.SelectedIndex = defaultIdx;
            }
            catch
            {
                if (cboBranches.Items.Count == 0)
                {
                    cboBranches.Items.Add("Principal");
                    int defaultIdx = 0;
                if (!string.IsNullOrWhiteSpace(AppConfig.Current.BranchName))
                {
                    int cfgIdx = cboBranches.FindStringExact(AppConfig.Current.BranchName);
                    if (cfgIdx >= 0) defaultIdx = cfgIdx;
                }
                cboBranches.SelectedIndex = defaultIdx;
                }
            }
        }

        private void CboBranches_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (_currentUser != null && !IsSuperAdminUser()) return;
            RunWithStatusProgress("Cambiando de sucursal...", () =>
            {
                ApplyBranchToViews(cboBranches.SelectedItem?.ToString() ?? "Principal");

                if (_orderView.Visible) _orderView.LoadOrders();
                if (_goodsEntryView.Visible)
                {
                    _goodsEntryView.LoadAppliedOrders();
                    _goodsEntryView.LoadSuppliers();
                    _goodsEntryView.LoadHistory();
                }
                if (_bonusEntryView.Visible)
                {
                    _bonusEntryView.LoadSuppliers();
                    _bonusEntryView.LoadHistory();
                }
                if (_transferView.Visible) _transferView.LoadTransfers();
                if (_inventoryCountView.Visible) _inventoryCountView.LoadBranchProducts();
                if (_inventoryView.Visible)
                {
                    _inventoryView.LoadInventory();
                    _inventoryView.LoadReturnsHistory();
                    _inventoryView.RefreshActiveTab();
                }
                if (_cashWithdrawalsView.Visible) _cashWithdrawalsView.LoadOpenSessions();
                if (_cashierClosingView.Visible) _cashierClosingView.LoadReport();
                if (_inventoryValuationView.Visible) _inventoryValuationView.LoadReport();
                if (_entryKardexReportView.Visible) _entryKardexReportView.LoadEntries();
                if (_subdepositsView.Visible) _subdepositsView.LoadData();
            });
        }

        private void ShowDbSettingsDialog()
        {
            using var dlg = new Form
            {
                Text = "Configuración de Base de Datos MySQL",
                Size = new Size(420, 360),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false
            };

            var lblHost = new Label { Text = "Servidor / Host:", Location = new Point(25, 20), AutoSize = true };
            var txtHost = new TextBox { Text = DbConfig.Server, Location = new Point(25, 42), Width = 350 };

            var lblPort = new Label { Text = "Puerto (default 3306):", Location = new Point(25, 75), AutoSize = true };
            var txtPort = new TextBox { Text = DbConfig.Port.ToString(), Location = new Point(25, 97), Width = 350 };

            var lblDb = new Label { Text = "Base de Datos:", Location = new Point(25, 130), AutoSize = true };
            var txtDb = new TextBox { Text = DbConfig.Database, Location = new Point(25, 152), Width = 350 };

            var lblUser = new Label { Text = "Usuario:", Location = new Point(25, 185), AutoSize = true };
            var txtUser = new TextBox { Text = DbConfig.UserId, Location = new Point(25, 207), Width = 165 };

            var lblPass = new Label { Text = "Contraseña:", Location = new Point(210, 185), AutoSize = true };
            var txtPass = new TextBox { Text = DbConfig.Password, Location = new Point(210, 207), Width = 165, PasswordChar = '*' };

            var btnSave = new Button
            {
                Text = "💾 Probar y Guardar",
                Location = new Point(25, 260),
                Size = new Size(350, 40),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += (s, e) =>
            {
                DbConfig.Server = txtHost.Text.Trim();
                if (uint.TryParse(txtPort.Text.Trim(), out uint p)) DbConfig.Port = p;
                DbConfig.Database = txtDb.Text.Trim();
                DbConfig.UserId = txtUser.Text.Trim();
                DbConfig.Password = txtPass.Text;

                AppConfig.Current.DbServer = DbConfig.Server;
                AppConfig.Current.DbPort = DbConfig.Port;
                AppConfig.Current.DbName = DbConfig.Database;
                AppConfig.Current.DbUser = DbConfig.UserId;
                AppConfig.Current.DbPassword = DbConfig.Password;
                AppConfig.Save();

                if (DbConfig.TestConnection(out string err))
                {
                    MessageBox.Show("¡Conexión exitosa a MySQL!", "Éxito", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    CheckDbConnection();
                    LoadBranches();
                    _goodsEntryView.LoadSuppliers();
                    _goodsEntryView.LoadAppliedOrders();
                    _orderView.LoadOrders();
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(err, "Fallo de Conexión", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            dlg.Controls.AddRange(new Control[] {
                lblHost, txtHost, lblPort, txtPort,
                lblDb, txtDb, lblUser, txtUser,
                lblPass, txtPass, btnSave
            });

            dlg.ShowDialog();
        }

        private void RefreshActiveView()
        {
            RunWithStatusProgress("Actualizando datos...", () =>
            {
                if (_orderView.Visible) _orderView.LoadOrders();
                else if (_goodsEntryView.Visible)
                {
                    _goodsEntryView.LoadAppliedOrders();
                    _goodsEntryView.LoadSuppliers();
                    _goodsEntryView.LoadHistory();
                }
                else if (_bonusEntryView.Visible)
                {
                    _bonusEntryView.LoadSuppliers();
                    _bonusEntryView.LoadHistory();
                }
                else if (_transferView.Visible) _transferView.LoadTransfers();
                else if (_inventoryCountView.Visible) _inventoryCountView.LoadBranchProducts();
                else if (_inventoryView.Visible) _inventoryView.RefreshActiveTab();
                else if (_cashWithdrawalsView.Visible) _cashWithdrawalsView.LoadOpenSessions();
                else if (_cashierClosingView.Visible) _cashierClosingView.LoadReport();
                else if (_inventoryValuationView.Visible) _inventoryValuationView.LoadReport();
                else if (_entryKardexReportView.Visible) _entryKardexReportView.LoadEntries();
                else if (_subdepositsView.Visible) _subdepositsView.LoadData();
                else if (_usersView.Visible) _usersView.LoadUsers();
                else if (_auditLogView.Visible) _auditLogView.LoadAudit();
            });
        }

        private void ShowBusinessSettingsDialog(Label lblBrand)
        {
            using var auth = new AdminAuthorizationDialog(requireSuperAdmin: false);
            if (auth.ShowDialog() != DialogResult.OK) return;

            bool isSuperAdmin = IsSuperAdminUser() ||
                                (auth.AuthorizedAdmin?.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true);

            using var dlg = new Form
            {
                Text = "Configuración del Negocio",
                ClientSize = new Size(460, isSuperAdmin ? 505 : 495),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };

            var lblName = new Label { Text = "Nombre Comercial (*):", Location = new Point(22, 18), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var txtName = new TextBox { Location = new Point(22, 40), Width = 416, Text = string.IsNullOrWhiteSpace(AppConfig.Current.BusinessName) ? "SOLEIPHARMA" : AppConfig.Current.BusinessName };

            var lblRuc = new Label { Text = "RUC / ID Fiscal:", Location = new Point(22, 76), AutoSize = true };
            var txtRuc = new TextBox { Location = new Point(22, 98), Width = 200, Text = AppConfig.Current.BusinessRuc ?? "" };

            var lblPhone = new Label { Text = "Teléfono:", Location = new Point(238, 76), AutoSize = true };
            var txtPhone = new TextBox { Location = new Point(238, 98), Width = 200, Text = AppConfig.Current.BusinessPhone ?? "" };

            var lblAsfc = new Label { Text = "ASFC (Autorización DGI):", Location = new Point(22, 134), AutoSize = true };
            var txtAsfc = new TextBox { Location = new Point(22, 156), Width = 416, Text = AppConfig.Current.BusinessAsfc ?? "", PlaceholderText = "Ej: ASFC-00-00000000" };

            var lblAddr = new Label { Text = "Dirección:", Location = new Point(22, 192), AutoSize = true };
            var txtAddr = new TextBox { Location = new Point(22, 214), Width = 416, Text = AppConfig.Current.BusinessAddress ?? "" };

            var lblCurr = new Label { Text = "Moneda del Sistema:", Location = new Point(22, 250), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var cboCurr = new ComboBox { Location = new Point(22, 272), Width = 250, DropDownStyle = ComboBoxStyle.DropDownList };
            int selCurr = 0;
            foreach (var c in AppConfig.AvailableCurrencies)
            {
                int idx = cboCurr.Items.Add(c);
                if (c.Code.Equals(AppConfig.Current.CurrencyCode, StringComparison.OrdinalIgnoreCase))
                    selCurr = idx;
            }
            if (cboCurr.Items.Count > 0) cboCurr.SelectedIndex = selCurr;

            var lblLock = new Label { Text = "Minutos Inactividad:", Location = new Point(286, 250), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            bool lockEnabled = AppConfig.Current.InactivityLockMinutes > 0;
            var nudLockMin = new NumericUpDown
            {
                Location = new Point(286, 272),
                Width = 152,
                Minimum = 1,
                Maximum = 240,
                Value = lockEnabled ? Math.Clamp(AppConfig.Current.InactivityLockMinutes, 1, 240) : 15,
                Enabled = lockEnabled
            };

            var chkLock = new CheckBox
            {
                Text = "Activar bloqueo automático por inactividad",
                Location = new Point(22, 306),
                AutoSize = true,
                Checked = lockEnabled,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 58, 138)
            };
            chkLock.CheckedChanged += (s, e) => nudLockMin.Enabled = chkLock.Checked;

            var lblHint = new Label
            {
                Text = "Esta configuración aplica al login, barra de título y reportes de esta terminal.",
                Location = new Point(22, 392),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.2f, FontStyle.Italic),
                ForeColor = Color.FromArgb(100, 116, 139)
            };

            var lblUsd = new Label
            {
                Text = "Tipo de Cambio USD (C$ por $1.00):",
                Location = new Point(22, 336),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(21, 128, 61)
            };
            decimal currentRate = CashService.GetUsdExchangeRate();
            var nudUsdRate = new NumericUpDown
            {
                Location = new Point(22, 358),
                Width = 170,
                DecimalPlaces = 4,
                Minimum = 1m,
                Maximum = 1000m,
                Increment = 0.05m,
                Value = Math.Clamp(currentRate, 1m, 1000m),
                Font = new Font("Segoe UI", 10f, FontStyle.Bold)
            };

            var lblMaxCash = new Label
            {
                Text = "Límite Efectivo Caja POS (0 = sin límite):",
                Location = new Point(214, 336),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(185, 28, 28),
                Visible = isSuperAdmin
            };
            decimal currentCashLimit = isSuperAdmin ? CashService.GetPosMaxCashLimit() : 0m;
            var nudMaxCash = new NumericUpDown
            {
                Location = new Point(214, 358),
                Width = 224,
                DecimalPlaces = 2,
                ThousandsSeparator = true,
                Minimum = 0m,
                Maximum = 10000000m,
                Increment = 500m,
                Value = Math.Clamp(currentCashLimit, 0m, 10000000m),
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Visible = isSuperAdmin
            };

            var btnSave = new Button
            {
                Text = "Guardar Configuración",
                Location = new Point(22, 424),
                Size = new Size(416, 40),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += (s, e) =>
            {
                string bName = txtName.Text.Trim();
                if (string.IsNullOrWhiteSpace(bName))
                {
                    MessageBox.Show("El nombre comercial es obligatorio.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                AppConfig.Current.BusinessName = bName;
                AppConfig.Current.BusinessRuc = txtRuc.Text.Trim();
                AppConfig.Current.BusinessAsfc = txtAsfc.Text.Trim();
                AppConfig.Current.BusinessPhone = txtPhone.Text.Trim();
                AppConfig.Current.BusinessAddress = txtAddr.Text.Trim();
                AppConfig.Current.InactivityLockMinutes = chkLock.Checked ? (int)nudLockMin.Value : 0;
                if (cboCurr.SelectedItem is CurrencyOption opt)
                {
                    AppConfig.Current.CurrencyCode = opt.Code;
                    AppConfig.Current.CurrencySymbol = opt.Symbol;
                }
                AppConfig.Save();
                CashService.SaveUsdExchangeRate(nudUsdRate.Value);
                if (isSuperAdmin)
                    CashService.SavePosMaxCashLimit(nudMaxCash.Value);

                lblBrand.Text = bName.ToUpperInvariant();
                this.Text = $"{GetBrandName()} - {_activeViewTitle}";
                MessageBox.Show("Configuración del negocio guardada correctamente.", "Éxito", MessageBoxButtons.OK, MessageBoxIcon.Information);
                dlg.Close();
            };

            dlg.Controls.AddRange(new Control[] { lblName, txtName, lblRuc, txtRuc, lblPhone, txtPhone, lblAsfc, txtAsfc, lblAddr, txtAddr, lblCurr, cboCurr, lblLock, nudLockMin, chkLock, lblUsd, nudUsdRate, lblMaxCash, nudMaxCash, lblHint, btnSave });
            dlg.ShowDialog();
        }

        private void BackupDatabase()
        {
            using var auth = new AdminAuthorizationDialog(requireSuperAdmin: true);
            if (auth.ShowDialog() != DialogResult.OK) return;

            string mysqldumpPath = System.IO.File.Exists(@"C:\xampp\mysql\bin\mysqldump.exe")
                ? @"C:\xampp\mysql\bin\mysqldump.exe"
                : "mysqldump";

            using var sfd = new SaveFileDialog
            {
                Title = "Guardar respaldo de base de datos",
                Filter = "Archivo SQL (*.sql)|*.sql",
                FileName = $"Respaldo_{DbConfig.Database}_{DateTime.Now:yyyyMMdd_HHmm}.sql"
            };
            if (sfd.ShowDialog() != DialogResult.OK) return;

            try
            {
                Cursor = Cursors.WaitCursor;
                string passArg = string.IsNullOrEmpty(DbConfig.Password) ? "" : $"-p\"{DbConfig.Password}\"";
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = mysqldumpPath,
                    Arguments = $"-h {DbConfig.Server} -P {DbConfig.Port} -u {DbConfig.UserId} {passArg} --routines --single-transaction \"{DbConfig.Database}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = System.Text.Encoding.UTF8
                };

                using var proc = System.Diagnostics.Process.Start(psi);
                if (proc == null)
                {
                    MessageBox.Show("No se pudo iniciar mysqldump.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                string sqlOutput = proc.StandardOutput.ReadToEnd();
                string errOutput = proc.StandardError.ReadToEnd();
                proc.WaitForExit();

                if (proc.ExitCode != 0 || string.IsNullOrWhiteSpace(sqlOutput))
                {
                    MessageBox.Show($"No se pudo generar el respaldo.\n{errOutput}", "Error de Respaldo", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                System.IO.File.WriteAllText(sfd.FileName, sqlOutput, new System.Text.UTF8Encoding(false));
                MessageBox.Show($"Respaldo generado exitosamente en:\n{sfd.FileName}", "Respaldo Completo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"No se encontró mysqldump o falló el respaldo:\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void StartInactivityMonitor()
        {
            _lastActivityUtc = DateTime.UtcNow;
            _activityFilter = new InactivityMessageFilter(() => _lastActivityUtc = DateTime.UtcNow);
            Application.AddMessageFilter(_activityFilter);

            _inactivityTimer = new System.Windows.Forms.Timer { Interval = 15000 };
            _inactivityTimer.Tick += (s, e) =>
            {
                int limitMin = AppConfig.Current.InactivityLockMinutes;
                if (limitMin <= 0 || _isLockScreenOpen || this.IsDisposed) return;

                if ((DateTime.UtcNow - _lastActivityUtc).TotalMinutes >= limitMin)
                {
                    _isLockScreenOpen = true;
                    try
                    {
                        using var lockDlg = new LockScreenDialog();
                        if (lockDlg.ShowDialog(this) != DialogResult.OK || !lockDlg.Unlocked || lockDlg.SwitchUserRequested)
                        {
                            UserRequestedLogout = true;
                            AuthService.Logout();
                            this.Close();
                            return;
                        }
                        _lastActivityUtc = DateTime.UtcNow;
                    }
                    finally
                    {
                        _isLockScreenOpen = false;
                    }
                }
            };
            _inactivityTimer.Start();

            _sessionCheckTimer = new System.Windows.Forms.Timer { Interval = 5000 };
            _sessionCheckTimer.Tick += (s, e) =>
            {
                if (this.IsDisposed || UserRequestedLogout) return;
                if (!AuthService.IsCurrentSessionActive())
                {
                    _sessionCheckTimer?.Stop();
                    _inactivityTimer?.Stop();
                    UserRequestedLogout = true;
                    AuthService.Logout();
                    MessageBox.Show(
                        "Tu sesión fue cerrada de forma remota por un administrador.",
                        "Sesión Cerrada",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    this.Close();
                }
            };
            _sessionCheckTimer.Start();

            this.FormClosed += (s, e) =>
            {
                _sessionCheckTimer?.Stop();
                _sessionCheckTimer?.Dispose();
                _inactivityTimer?.Stop();
                _inactivityTimer?.Dispose();
                if (_activityFilter != null)
                    Application.RemoveMessageFilter(_activityFilter);
            };
        }

        private void ShowPendingTransfersAlertIfAny()
        {
            if (_currentUser == null) return;
            bool isCajero = _currentUser.Role?.Equals("cajero", StringComparison.OrdinalIgnoreCase) == true;
            if (isCajero) return;

            try
            {
                bool isSuperAdmin = _currentUser.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;
                var svc = new BranchTransferService();
                var pending = svc.GetPendingTransfers(isSuperAdmin ? null : _currentBranch);
                if (pending.Count == 0) return;

                using var dlg = new PendingTransfersAlertDialog(pending);
                dlg.ShowDialog(this);
                if (dlg.GoToTransfersRequested)
                {
                    _transferView.CurrentBranch = _currentBranch;
                    _transferView.LoadTransfers();
                    ShowView(_transferView, _menuTransfers, "Traslados");
                }
            }
            catch
            {
                // No interrumpir el inicio si hay un fallo temporal de red
            }
        }

        private sealed class InactivityMessageFilter : IMessageFilter
        {
            private readonly Action _onActivity;
            public InactivityMessageFilter(Action onActivity) => _onActivity = onActivity;

            public bool PreFilterMessage(ref Message m)
            {
                // Teclado o movimiento/clic de ratón
                if (m.Msg == 0x0100 || m.Msg == 0x0200 || m.Msg == 0x0201 || m.Msg == 0x0204 || m.Msg == 0x020A)
                    _onActivity();
                return false;
            }
        }
    }
}
