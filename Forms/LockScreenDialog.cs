using System;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Forms
{
    public class LockScreenDialog : Form
    {
        private TextBox txtPass = null!;
        private Label lblError = null!;
        private bool _canClose = false;
        public bool SwitchUserRequested { get; private set; }
        public bool Unlocked { get; private set; }

        public LockScreenDialog()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Text = "Sesión Bloqueada por Inactividad";
            this.ClientSize = new Size(400, 260);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.ControlBox = false;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            var pnlHdr = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Color.FromArgb(15, 23, 42) };
            pnlHdr.Controls.Add(new Label
            {
                Text = "Sesión Bloqueada",
                Location = new Point(20, 12),
                AutoSize = true,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.White
            });
            pnlHdr.Controls.Add(new Label
            {
                Text = $"Usuario activo: {AuthService.CurrentUser?.DisplayName ?? "Usuario"}",
                Location = new Point(20, 38),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(148, 163, 184)
            });

            var lblP = new Label { Text = "Ingrese su contraseña para continuar:", Location = new Point(22, 84), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtPass = new TextBox { Location = new Point(22, 108), Width = 356, PasswordChar = '●', Font = new Font("Segoe UI", 10.5f) };
            txtPass.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    Unlock();
                }
            };

            lblError = new Label
            {
                Text = "",
                Location = new Point(22, 142),
                Size = new Size(356, 20),
                ForeColor = Color.FromArgb(220, 38, 38),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };

            var btnLogout = new Button
            {
                Text = "Cerrar Sesión",
                Location = new Point(22, 192),
                Size = new Size(140, 38),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnLogout.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnLogout.Click += (s, e) =>
            {
                SwitchUserRequested = true;
                _canClose = true;
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            };

            var btnUnlock = new Button
            {
                Text = "Desbloquear",
                Location = new Point(176, 192),
                Size = new Size(202, 38),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnUnlock.FlatAppearance.BorderSize = 0;
            btnUnlock.Click += (s, e) => Unlock();

            this.Controls.AddRange(new Control[] { pnlHdr, lblP, txtPass, lblError, btnLogout, btnUnlock });
            this.Shown += (s, e) => txtPass.Focus();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_canClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                return;
            }
            base.OnFormClosing(e);
        }

        private void Unlock()
        {
            if (AuthService.VerifyCurrentUserPassword(txtPass.Text))
            {
                Unlocked = true;
                _canClose = true;
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            else
            {
                lblError.Text = "Contraseña incorrecta. Intente nuevamente.";
                txtPass.SelectAll();
                txtPass.Focus();
            }
        }
    }
}
