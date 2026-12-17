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
        private bool _showPassword;

        public User? AuthenticatedUser { get; private set; }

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
            var ver = Assembly.GetExecutingAssembly().GetName().Version;
            string verText = ver != null ? $"v{ver.Major}.{ver.Minor}.{ver.Build}" : "v1.0.0";

            this.Text = $"{brandName} — Iniciar Sesión";
            this.ClientSize = new Size(460, 420);
            try { this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            // 1. Encabezado elegante
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 86,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(28, 16, 28, 12)
            };

            var pnlAccent = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 3,
                BackColor = Color.FromArgb(37, 99, 235)
            };

            var lblLogo = new Label
            {
                Text = brandName.ToUpperInvariant(),
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(28, 16),
                AutoSize = true
            };

            var lblSubtitle = new Label
            {
                Text = "Trastienda e Inventario • Control de Acceso",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(30, 48),
                AutoSize = true
            };

            var lblVer = new Label
            {
                Text = verText,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(191, 219, 254),
                BackColor = Color.FromArgb(30, 58, 138),
                Padding = new Padding(8, 3, 8, 3),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                AutoSize = true
            };
            pnlHeader.Controls.AddRange(new Control[] { lblLogo, lblSubtitle, lblVer, pnlAccent });
            pnlHeader.Resize += (s, e) =>
            {
                lblVer.Location = new Point(pnlHeader.Width - lblVer.Width - 24, 20);
            };
            lblVer.Location = new Point(460 - 76, 20);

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
                ForeColor = Color.FromArgb(217, 119, 6)
            };
            statusStrip.Items.AddRange(new ToolStripItem[] { lblBranch, lblSep, lblDbStatus });

            // 3. Cuerpo limpio con campos con borde sutil
            var pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(32, 22, 32, 14),
                BackColor = Color.White
            };

            var lblUser = new Label
            {
                Text = "Usuario o Correo Electrónico",
                Location = new Point(32, 22),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85)
            };

            txtUser = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Location = new Point(12, 10),
                Width = 372,
                Font = new Font("Segoe UI", 10.5f),
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = Color.FromArgb(15, 23, 42),
                PlaceholderText = "Ingrese su usuario..."
            };
            txtUser.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    txtPassword.Focus();
                }
            };
            var pnlUserBox = CreateInputBox(new Point(32, 46), 396, txtUser);

            var lblPass = new Label
            {
                Text = "Contraseña",
                Location = new Point(32, 100),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85)
            };

            txtPassword = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Location = new Point(12, 10),
                Width = 298,
                Font = new Font("Segoe UI", 10.5f),
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = Color.FromArgb(15, 23, 42),
                PasswordChar = '●',
                PlaceholderText = "Ingrese su contraseña..."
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
                Location = new Point(316, 6),
                Size = new Size(74, 28),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139),
                BackColor = Color.FromArgb(248, 250, 252),
                Cursor = Cursors.Hand,
                TabStop = false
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

            var pnlPassBox = CreateInputBox(new Point(32, 124), 396, txtPassword, btnTogglePass);

            pnlError = new Panel
            {
                Location = new Point(32, 176),
                Size = new Size(396, 40),
                BackColor = Color.FromArgb(254, 242, 242),
                Visible = false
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

            btnExit = new Button
            {
                Text = "Salir",
                Location = new Point(32, 232),
                Size = new Size(116, 42),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                Font = new Font("Segoe UI", 9.8f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                DialogResult = DialogResult.Cancel
            };
            btnExit.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnExit.Click += (s, e) => { this.DialogResult = DialogResult.Cancel; this.Close(); };

            btnLogin = new Button
            {
                Text = "Iniciar Sesión",
                Location = new Point(158, 232),
                Size = new Size(270, 42),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnLogin.FlatAppearance.BorderSize = 0;
            btnLogin.FlatAppearance.MouseOverBackColor = Color.FromArgb(29, 78, 216);
            btnLogin.Click += (s, e) => AttemptLogin();

            pnlBody.Controls.AddRange(new Control[]
            {
                lblUser, pnlUserBox, lblPass, pnlPassBox, pnlError, btnExit, btnLogin
            });

            this.Controls.Add(pnlBody);
            this.Controls.Add(pnlHeader);
            this.Controls.Add(statusStrip);
            this.CancelButton = btnExit;
        }

        private static Panel CreateInputBox(Point location, int width, TextBox innerTextBox, Button? rightButton = null)
        {
            var container = new Panel
            {
                Location = location,
                Size = new Size(width, 40),
                BackColor = Color.FromArgb(248, 250, 252)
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

            container.Controls.Add(innerTextBox);
            if (rightButton != null)
                container.Controls.Add(rightButton);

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
