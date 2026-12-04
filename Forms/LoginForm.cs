using System;
using System.Drawing;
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
        private Panel pnlError = null!;
        private Label lblStatus = null!;
        private bool _showPassword;

        public User? AuthenticatedUser { get; private set; }

        public LoginForm()
        {
            InitializeComponent();
            this.Shown += (s, e) =>
            {
                this.BringToFront();
                this.Activate();
                txtUser.Focus();
            };
        }

        private void InitializeComponent()
        {
            string brandName = string.IsNullOrWhiteSpace(AppConfig.Current.BusinessName)
                ? "Soleipharma"
                : AppConfig.Current.BusinessName.Trim();

            this.Text = $"Iniciar Sesión - {brandName}";
            this.ClientSize = new Size(500, 445);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            // Header oscuro con barra de acento
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 104,
                BackColor = Color.FromArgb(15, 23, 42)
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
                Font = new Font("Segoe UI", 18f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(36, 22),
                AutoSize = true
            };

            var lblSubtitle = new Label
            {
                Text = "Acceso al Sistema",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(38, 58),
                AutoSize = true
            };

            pnlHeader.Controls.AddRange(new Control[] { lblLogo, lblSubtitle, pnlAccent });

            // Usuario
            var lblUser = new Label
            {
                Text = "Usuario o Correo Electrónico",
                Location = new Point(36, 128),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85)
            };

            txtUser = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Location = new Point(12, 10),
                Width = 404,
                Font = new Font("Segoe UI", 10.5f),
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = Color.FromArgb(15, 23, 42),
                PlaceholderText = "Ej: admin o admin@soleipharma.com"
            };
            txtUser.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    txtPassword.Focus();
                }
            };

            var pnlUserBox = CreateInputBox(new Point(36, 152), 428, txtUser);

            // Contraseña
            var lblPass = new Label
            {
                Text = "Contraseña",
                Location = new Point(36, 206),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85)
            };

            txtPassword = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Location = new Point(12, 10),
                Width = 330,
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
                Location = new Point(346, 6),
                Size = new Size(76, 28),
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

            var pnlPassBox = CreateInputBox(new Point(36, 230), 428, txtPassword, btnTogglePass);

            // Botón principal
            btnLogin = new Button
            {
                Text = "INICIAR SESIÓN",
                Location = new Point(36, 290),
                Size = new Size(428, 44),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnLogin.FlatAppearance.BorderSize = 0;
            btnLogin.FlatAppearance.MouseOverBackColor = Color.FromArgb(29, 78, 216);
            btnLogin.Click += (s, e) => AttemptLogin();

            // Banner de error (oculto hasta que ocurra un error)
            pnlError = new Panel
            {
                Location = new Point(36, 346),
                Size = new Size(428, 52),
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
                Padding = new Padding(10, 6, 10, 6),
                ForeColor = Color.FromArgb(185, 28, 28),
                Font = new Font("Segoe UI", 8.8f),
                TextAlign = ContentAlignment.MiddleCenter
            };
            pnlError.Controls.Add(lblStatus);

            // Enlace discreto para reconfigurar MySQL si cambió el servidor/host
            var lnkDbConfig = new LinkLabel
            {
                Text = "Configurar conexión MySQL",
                Dock = DockStyle.Bottom,
                Height = 22,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                LinkColor = Color.FromArgb(37, 99, 235),
                ActiveLinkColor = Color.FromArgb(29, 78, 216),
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand
            };
            lnkDbConfig.LinkClicked += (s, e) =>
            {
                using var setup = new SetupWizardForm();
                if (setup.ShowDialog() == DialogResult.OK)
                {
                    pnlError.Visible = false;
                    lblStatus.Text = string.Empty;
                }
            };

            // Pie discreto
            var lblFooter = new Label
            {
                Text = $"{brandName}  •  Gestión de Inventario y Sucursales",
                Dock = DockStyle.Bottom,
                Height = 30,
                Font = new Font("Segoe UI", 8.2f),
                ForeColor = Color.FromArgb(148, 163, 184),
                TextAlign = ContentAlignment.MiddleCenter
            };

            this.Controls.AddRange(new Control[] {
                pnlHeader,
                lblUser, pnlUserBox,
                lblPass, pnlPassBox,
                btnLogin, pnlError,
                lnkDbConfig, lblFooter
            });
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

        private void AttemptLogin()
        {
            pnlError.Visible = false;
            lblStatus.Text = string.Empty;
            btnLogin.Enabled = false;
            btnLogin.Text = "VERIFICANDO...";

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
                    MessageBox.Show(result.message, "Error al Iniciar Sesión", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    txtPassword.SelectAll();
                    txtPassword.Focus();
                }
            }
            finally
            {
                btnLogin.Enabled = true;
                btnLogin.Text = "INICIAR SESIÓN";
            }
        }
    }
}
