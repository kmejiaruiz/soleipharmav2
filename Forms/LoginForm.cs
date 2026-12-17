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

            this.Text = $"{brandName} - Iniciar Sesión";
            this.ClientSize = new Size(460, 415);
            try { this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = SystemColors.Control;
            this.Font = new Font("Segoe UI", 9.5f);

            // 1. Header blanco igual que MainForm
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = Color.White,
                Padding = new Padding(20, 10, 20, 8)
            };

            var pnlAccent = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 2,
                BackColor = Color.FromArgb(37, 99, 235)
            };

            var lblLogo = new Label
            {
                Text = brandName.ToUpperInvariant(),
                Font = new Font("Segoe UI", 14.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(20, 10),
                AutoSize = true
            };

            var lblSubtitle = new Label
            {
                Text = "Trastienda e Inventario — Control de Acceso",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(22, 38),
                AutoSize = true
            };

            var lblVer = new Label
            {
                Text = verText,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(37, 99, 235),
                BackColor = Color.FromArgb(239, 246, 255),
                Padding = new Padding(6, 3, 6, 3),
                Location = new Point(384, 20),
                AutoSize = true
            };

            pnlHeader.Controls.AddRange(new Control[] { lblLogo, lblSubtitle, lblVer, pnlAccent });

            // 2. Footer StatusStrip nativo (igual que MainForm)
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

            // 3. Tarjeta central de credenciales
            var pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 16, 20, 12),
                BackColor = SystemColors.Control
            };

            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(20)
            };

            var lblUser = new Label
            {
                Text = "Usuario o Correo:",
                Location = new Point(22, 20),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };

            txtUser = new TextBox
            {
                Location = new Point(22, 44),
                Width = 374,
                Font = new Font("Segoe UI", 10f),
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

            var lblPass = new Label
            {
                Text = "Contraseña:",
                Location = new Point(22, 86),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };

            txtPassword = new TextBox
            {
                Location = new Point(22, 110),
                Width = 292,
                Font = new Font("Segoe UI", 10f),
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
                Location = new Point(320, 109),
                Size = new Size(76, 27),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                BackColor = Color.FromArgb(241, 245, 249),
                Cursor = Cursors.Hand,
                TabStop = false
            };
            btnTogglePass.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnTogglePass.Click += (s, e) =>
            {
                _showPassword = !_showPassword;
                txtPassword.PasswordChar = _showPassword ? '\0' : '●';
                btnTogglePass.Text = _showPassword ? "Ocultar" : "Mostrar";
                txtPassword.Focus();
            };

            pnlError = new Panel
            {
                Location = new Point(22, 150),
                Size = new Size(374, 42),
                BackColor = Color.FromArgb(254, 242, 242),
                BorderStyle = BorderStyle.FixedSingle,
                Visible = false
            };

            lblStatus = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = Color.FromArgb(185, 28, 28),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter
            };
            pnlError.Controls.Add(lblStatus);

            btnExit = new Button
            {
                Text = "✕ Salir",
                Location = new Point(22, 214),
                Size = new Size(118, 38),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                DialogResult = DialogResult.Cancel
            };
            btnExit.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnExit.Click += (s, e) => { this.DialogResult = DialogResult.Cancel; this.Close(); };

            btnLogin = new Button
            {
                Text = "✔ Iniciar Sesión",
                Location = new Point(150, 214),
                Size = new Size(246, 38),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.8f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnLogin.FlatAppearance.BorderSize = 0;
            btnLogin.Click += (s, e) => AttemptLogin();

            card.Controls.AddRange(new Control[]
            {
                lblUser, txtUser, lblPass, txtPassword, btnTogglePass, pnlError, btnExit, btnLogin
            });

            pnlBody.Controls.Add(card);

            this.Controls.Add(pnlBody);
            this.Controls.Add(pnlHeader);
            this.Controls.Add(statusStrip);
            this.CancelButton = btnExit;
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
                btnLogin.Text = "✔ Iniciar Sesión";
            }
        }
    }
}
