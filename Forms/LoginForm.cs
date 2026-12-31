using System;
using System.Drawing;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Forms
{
    public class LoginForm : Form
    {
        private readonly AuthService _authService = new();

        private TextBox txtUser = null!;
        private TextBox txtPassword = null!;
        private Button btnTogglePass = null!;
        private Button btnLogin = null!;
        private Button btnExit = null!;
        private Panel pnlError = null!;
        private Label lblStatus = null!;
        private StatusStrip statusStrip = null!;
        private ToolStripStatusLabel lblDbStatus = null!;
        private CheckBox? chkAdminMode;
        private bool _showPassword;

        public User? AuthenticatedUser { get; private set; }
        public bool AdminModeRequested { get; private set; }

        public LoginForm()
        {
            InitializeComponent();
            this.Shown += async (s, e) =>
            {
                this.BringToFront();
                this.Activate();
                txtUser.Focus();
                await CheckDbStatusAsync();
            };
        }

        private void InitializeComponent()
        {
            string brandName = string.IsNullOrWhiteSpace(AppConfig.Current.BusinessName)
                ? "Soleipharma"
                : AppConfig.Current.BusinessName.Trim();
            string branchName = string.IsNullOrWhiteSpace(AppConfig.Current.BranchName)
                ? "Principal"
                : AppConfig.Current.BranchName.Trim();
            bool isPos = string.Equals(AppConfig.AppFolderName, "SoleipharmaPOS", StringComparison.OrdinalIgnoreCase);

            var ver = (Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly()).GetName().Version;
            string verText = ver != null ? $"v{ver.Major}.{ver.Minor}.{Math.Max(0, ver.Build)}" : "v1.0.0";

            this.Text = isPos ? $"{brandName} POS — Iniciar Sesión" : $"{brandName} — Iniciar Sesión";
            this.AutoScaleMode = AutoScaleMode.Dpi;
            this.ClientSize = new Size(470, isPos ? 445 : 415);
            this.MinimumSize = new Size(440, isPos ? 415 : 390);
            try { this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            // 1. Encabezado responsivo con TableLayoutPanel
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.FromArgb(15, 23, 42)
            };

            var tlpHeader = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 2,
                Padding = new Padding(24, 14, 24, 12),
                BackColor = Color.FromArgb(15, 23, 42)
            };
            tlpHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tlpHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tlpHeader.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlpHeader.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var lblLogo = new Label
            {
                Text = isPos ? $"{brandName.ToUpperInvariant()} POS" : brandName.ToUpperInvariant(),
                Font = new Font("Segoe UI", 15.5f, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Margin = new Padding(0, 0, 8, 2)
            };

            var lblSubtitle = new Label
            {
                Text = isPos ? "Punto de Venta • Control de Acceso" : "Trastienda e Inventario • Control de Acceso",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(148, 163, 184),
                AutoSize = true,
                Margin = new Padding(0, 2, 0, 0)
            };

            var lblVer = new Label
            {
                Text = verText,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(191, 219, 254),
                BackColor = Color.FromArgb(30, 58, 138),
                Padding = new Padding(8, 4, 8, 4),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                AutoSize = true,
                Margin = new Padding(0, 4, 0, 0)
            };

            tlpHeader.Controls.Add(lblLogo, 0, 0);
            tlpHeader.Controls.Add(lblVer, 1, 0);
            tlpHeader.Controls.Add(lblSubtitle, 0, 1);
            tlpHeader.SetColumnSpan(lblSubtitle, 2);

            var pnlAccent = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 3,
                BackColor = Color.FromArgb(37, 99, 235)
            };

            pnlHeader.Controls.Add(tlpHeader);
            pnlHeader.Controls.Add(pnlAccent);

            // 2. Footer StatusStrip nativo
            statusStrip = new StatusStrip
            {
                Dock = DockStyle.Bottom,
                RenderMode = ToolStripRenderMode.System,
                SizingGrip = false,
                Font = new Font("Segoe UI", 8.8f)
            };
            var lblBranch = new ToolStripStatusLabel($"Sucursal: {branchName}")
            {
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };
            var lblSep = new ToolStripStatusLabel("|") { ForeColor = Color.FromArgb(148, 163, 184) };
            lblDbStatus = new ToolStripStatusLabel("● Verificando...")
            {
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(217, 119, 6),
                Spring = true,
                TextAlign = ContentAlignment.MiddleLeft
            };
            statusStrip.Items.AddRange(new ToolStripItem[] { lblBranch, lblSep, lblDbStatus });

            // 3. Cuerpo responsivo con TableLayoutPanel
            var tlpBody = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 7,
                Padding = new Padding(28, 18, 28, 14),
                BackColor = Color.White
            };
            tlpBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tlpBody.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Label Usuario
            tlpBody.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Input Usuario
            tlpBody.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Label Password
            tlpBody.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Input Password
            tlpBody.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Check Modo Admin (POS)
            tlpBody.RowStyles.Add(new RowStyle(SizeType.Percent, 100f)); // Error / Espacio
            tlpBody.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Botones

            var lblUser = new Label
            {
                Text = "Usuario o Correo Electrónico",
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Margin = new Padding(0, 0, 0, 6)
            };

            txtUser = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10.5f),
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = Color.FromArgb(15, 23, 42),
                PlaceholderText = "Ingrese su usuario...",
                Margin = new Padding(6, 5, 6, 5)
            };
            txtUser.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    txtPassword.Focus();
                }
            };
            var pnlUserBox = CreateInputBox(txtUser);

            var lblPass = new Label
            {
                Text = "Contraseña",
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Margin = new Padding(0, 12, 0, 6)
            };

            txtPassword = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10.5f),
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = Color.FromArgb(15, 23, 42),
                PasswordChar = '●',
                PlaceholderText = "Ingrese su contraseña...",
                Margin = new Padding(6, 5, 6, 5)
            };
            txtPassword.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    AttemptLogin();
                }
            };

            btnTogglePass = new Button
            {
                Text = "Mostrar",
                AutoSize = true,
                MinimumSize = new Size(76, 28),
                Dock = DockStyle.Fill,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139),
                BackColor = Color.FromArgb(248, 250, 252),
                Cursor = Cursors.Hand,
                TabStop = false,
                Margin = new Padding(0, 2, 4, 2)
            };
            btnTogglePass.FlatAppearance.BorderSize = 0;
            btnTogglePass.FlatAppearance.MouseOverBackColor = Color.FromArgb(226, 232, 240);
            btnTogglePass.Click += (s, e) =>
            {
                _showPassword = !_showPassword;
                txtPassword.PasswordChar = _showPassword ? '\0' : '●';
                btnTogglePass.Text = _showPassword ? "Ocultar" : "Mostrar";
                txtPassword.Focus();
            };

            var pnlPassBox = CreateInputBox(txtPassword, btnTogglePass);

            pnlError = new Panel
            {
                Dock = DockStyle.Top,
                Height = 40,
                BackColor = Color.FromArgb(254, 242, 242),
                Visible = false,
                Margin = new Padding(0, 10, 0, 6)
            };
            pnlError.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(252, 165, 165));
                e.Graphics.DrawRectangle(pen, 0, 0, pnlError.Width - 1, pnlError.Height - 1);
            };

            lblStatus = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = Color.FromArgb(185, 28, 28),
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter
            };
            pnlError.Controls.Add(lblStatus);

            var tlpButtons = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0, 8, 0, 0)
            };
            tlpButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
            tlpButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68f));
            tlpButtons.RowStyles.Add(new RowStyle(SizeType.Absolute, 42f));

            btnExit = new Button
            {
                Text = "Salir",
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                Font = new Font("Segoe UI", 9.8f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                DialogResult = DialogResult.Cancel,
                Margin = new Padding(0, 0, 10, 0)
            };
            btnExit.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnExit.Click += (s, e) => { this.DialogResult = DialogResult.Cancel; this.Close(); };

            btnLogin = new Button
            {
                Text = "Iniciar Sesión",
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(0)
            };
            btnLogin.FlatAppearance.BorderSize = 0;
            btnLogin.FlatAppearance.MouseOverBackColor = Color.FromArgb(29, 78, 216);
            btnLogin.Click += (s, e) => AttemptLogin();

            tlpButtons.Controls.Add(btnExit, 0, 0);
            tlpButtons.Controls.Add(btnLogin, 1, 0);

            if (isPos)
            {
                chkAdminMode = new CheckBox
                {
                    Text = "Ingresar en Modo Administrativo (sin ventas)",
                    AutoSize = true,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(30, 58, 138),
                    Margin = new Padding(0, 10, 0, 2),
                    Cursor = Cursors.Hand
                };
                tlpBody.Controls.Add(chkAdminMode, 0, 4);
            }

            tlpBody.Controls.Add(lblUser, 0, 0);
            tlpBody.Controls.Add(pnlUserBox, 0, 1);
            tlpBody.Controls.Add(lblPass, 0, 2);
            tlpBody.Controls.Add(pnlPassBox, 0, 3);
            tlpBody.Controls.Add(pnlError, 0, 5);
            tlpBody.Controls.Add(tlpButtons, 0, 6);

            this.Controls.Add(tlpBody);
            this.Controls.Add(pnlHeader);
            this.Controls.Add(statusStrip);
            this.CancelButton = btnExit;
        }

        private static Panel CreateInputBox(TextBox innerTextBox, Button? rightButton = null)
        {
            var container = new Panel
            {
                Dock = DockStyle.Top,
                Height = 40,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(8, 5, 4, 5),
                Margin = new Padding(0)
            };

            bool focused = false;
            container.Paint += (s, e) =>
            {
                var borderColor = focused ? Color.FromArgb(37, 99, 235) : Color.FromArgb(203, 213, 225);
                using var pen = new Pen(borderColor, focused ? 1.5f : 1f);
                e.Graphics.DrawRectangle(pen, 0, 0, container.Width - 1, container.Height - 1);
            };

            innerTextBox.Enter += (s, e) => { focused = true; container.Invalidate(); };
            innerTextBox.Leave += (s, e) => { focused = false; container.Invalidate(); };
            container.Click += (s, e) => innerTextBox.Focus();

            var tlp = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = rightButton != null ? 2 : 1,
                RowCount = 1,
                BackColor = Color.FromArgb(248, 250, 252)
            };
            tlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            if (rightButton != null)
                tlp.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            tlp.Controls.Add(innerTextBox, 0, 0);
            if (rightButton != null)
                tlp.Controls.Add(rightButton, 1, 0);

            container.Controls.Add(tlp);
            return container;
        }

        private async Task CheckDbStatusAsync()
        {
            bool ok = await Task.Run(() => DbConfig.TestConnection(out _));
            if (this.IsDisposed || !this.IsHandleCreated) return;
            if (ok)
            {
                lblDbStatus.Text = "● Conectada";
                lblDbStatus.ForeColor = Color.FromArgb(16, 185, 129);
            }
            else
            {
                lblDbStatus.Text = "● Desconectada";
                lblDbStatus.ForeColor = Color.FromArgb(239, 68, 68);
            }
        }

        private void AttemptLogin()
        {
            pnlError.Visible = false;
            lblStatus.Text = string.Empty;
            btnLogin.Enabled = false;
            btnLogin.Text = "Verificando...";

            try
            {
                var result = _authService.Authenticate(txtUser.Text, txtPassword.Text);
                if (result.success && result.user != null)
                {
                    if (chkAdminMode != null && chkAdminMode.Checked)
                    {
                        string role = result.user.Role?.ToLowerInvariant() ?? "";
                        if (role != "admin" && role != "superadmin")
                        {
                            lblStatus.Text = "El Modo Administrativo requiere credenciales de Administrador o Superadmin.";
                            pnlError.Visible = true;
                            txtPassword.SelectAll();
                            txtPassword.Focus();
                            return;
                        }
                        AdminModeRequested = true;
                    }
                    else
                    {
                        AdminModeRequested = false;
                    }

                    AuthenticatedUser = result.user;
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
                else
                {
                    lblStatus.Text = result.message;
                    pnlError.Visible = true;
                    txtPassword.SelectAll();
                    txtPassword.Focus();
                }
            }
            finally
            {
                btnLogin.Enabled = true;
                btnLogin.Text = "Iniciar Sesión";
            }
        }
    }
}
