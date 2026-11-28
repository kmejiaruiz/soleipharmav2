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

        private FlowLayoutPanel pnlNavRibbon = null!;
        private Panel pnlHeader = null!;
        private Panel pnlContent = null!;

        private ComboBox cboBranches = null!;
        private Label lblDbStatus = null!;
        private Button btnReconnect = null!;
        private Label lblUserInfo = null!;
        private Button btnLogout = null!;

        private Button btnNavOrders = null!;
        private Button btnNavGoodsEntry = null!;
        private Button btnNavTransfers = null!;
        private Button btnNavInventoryCount = null!;
        private Button btnNavUsers = null!;
        private Button btnNavDbSettings = null!;

        private ProductOrderControl _orderView = null!;
        private GoodsEntryControl _goodsEntryView = null!;
        private BranchTransferControl _transferView = null!;
        private InventoryCountControl _inventoryCountView = null!;
        private UsersControl _usersView = null!;

        private string _currentBranch = "Principal";

        public bool UserRequestedLogout { get; private set; } = false;

        public MainForm(User? user = null)
        {
            _currentUser = user ?? AuthService.CurrentUser;
            InitializeComponent();
            CheckDbConnection();
            LoadBranches();
            ApplyUserPermissions();
            _orderView.LoadOrders();
            ShowView(_orderView, btnNavOrders);
        }

        private void InitializeComponent()
        {
            this.Text = "Soleipharma - Trastienda e Inventario";
            this.Size = new Size(1300, 800);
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
                Text = "SOLEIPHARMA",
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

            lblDbStatus = new Label
            {
                Text = "Conectando...",
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.Orange,
                Margin = new Padding(0, 7, 10, 0)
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
            btnReconnect.Click += (s, e) => {
                CheckDbConnection();
                LoadBranches();
                _goodsEntryView.LoadSuppliers();
                _goodsEntryView.LoadAppliedOrders();
                _orderView.LoadOrders();
            };

            flpLeft.Controls.AddRange(new Control[] { lblBrand, lblBranchTitle, cboBranches, lblDbStatus, btnReconnect });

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

            // 2. Cinta de Opciones Superior (solo nombres, horizontal)
            pnlNavRibbon = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.FromArgb(15, 23, 42),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(12, 4, 12, 4)
            };

            btnNavOrders = CreateNavButton("Pedidos a Proveedor");
            btnNavOrders.Click += (s, e) =>
            {
                _orderView.LoadOrders();
                ShowView(_orderView, btnNavOrders);
            };

            btnNavGoodsEntry = CreateNavButton("Entrada de Mercadería");
            btnNavGoodsEntry.Click += (s, e) =>
            {
                _goodsEntryView.LoadSuppliers();
                _goodsEntryView.LoadAppliedOrders();
                _goodsEntryView.LoadHistory();
                ShowView(_goodsEntryView, btnNavGoodsEntry);
            };

            btnNavTransfers = CreateNavButton("Traslados");
            btnNavTransfers.Click += (s, e) =>
            {
                _transferView.LoadTransfers();
                ShowView(_transferView, btnNavTransfers);
            };

            btnNavInventoryCount = CreateNavButton("Conteo por Sucursal");
            btnNavInventoryCount.Click += (s, e) =>
            {
                _inventoryCountView.LoadBranchProducts();
                ShowView(_inventoryCountView, btnNavInventoryCount);
            };

            btnNavUsers = CreateNavButton("Usuarios");
            btnNavUsers.Click += (s, e) =>
            {
                _usersView.InitializeFilters();
                ShowView(_usersView, btnNavUsers);
            };

            btnNavDbSettings = CreateNavButton("Conexión MySQL");
            btnNavDbSettings.Click += (s, e) => ShowDbSettingsDialog();

            pnlNavRibbon.Controls.AddRange(new Control[] {
                btnNavOrders, btnNavGoodsEntry, btnNavTransfers, btnNavInventoryCount, btnNavUsers, btnNavDbSettings
            });

            // 3. Panel Contenedor de Vistas (Content)
            pnlContent = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(245, 247, 250)
            };

            // Instanciar vistas de trastienda
            _orderView = new ProductOrderControl();
            _goodsEntryView = new GoodsEntryControl();
            _transferView = new BranchTransferControl();
            _inventoryCountView = new InventoryCountControl();
            _usersView = new UsersControl();

            this.Controls.Add(pnlContent);
            this.Controls.Add(pnlNavRibbon);
            this.Controls.Add(pnlHeader);
        }

        private void ApplyUserPermissions()
        {
            if (_currentUser != null)
            {
                bool isAdminOrSuper = _currentUser.Role?.Equals("admin", StringComparison.OrdinalIgnoreCase) == true ||
                                      _currentUser.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;
                btnNavUsers.Visible = isAdminOrSuper;

                if (!string.IsNullOrWhiteSpace(_currentUser.Branch))
                {
                    bool isSuperAdmin = _currentUser.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;
                    if (!isSuperAdmin)
                    {
                        int idx = cboBranches.FindStringExact(_currentUser.Branch);
                        if (idx >= 0)
                        {
                            cboBranches.SelectedIndex = idx;
                            cboBranches.Enabled = false;
                        }
                    }
                }
            }
        }

        private Button CreateNavButton(string text)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                Height = 34,
                Padding = new Padding(14, 0, 14, 0),
                Margin = new Padding(0, 1, 8, 0),
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.FromArgb(203, 213, 225),
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private void SetActiveButton(Button activeBtn)
        {
            foreach (Control c in pnlNavRibbon.Controls)
            {
                if (c is Button b)
                {
                    b.BackColor = Color.Transparent;
                    b.ForeColor = Color.FromArgb(203, 213, 225);
                }
            }
            activeBtn.BackColor = Color.FromArgb(37, 99, 235);
            activeBtn.ForeColor = Color.White;
        }

        private void ShowView(UserControl view, Button navBtn)
        {
            SetActiveButton(navBtn);
            pnlContent.Controls.Clear();
            view.Dock = DockStyle.Fill;
            pnlContent.Controls.Add(view);
        }

        private void CheckDbConnection()
        {
            bool ok = DbConfig.TestConnection(out string err);
            if (ok)
            {
                lblDbStatus.Text = "● BD Conectada";
                lblDbStatus.ForeColor = Color.FromArgb(16, 185, 129);
            }
            else
            {
                lblDbStatus.Text = "● BD Desconectada";
                lblDbStatus.ForeColor = Color.FromArgb(239, 68, 68);
            }
        }

        private void LoadBranches()
        {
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
                cboBranches.SelectedIndex = 0;
            }
            catch
            {
                if (cboBranches.Items.Count == 0)
                {
                    cboBranches.Items.Add("Principal");
                    cboBranches.SelectedIndex = 0;
                }
            }
        }

        private void CboBranches_SelectedIndexChanged(object? sender, EventArgs e)
        {
            _currentBranch = cboBranches.SelectedItem?.ToString() ?? "Principal";
            _orderView.CurrentBranch = _currentBranch;
            _goodsEntryView.CurrentBranch = _currentBranch;
            _transferView.CurrentBranch = _currentBranch;
            _inventoryCountView.CurrentBranch = _currentBranch;
            _usersView.CurrentBranch = _currentBranch;

            _orderView.LoadOrders();
            _goodsEntryView.LoadAppliedOrders();
            _goodsEntryView.LoadSuppliers();
            _goodsEntryView.LoadHistory();
            _transferView.LoadTransfers();
            _inventoryCountView.LoadBranchProducts();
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
                    MessageBox.Show("Error de conexión:\n" + err, "Fallo de Conexión", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            dlg.Controls.AddRange(new Control[] {
                lblHost, txtHost, lblPort, txtPort,
                lblDb, txtDb, lblUser, txtUser,
                lblPass, txtPass, btnSave
            });

            dlg.ShowDialog();
        }
    }
}
