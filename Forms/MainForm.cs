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

        private ToolStripMenuItem _itemRetiros = null!;
        private ToolStripMenuItem _itemSubdepositos = null!;
        private ToolStripMenuItem _itemBusinessSettings = null!;
        private ToolStripMenuItem _itemBackupDb = null!;
        private ToolStripMenuItem _itemDbSettings = null!;
        private ToolStripMenuItem _itemEntradaBonif = null!;
        private ToolStripMenuItem _itemCaja = null!;
        private ToolStripMenuItem _itemCierrePorCajero = null!;
        private ToolStripMenuItem _itemRepInv = null!;
        private ToolStripMenuItem _itemValInv = null!;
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
        private InventoryValuationReportControl _inventoryValuationView = null!;
        private GoodsEntryKardexControl _entryKardexReportView = null!;
        private SubdepositsControl _subdepositsView = null!;
        private AuditLogControl _auditLogView = null!;

        private string _currentBranch = "Principal";
        private bool? _lastDbConnected = null;
        private bool _checkingDb = false;
        private System.Windows.Forms.Timer? _dbMonitorTimer;
        private System.Windows.Forms.Timer? _inactivityTimer;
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
            this.Size = new Size(1300, 800);
            try { this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            this.StartPosition = FormStartPosition.CenterScreen;
            this.MinimumSize = new Size(1024, 600);
            this.BackColor = Color.FromArgb(240, 244, 248);
            this.Font = new Font("Segoe UI", 9.5f);

            // 1. Panel Superior (Header con FlowLayout Izquierdo y Derecho)
            pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 54,
                BackColor = Color.White,
                Padding = new Padding(12, 8, 12, 8)
            };

            var flpLeft = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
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
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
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

            pnlHeader.Controls.Add(flpLeft);
            pnlHeader.Controls.Add(flpRight);

            // 2. Barra de Opciones Nativa de Windows Forms (MenuStrip)
            menuMain = new MenuStrip
            {
                Dock = DockStyle.Top,
                RenderMode = ToolStripRenderMode.System,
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

            _menuArchivo.DropDownItems.AddRange(new ToolStripItem[]
            {
                _itemRetiros,
                _itemSubdepositos,
                new ToolStripSeparator(),
                _itemBusinessSettings,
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
            _itemCaja.DropDownItems.Add(_itemCierrePorCajero);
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
            _itemRepInv.DropDownItems.Add(_itemControlEntradas);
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

            menuMain.Items.AddRange(new ToolStripItem[]
            {
                _menuArchivo, _menuOrders, _menuGoodsEntry, _menuTransfers, _menuInventoryCount, _menuInventario, _menuReportes, _menuUsers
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
                BackColor = Color.FromArgb(226, 232, 240)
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
            _inventoryValuationView = new InventoryValuationReportControl();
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

                    _itemRetiros.Available = showRetiros;
                    _itemSubdepositos.Available = showSubdep;
                    _itemBusinessSettings.Available = showNegocio;
                    _itemBackupDb.Available = showRespaldo;
                    _itemDbSettings.Available = showMysql;
                    _menuArchivo.Available = showRetiros || showSubdep || showNegocio || showRespaldo || showMysql;

                    bool showOrders = _currentUser.HasPermission("pedidos");
                    bool showEntries = _currentUser.HasPermission("entradas");
                    bool showTransfers = _currentUser.HasPermission("traslados");
                    bool showCount = _currentUser.HasPermission("conteo");

                    _menuOrders.Available = showOrders;
                    _menuGoodsEntry.Available = showEntries;
                    _itemEntradaBonif.Available = AppConfig.Current.EnableBonusEntries;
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
            pnlContent.Controls.Add(view);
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
            _inventoryValuationView.CurrentBranch = _currentBranch;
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

        private void ApplyBusinessProfileToApp()
        {
            if (_itemEntradaBonif != null)
                _itemEntradaBonif.Available = AppConfig.Current.EnableBonusEntries;
            _inventoryView?.ApplyUserPermissions(_currentUser);
            _goodsEntryView?.ApplyBusinessProfile();
            _bonusEntryView?.ApplyBusinessProfile();
        }

        private void ShowBusinessSettingsDialog(Label lblBrand)
        {
            using var auth = new AdminAuthorizationDialog(requireSuperAdmin: false);
            if (auth.ShowDialog() != DialogResult.OK) return;

            using var dlg = new Form
            {
                Text = "Configuración del Negocio",
                ClientSize = new Size(600, 680),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };

            var tlp = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                Padding = new Padding(22, 16, 22, 16),
                AutoScroll = true
            };
            tlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
            tlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));

            Panel MakeField(string labelText, Control input, Color? labelColor = null, bool bold = false)
            {
                var p = new Panel { Dock = DockStyle.Fill, Height = 56, Margin = new Padding(0, 0, 8, 4) };
                var lbl = new Label
                {
                    Text = labelText,
                    Dock = DockStyle.Top,
                    Height = 22,
                    Font = new Font("Segoe UI", 9f, bold ? FontStyle.Bold : FontStyle.Regular),
                    ForeColor = labelColor ?? Color.FromArgb(30, 41, 59)
                };
                input.Dock = DockStyle.Top;
                p.Controls.Add(input);
                p.Controls.Add(lbl);
                return p;
            }

            var txtName = new TextBox { Text = string.IsNullOrWhiteSpace(AppConfig.Current.BusinessName) ? "SOLEIPHARMA" : AppConfig.Current.BusinessName };
            var pName = MakeField("Nombre Comercial (*):", txtName, bold: true);
            tlp.Controls.Add(pName, 0, 0);
            tlp.SetColumnSpan(pName, 2);

            var cboType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            cboType.Items.AddRange(new object[]
            {
                "Farmacia",
                "Veterinaria",
                "Comedor / Restaurante",
                "Tienda de Ropa / Calzado",
                "Tienda General / Ferretería"
            });
            int typeIdx = cboType.FindStringExact(AppConfig.Current.BusinessType ?? "Farmacia");
            cboType.SelectedIndex = typeIdx >= 0 ? typeIdx : 0;
            tlp.Controls.Add(MakeField("Giro / Tipo de Negocio:", cboType, Color.FromArgb(30, 58, 138), true), 0, 1);

            // Impuesto: Nombre + % lado a lado sin solapamiento
            var pnlTax = new Panel { Dock = DockStyle.Fill, Height = 56, Margin = new Padding(4, 0, 0, 4) };
            var tblTax = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
            tblTax.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
            tblTax.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
            var txtTaxName = new TextBox { Text = string.IsNullOrWhiteSpace(AppConfig.Current.TaxName) ? "IVA" : AppConfig.Current.TaxName };
            var nudTaxPct = new NumericUpDown { Minimum = 0, Maximum = 30, DecimalPlaces = 1, Value = Math.Clamp(AppConfig.Current.DefaultTaxPercent, 0m, 30m) };
            tblTax.Controls.Add(MakeField("Impuesto:", txtTaxName, bold: true), 0, 0);
            tblTax.Controls.Add(MakeField("% Imp.:", nudTaxPct, bold: true), 1, 0);
            pnlTax.Controls.Add(tblTax);
            tlp.Controls.Add(pnlTax, 1, 1);

            var lblUnitsPreview = new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                MaximumSize = new Size(540, 0),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Italic),
                ForeColor = Color.FromArgb(37, 99, 235),
                Margin = new Padding(0, 0, 0, 6)
            };
            Action updateUnitsPreview = () =>
            {
                var units = BusinessProfileHelper.GetUnitsForBusinessType(cboType.SelectedItem?.ToString());
                lblUnitsPreview.Text = $"Unidades dinámicas para este giro: {string.Join(", ", units)}";
            };
            updateUnitsPreview();
            tlp.Controls.Add(lblUnitsPreview, 0, 2);
            tlp.SetColumnSpan(lblUnitsPreview, 2);

            var chkBatches = new CheckBox
            {
                Text = "Controlar Lotes y Fechas de Vencimiento",
                AutoSize = true,
                Checked = AppConfig.Current.EnableBatchesAndExpiry,
                Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
                Margin = new Padding(0, 2, 0, 4)
            };
            tlp.Controls.Add(chkBatches, 0, 3);
            tlp.SetColumnSpan(chkBatches, 2);

            var chkBonus = new CheckBox
            {
                Text = "Habilitar Entradas por Bonificación",
                AutoSize = true,
                Checked = AppConfig.Current.EnableBonusEntries,
                Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
                Margin = new Padding(0, 0, 0, 8)
            };
            tlp.Controls.Add(chkBonus, 0, 4);
            tlp.SetColumnSpan(chkBonus, 2);

            cboType.SelectedIndexChanged += (s, e) =>
            {
                string sel = cboType.SelectedItem?.ToString() ?? "Farmacia";
                if (sel == "Farmacia" || sel == "Veterinaria")
                {
                    chkBatches.Checked = true;
                    chkBonus.Checked = true;
                }
                else if (sel == "Tienda de Ropa / Calzado" || sel == "Comedor / Restaurante")
                {
                    chkBatches.Checked = false;
                    chkBonus.Checked = false;
                }
                else
                {
                    chkBatches.Checked = false;
                    chkBonus.Checked = true;
                }
                updateUnitsPreview();
            };

            var txtRuc = new TextBox { Text = AppConfig.Current.BusinessRuc ?? "" };
            var txtPhone = new TextBox { Text = AppConfig.Current.BusinessPhone ?? "" };
            tlp.Controls.Add(MakeField("RUC / ID Fiscal:", txtRuc), 0, 5);
            tlp.Controls.Add(MakeField("Teléfono:", txtPhone), 1, 5);

            var txtAsfc = new TextBox { Text = AppConfig.Current.BusinessAsfc ?? "", PlaceholderText = "Ej: ASFC-00-00000000" };
            var pAsfc = MakeField("ASFC / Registro Fiscal:", txtAsfc);
            tlp.Controls.Add(pAsfc, 0, 6);
            tlp.SetColumnSpan(pAsfc, 2);

            var txtAddr = new TextBox { Text = AppConfig.Current.BusinessAddress ?? "" };
            var pAddr = MakeField("Dirección:", txtAddr);
            tlp.Controls.Add(pAddr, 0, 7);
            tlp.SetColumnSpan(pAddr, 2);

            var pnlLogoWrap = new Panel { Dock = DockStyle.Fill, Height = 62, Margin = new Padding(0, 0, 0, 4) };
            var lblLogo = new Label { Text = "Logo del Negocio (para reportes):", Dock = DockStyle.Top, Height = 22 };
            var tblLogo = new TableLayoutPanel { Dock = DockStyle.Top, Height = 34, ColumnCount = 3 };
            tblLogo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tblLogo.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92f));
            tblLogo.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84f));
            var txtLogo = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, Text = AppConfig.Current.BusinessLogoPath ?? "", Margin = new Padding(0, 3, 6, 0) };
            var btnBrowseLogo = new Button { Text = "Elegir...", Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(241, 245, 249), Margin = new Padding(0, 1, 6, 1) };
            var btnClearLogo = new Button { Text = "Quitar", Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(254, 242, 242), ForeColor = Color.FromArgb(220, 38, 38), Margin = new Padding(0, 1, 0, 1) };
            btnBrowseLogo.Click += (s, e) =>
            {
                using var ofd = new OpenFileDialog
                {
                    Title = "Seleccionar logo del negocio",
                    Filter = "Imágenes (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp"
                };
                if (ofd.ShowDialog() == DialogResult.OK)
                    txtLogo.Text = ofd.FileName;
            };
            btnClearLogo.Click += (s, e) => txtLogo.Clear();
            tblLogo.Controls.Add(txtLogo, 0, 0);
            tblLogo.Controls.Add(btnBrowseLogo, 1, 0);
            tblLogo.Controls.Add(btnClearLogo, 2, 0);
            pnlLogoWrap.Controls.Add(tblLogo);
            pnlLogoWrap.Controls.Add(lblLogo);
            tlp.Controls.Add(pnlLogoWrap, 0, 8);
            tlp.SetColumnSpan(pnlLogoWrap, 2);

            var cboCurr = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            int selCurr = 0;
            foreach (var c in AppConfig.AvailableCurrencies)
            {
                int idx = cboCurr.Items.Add(c);
                if (c.Code.Equals(AppConfig.Current.CurrencyCode, StringComparison.OrdinalIgnoreCase))
                    selCurr = idx;
            }
            if (cboCurr.Items.Count > 0) cboCurr.SelectedIndex = selCurr;

            var nudLockMin = new NumericUpDown
            {
                Minimum = 0,
                Maximum = 240,
                Value = Math.Clamp(AppConfig.Current.InactivityLockMinutes, 0, 240)
            };
            tlp.Controls.Add(MakeField("Moneda del Sistema:", cboCurr, bold: true), 0, 9);
            tlp.Controls.Add(MakeField("Bloqueo Inactividad (min):", nudLockMin, bold: true), 1, 9);

            var lblHint = new Label
            {
                Text = "Los cambios aplican de inmediato a menús, entradas, inventario, boletas y reportes. (0 min = sin bloqueo)",
                Dock = DockStyle.Fill,
                MaximumSize = new Size(540, 0),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Italic),
                ForeColor = Color.FromArgb(100, 116, 139),
                Margin = new Padding(0, 4, 0, 10)
            };
            tlp.Controls.Add(lblHint, 0, 10);
            tlp.SetColumnSpan(lblHint, 2);

            var btnSave = new Button
            {
                Text = "Guardar Configuración",
                Dock = DockStyle.Top,
                Height = 42,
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
                AppConfig.Current.BusinessType = cboType.SelectedItem?.ToString() ?? "Farmacia";
                AppConfig.Current.EnableBatchesAndExpiry = chkBatches.Checked;
                AppConfig.Current.EnableBonusEntries = chkBonus.Checked;
                AppConfig.Current.TaxName = string.IsNullOrWhiteSpace(txtTaxName.Text) ? "IVA" : txtTaxName.Text.Trim();
                AppConfig.Current.DefaultTaxPercent = nudTaxPct.Value;
                AppConfig.Current.BusinessLogoPath = txtLogo.Text.Trim();
                AppConfig.Current.BusinessRuc = txtRuc.Text.Trim();
                AppConfig.Current.BusinessAsfc = txtAsfc.Text.Trim();
                AppConfig.Current.BusinessPhone = txtPhone.Text.Trim();
                AppConfig.Current.BusinessAddress = txtAddr.Text.Trim();
                AppConfig.Current.InactivityLockMinutes = (int)nudLockMin.Value;
                if (cboCurr.SelectedItem is CurrencyOption opt)
                {
                    AppConfig.Current.CurrencyCode = opt.Code;
                    AppConfig.Current.CurrencySymbol = opt.Symbol;
                }
                AppConfig.Save();

                lblBrand.Text = bName.ToUpperInvariant();
                this.Text = $"{GetBrandName()} - {_activeViewTitle}";
                ApplyBusinessProfileToApp();
                MessageBox.Show("Configuración del negocio guardada correctamente.", "Éxito", MessageBoxButtons.OK, MessageBoxIcon.Information);
                dlg.Close();
            };
            tlp.Controls.Add(btnSave, 0, 11);
            tlp.SetColumnSpan(btnSave, 2);

            dlg.Controls.Add(tlp);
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
                        lockDlg.ShowDialog(this);
                        if (lockDlg.SwitchUserRequested)
                        {
                            UserRequestedLogout = true;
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

            this.FormClosed += (s, e) =>
            {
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
