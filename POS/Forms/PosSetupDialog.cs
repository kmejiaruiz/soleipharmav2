using System;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Database;
using SoleipharmaWin.Services;

namespace SoleipharmaPOS.Forms
{
    public class PosSetupDialog : Form
    {
        private TextBox txtServer = null!;
        private TextBox txtPort = null!;
        private TextBox txtDb = null!;
        private TextBox txtUser = null!;
        private TextBox txtPass = null!;
        private ComboBox cboBranch = null!;
        private Button btnLoadBranches = null!;
        private Button btnSave = null!;
        private readonly bool _reassignMode;

        public string SelectedBranch { get; private set; } = string.Empty;

        public PosSetupDialog(bool reassignMode = false)
        {
            _reassignMode = reassignMode;
            InitializeComponent();
            TryPopulateBranches(silent: true);
        }

        private void InitializeComponent()
        {
            this.Text = _reassignMode
                ? "Reasignar Sucursal del POS (Superadmin)"
                : "Instalación y Enlace Estricto de Sucursal — Soleipharma POS";
            this.ClientSize = new Size(460, 440);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            var pnlHdr = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Color.FromArgb(15, 23, 42) };
            pnlHdr.Controls.Add(new Label
            {
                Text = _reassignMode ? "Reasignar Sucursal del POS" : "Configuración Inicial del Punto de Venta",
                Location = new Point(18, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.White
            });
            pnlHdr.Controls.Add(new Label
            {
                Text = "Esta terminal quedará ligada estrictamente a la sucursal seleccionada.",
                Location = new Point(18, 36),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(148, 163, 184)
            });

            var lblHost = new Label { Text = "Servidor MySQL:", Location = new Point(22, 80), AutoSize = true };
            txtServer = new TextBox { Location = new Point(22, 102), Width = 280, Text = DbConfig.Server };

            var lblPort = new Label { Text = "Puerto:", Location = new Point(316, 80), AutoSize = true };
            txtPort = new TextBox { Location = new Point(316, 102), Width = 122, Text = DbConfig.Port.ToString() };

            var lblDb = new Label { Text = "Base de Datos:", Location = new Point(22, 138), AutoSize = true };
            txtDb = new TextBox { Location = new Point(22, 160), Width = 416, Text = DbConfig.Database };

            var lblU = new Label { Text = "Usuario MySQL:", Location = new Point(22, 196), AutoSize = true };
            txtUser = new TextBox { Location = new Point(22, 218), Width = 200, Text = DbConfig.UserId };

            var lblP = new Label { Text = "Contraseña:", Location = new Point(238, 196), AutoSize = true };
            txtPass = new TextBox { Location = new Point(238, 218), Width = 200, Text = DbConfig.Password, PasswordChar = '*' };

            var lblBr = new Label
            {
                Text = "Sucursal Ligada al POS (*):",
                Location = new Point(22, 260),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 58, 138)
            };
            cboBranch = new ComboBox { Location = new Point(22, 284), Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };

            btnLoadBranches = new Button
            {
                Text = "Conectar y Cargar",
                Location = new Point(312, 283),
                Size = new Size(126, 28),
                BackColor = Color.FromArgb(241, 245, 249),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnLoadBranches.Click += (s, e) =>
            {
                ApplyTempDbSettings();
                TryPopulateBranches(silent: false);
            };

            var lblWarn = new Label
            {
                Text = "⚠️ Una vez enlazado, ningún cajero ni administrador podrá cambiar la sucursal de este POS (solo Superadmin).",
                Location = new Point(22, 324),
                MaximumSize = new Size(416, 0),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.3f, FontStyle.Italic),
                ForeColor = Color.FromArgb(180, 83, 9)
            };

            btnSave = new Button
            {
                Text = "Fijar Sucursal y Continuar",
                Location = new Point(22, 376),
                Size = new Size(416, 42),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += (s, e) => SaveAndLock();

            this.Controls.AddRange(new Control[]
            {
                pnlHdr, lblHost, txtServer, lblPort, txtPort, lblDb, txtDb,
                lblU, txtUser, lblP, txtPass, lblBr, cboBranch, btnLoadBranches, lblWarn, btnSave
            });
        }

        private void ApplyTempDbSettings()
        {
            DbConfig.Server = txtServer.Text.Trim();
            if (uint.TryParse(txtPort.Text.Trim(), out uint p)) DbConfig.Port = p;
            DbConfig.Database = txtDb.Text.Trim();
            DbConfig.UserId = txtUser.Text.Trim();
            DbConfig.Password = txtPass.Text;
        }

        private void TryPopulateBranches(bool silent)
        {
            if (!DbConfig.TestConnection(out string err))
            {
                if (!silent)
                    MessageBox.Show($"No se pudo conectar a MySQL:\n{err}", "Conexión", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var branches = new BranchService().GetAllBranches();
            cboBranch.Items.Clear();
            foreach (var b in branches)
                cboBranch.Items.Add(b.Name);
            if (cboBranch.Items.Count == 0)
                cboBranch.Items.Add("Principal");

            int idx = !string.IsNullOrWhiteSpace(AppConfig.Current.BranchName)
                ? cboBranch.FindStringExact(AppConfig.Current.BranchName)
                : 0;
            cboBranch.SelectedIndex = idx >= 0 ? idx : 0;
        }

        private void SaveAndLock()
        {
            ApplyTempDbSettings();
            if (!DbConfig.TestConnection(out string err))
            {
                MessageBox.Show($"Debe conectarse a MySQL antes de continuar:\n{err}", "Conexión Requerida", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string branch = cboBranch.SelectedItem?.ToString() ?? "";
            if (string.IsNullOrWhiteSpace(branch))
            {
                MessageBox.Show("Seleccione la sucursal a la que quedará ligado este POS.", "Sucursal Requerida", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            AppConfig.Current.DbServer = DbConfig.Server;
            AppConfig.Current.DbPort = DbConfig.Port;
            AppConfig.Current.DbName = DbConfig.Database;
            AppConfig.Current.DbUser = DbConfig.UserId;
            AppConfig.Current.DbPassword = DbConfig.Password;
            AppConfig.Current.BranchName = branch;
            AppConfig.Current.IsConfigured = true;
            AppConfig.Current.IsBranchLocked = true;
            AppConfig.Save();

            SelectedBranch = branch;
            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}
