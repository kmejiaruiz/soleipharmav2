using System;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Forms
{
    public class AdminAuthorizationDialog : Form
    {
        private readonly AuthService _authService = new();

        private TextBox txtUser = null!;
        private TextBox txtPassword = null!;
        private Button btnAuthorize = null!;
        private Button btnCancel = null!;
        private Label lblError = null!;

        private readonly bool _requireSuperAdmin;
        private readonly string? _customTitle;
        private readonly string? _customSubtitle;
        private readonly string? _customUserLabel;
        private readonly string? _customButtonText;
        private readonly Func<string, string, (bool success, string message, User? user)>? _customAuthenticator;

        public User? AuthorizedAdmin { get; private set; }

        public AdminAuthorizationDialog(
            bool requireSuperAdmin = false,
            string? customTitle = null,
            string? customSubtitle = null,
            string? customUserLabel = null,
            string? customButtonText = null,
            Func<string, string, (bool success, string message, User? user)>? customAuthenticator = null)
        {
            _requireSuperAdmin = requireSuperAdmin;
            _customTitle = customTitle;
            _customSubtitle = customSubtitle;
            _customUserLabel = customUserLabel;
            _customButtonText = customButtonText;
            _customAuthenticator = customAuthenticator;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Text = _customTitle ?? (_requireSuperAdmin ? "Autorización de Superadmin Requerida" : "Autorización de Administrador Requerida");
            this.Size = new Size(420, 360);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 70,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(15)
            };

            var lblTitle = new Label
            {
                Text = _customTitle ?? "🔒 Autorización Requerida",
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(15, 12),
                AutoSize = true
            };

            var lblSub = new Label
            {
                Text = _customSubtitle ?? (_requireSuperAdmin
                    ? "Ingrese credenciales exclusivas de SUPERADMIN para continuar."
                    : "Ingrese credenciales de Administrador o Superadmin para aplicar la entrada."),
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(15, 38),
                Size = new Size(380, 25),
                AutoEllipsis = true
            };

            pnlTop.Controls.AddRange(new Control[] { lblTitle, lblSub });

            var lblUser = new Label
            {
                Text = _customUserLabel ?? (_requireSuperAdmin ? "Usuario o Correo de Superadmin:" : "Usuario o Correo de Administrador:"),
                Location = new Point(25, 85),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };
            txtUser = new TextBox { Location = new Point(25, 108), Width = 350, Font = new Font("Segoe UI", 10.5f) };
            txtUser.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; txtPassword.Focus(); } };

            var lblPass = new Label { Text = "Contraseña:", Location = new Point(25, 150), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtPassword = new TextBox { Location = new Point(25, 173), Width = 350, Font = new Font("Segoe UI", 10.5f), PasswordChar = '●' };
            txtPassword.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; VerifyAndAuthorize(); } };

            lblError = new Label
            {
                Location = new Point(25, 212),
                Size = new Size(350, 40),
                ForeColor = Color.Red,
                Font = new Font("Segoe UI", 8.5f),
                TextAlign = ContentAlignment.TopCenter
            };

            btnCancel = new Button
            {
                Text = "Cancelar",
                Location = new Point(25, 260),
                Size = new Size(130, 38),
                BackColor = Color.FromArgb(241, 245, 249),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnCancel.Click += (s, e) => { this.DialogResult = DialogResult.Cancel; this.Close(); };

            btnAuthorize = new Button
            {
                Text = _customButtonText ?? "✔️ Autorizar y Guardar",
                Location = new Point(165, 260),
                Size = new Size(210, 38),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnAuthorize.FlatAppearance.BorderSize = 0;
            btnAuthorize.Click += (s, e) => VerifyAndAuthorize();

            this.Controls.AddRange(new Control[] {
                pnlTop,
                lblUser, txtUser,
                lblPass, txtPassword,
                lblError,
                btnCancel, btnAuthorize
            });
        }

        private void VerifyAndAuthorize()
        {
            lblError.Text = string.Empty;
            string user = txtUser.Text.Trim();
            string pass = txtPassword.Text;

            if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(pass))
            {
                lblError.Text = "Por favor ingrese usuario y contraseña.";
                return;
            }

            var result = _customAuthenticator != null
                ? _customAuthenticator(user, pass)
                : _authService.Authenticate(user, pass, setCurrentUser: false);
            if (!result.success || result.user == null)
            {
                lblError.Text = result.message;
                txtPassword.SelectAll();
                txtPassword.Focus();
                return;
            }

            // Validar que tenga rol superadmin (si es requerido) o admin/superadmin
            string role = result.user.Role?.ToLower() ?? "";
            if (_requireSuperAdmin)
            {
                if (role != "superadmin")
                {
                    lblError.Text = "Acceso denegado. Esta operación requiere rol exclusivo de Superadmin.";
                    return;
                }
            }
            else if (role != "admin" && role != "superadmin")
            {
                lblError.Text = "El usuario ingresado no posee rol de Administrador o Superadmin.";
                return;
            }

            AuthorizedAdmin = result.user;
            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}
