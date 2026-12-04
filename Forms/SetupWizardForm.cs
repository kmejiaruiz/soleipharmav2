using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using SoleipharmaWin.Database;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Forms
{
    public class SetupWizardForm : Form
    {
        private readonly DatabaseInstallerService _installer = new();

        private Label lblStepTitle = null!;
        private Label lblStepSubtitle = null!;

        private Panel pnlStep1 = null!;
        private Panel pnlStep2 = null!;
        private Panel pnlStep3 = null!;

        // Paso 1: Base de datos
        private TextBox txtServer = null!;
        private TextBox txtPort = null!;
        private TextBox txtDatabase = null!;
        private TextBox txtUser = null!;
        private TextBox txtPassword = null!;
        private TextBox txtUpdateUrl = null!;
        private Button btnTestConn = null!;
        private Label lblConnResult = null!;

        // Paso 2: Sucursal y Moneda
        private ComboBox cboBranch = null!;
        private Label lblBranchHint = null!;
        private ComboBox cboCurrency = null!;
        private Label lblPricePreview = null!;

        // Paso 3: Progreso de instalación y sincronización
        private ProgressBar progressBar = null!;
        private Label lblProgressStatus = null!;
        private TextBox txtInstallLog = null!;

        // Footer
        private Button btnBack = null!;
        private Button btnNext = null!;
        private Button btnCancel = null!;

        private int _currentStep = 1;
        private bool _installSucceeded = false;

        public SetupWizardForm()
        {
            InitializeComponent();
            LoadCurrentSettings();
            ShowStep(1);
        }

        private void InitializeComponent()
        {
            this.Text = "Instalador Inicial - Soleipharma";
            this.ClientSize = new Size(620, 490);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            // Header oscuro
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 88,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(24, 16, 24, 12)
            };

            var pnlAccent = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 3,
                BackColor = Color.FromArgb(37, 99, 235)
            };

            lblStepTitle = new Label
            {
                Text = "Asistente de Instalación — Soleipharma",
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(24, 16),
                AutoSize = true
            };

            lblStepSubtitle = new Label
            {
                Text = "Paso 1 de 3: Conexión al servidor de base de datos MySQL",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(26, 48),
                AutoSize = true
            };

            pnlHeader.Controls.AddRange(new Control[] { lblStepTitle, lblStepSubtitle, pnlAccent });

            // Footer de navegación
            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 60,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(20, 12, 20, 12)
            };

            var pnlDivider = new Panel
            {
                Dock = DockStyle.Top,
                Height = 1,
                BackColor = Color.FromArgb(226, 232, 240)
            };
            pnlFooter.Controls.Add(pnlDivider);

            btnCancel = new Button
            {
                Text = "Cancelar",
                Size = new Size(95, 34),
                Location = new Point(20, 14),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = Color.FromArgb(71, 85, 105),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnCancel.Click += (s, e) =>
            {
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            };

            btnBack = new Button
            {
                Text = "⬅ Atrás",
                Size = new Size(100, 34),
                Location = new Point(345, 14),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = Color.FromArgb(51, 65, 85),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnBack.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnBack.Click += (s, e) => ShowStep(_currentStep - 1);

            btnNext = new Button
            {
                Text = "Siguiente ➔",
                Size = new Size(150, 34),
                Location = new Point(452, 14),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnNext.FlatAppearance.BorderSize = 0;
            btnNext.Click += BtnNext_Click;

            pnlFooter.Controls.AddRange(new Control[] { btnCancel, btnBack, btnNext });

            // Contenedor central
            var pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(24, 18, 24, 12),
                BackColor = Color.White
            };

            BuildStep1();
            BuildStep2();
            BuildStep3();

            pnlBody.Controls.Add(pnlStep1);
            pnlBody.Controls.Add(pnlStep2);
            pnlBody.Controls.Add(pnlStep3);

            this.Controls.Add(pnlBody);
            this.Controls.Add(pnlFooter);
            this.Controls.Add(pnlHeader);
        }

        private void BuildStep1()
        {
            pnlStep1 = new Panel { Dock = DockStyle.Fill };

            var lblIntro = new Label
            {
                Text = "Configure los parámetros de conexión a MySQL. Si la base de datos aún no existe, el instalador la creará y sincronizará automáticamente.",
                Location = new Point(4, 4),
                Size = new Size(560, 38),
                ForeColor = Color.FromArgb(71, 85, 105)
            };

            var lblSrv = new Label { Text = "Servidor / Host (*):", Location = new Point(4, 52), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtServer = new TextBox { Location = new Point(4, 74), Width = 380 };

            var lblPrt = new Label { Text = "Puerto (*):", Location = new Point(400, 52), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtPort = new TextBox { Location = new Point(400, 74), Width = 160 };

            var lblDb = new Label { Text = "Nombre de Base de Datos (*):", Location = new Point(4, 114), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtDatabase = new TextBox { Location = new Point(4, 136), Width = 556 };

            var lblUsr = new Label { Text = "Usuario MySQL (*):", Location = new Point(4, 176), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtUser = new TextBox { Location = new Point(4, 198), Width = 270 };

            var lblPwd = new Label { Text = "Contraseña MySQL:", Location = new Point(290, 176), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtPassword = new TextBox { Location = new Point(290, 198), Width = 270, PasswordChar = '●' };

            var lblUpd = new Label { Text = "Servidor de Actualizaciones (URL o ruta updates.json):", Location = new Point(4, 232), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtUpdateUrl = new TextBox { Location = new Point(4, 254), Width = 556 };

            btnTestConn = new Button
            {
                Text = "🔌 Probar Conexión con Servidor",
                Location = new Point(4, 290),
                Size = new Size(235, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnTestConn.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnTestConn.Click += (s, e) =>
            {
                if (!uint.TryParse(txtPort.Text.Trim(), out uint port) || port == 0)
                {
                    MessageBox.Show("Ingrese un puerto válido (ejemplo: 3306).", "Puerto Inválido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (_installer.TestServerConnection(txtServer.Text, port, txtUser.Text, txtPassword.Text, out string err))
                {
                    lblConnResult.Text = "● Conexión exitosa con el servidor MySQL.";
                    lblConnResult.ForeColor = Color.FromArgb(5, 150, 105);
                }
                else
                {
                    lblConnResult.Text = "● " + err;
                    lblConnResult.ForeColor = Color.FromArgb(220, 38, 38);
                }
            };

            lblConnResult = new Label
            {
                Text = "",
                Location = new Point(248, 290),
                Size = new Size(312, 40),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };

            pnlStep1.Controls.AddRange(new Control[] {
                lblIntro, lblSrv, txtServer, lblPrt, txtPort,
                lblDb, txtDatabase, lblUsr, txtUser, lblPwd, txtPassword,
                lblUpd, txtUpdateUrl, btnTestConn, lblConnResult
            });
        }

        private void BuildStep2()
        {
            pnlStep2 = new Panel { Dock = DockStyle.Fill, Visible = false };

            var lblIntro = new Label
            {
                Text = "Seleccione o escriba el nombre de la sucursal para este equipo y elija la moneda en la que se mostrarán y manejarán los precios.",
                Location = new Point(4, 4),
                Size = new Size(560, 38),
                ForeColor = Color.FromArgb(71, 85, 105)
            };

            var lblBranch = new Label
            {
                Text = "Nombre de la Sucursal (*):",
                Location = new Point(4, 58),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };

            cboBranch = new ComboBox
            {
                Location = new Point(4, 82),
                Width = 556,
                DropDownStyle = ComboBoxStyle.DropDown,
                Font = new Font("Segoe UI", 10f)
            };

            lblBranchHint = new Label
            {
                Text = "Puede seleccionar una sucursal sincronizada de la BD o escribir una nueva (ej: Central, Sucursal León).",
                Location = new Point(4, 114),
                Size = new Size(556, 22),
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(100, 116, 139)
            };

            var lblCurrency = new Label
            {
                Text = "Moneda de los Precios (*):",
                Location = new Point(4, 156),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };

            cboCurrency = new ComboBox
            {
                Location = new Point(4, 180),
                Width = 556,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 10f)
            };
            foreach (var cur in AppConfig.AvailableCurrencies)
            {
                cboCurrency.Items.Add(cur);
            }
            cboCurrency.SelectedIndexChanged += (s, e) =>
            {
                if (cboCurrency.SelectedItem is CurrencyOption opt)
                {
                    lblPricePreview.Text = $"Vista previa de precios en el sistema:  {opt.Symbol} 150.00   |   Total: {opt.Symbol} 1,250.50";
                }
            };

            lblPricePreview = new Label
            {
                Text = "",
                Location = new Point(4, 218),
                Size = new Size(556, 32),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(15, 23, 42),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(10, 0, 10, 0)
            };

            pnlStep2.Controls.AddRange(new Control[] {
                lblIntro, lblBranch, cboBranch, lblBranchHint,
                lblCurrency, cboCurrency, lblPricePreview
            });
        }

        private void BuildStep3()
        {
            pnlStep3 = new Panel { Dock = DockStyle.Fill, Visible = false };

            lblProgressStatus = new Label
            {
                Text = "Preparando instalación de base de datos...",
                Location = new Point(4, 8),
                Size = new Size(556, 24),
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 58, 138)
            };

            progressBar = new ProgressBar
            {
                Location = new Point(4, 40),
                Size = new Size(556, 24),
                Minimum = 0,
                Maximum = 100,
                Value = 0
            };

            txtInstallLog = new TextBox
            {
                Location = new Point(4, 78),
                Size = new Size(556, 230),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = Color.FromArgb(30, 41, 59),
                Font = new Font("Consolas", 9f)
            };

            pnlStep3.Controls.AddRange(new Control[] { lblProgressStatus, progressBar, txtInstallLog });
        }

        private void LoadCurrentSettings()
        {
            txtServer.Text = AppConfig.Current.DbServer;
            txtPort.Text = AppConfig.Current.DbPort.ToString();
            txtDatabase.Text = AppConfig.Current.DbName;
            txtUser.Text = AppConfig.Current.DbUser;
            txtPassword.Text = AppConfig.Current.DbPassword;
            txtUpdateUrl.Text = AppConfig.Current.UpdateSourceUrl;

            int curIdx = AppConfig.AvailableCurrencies.FindIndex(
                c => c.Code.Equals(AppConfig.Current.CurrencyCode, StringComparison.OrdinalIgnoreCase));
            cboCurrency.SelectedIndex = curIdx >= 0 ? curIdx : 0;
        }

        private void ShowStep(int step)
        {
            _currentStep = step;
            pnlStep1.Visible = step == 1;
            pnlStep2.Visible = step == 2;
            pnlStep3.Visible = step == 3;

            btnBack.Visible = step > 1 && !_installSucceeded;
            btnCancel.Visible = !_installSucceeded;

            if (step == 1)
            {
                lblStepSubtitle.Text = "Paso 1 de 3: Conexión al servidor de base de datos MySQL";
                btnNext.Text = "Siguiente ➔";
                btnNext.BackColor = Color.FromArgb(37, 99, 235);
                btnNext.Enabled = true;
            }
            else if (step == 2)
            {
                lblStepSubtitle.Text = "Paso 2 de 3: Selección de sucursal y moneda de precios";
                btnNext.Text = "Instalar y Sincronizar ➔";
                btnNext.BackColor = Color.FromArgb(16, 185, 129);
                btnNext.Enabled = true;
            }
            else if (step == 3)
            {
                lblStepSubtitle.Text = "Paso 3 de 3: Instalación y sincronización inicial de la base de datos";
                btnNext.Text = _installSucceeded ? "Finalizar ✔" : "Instalando...";
                btnNext.BackColor = _installSucceeded ? Color.FromArgb(16, 185, 129) : Color.FromArgb(148, 163, 184);
            }
        }

        private async void BtnNext_Click(object? sender, EventArgs e)
        {
            if (_currentStep == 1)
            {
                if (string.IsNullOrWhiteSpace(txtServer.Text) || string.IsNullOrWhiteSpace(txtDatabase.Text) || string.IsNullOrWhiteSpace(txtUser.Text))
                {
                    MessageBox.Show("Complete Servidor, Base de Datos y Usuario.", "Datos Incompletos", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (!uint.TryParse(txtPort.Text.Trim(), out uint port) || port == 0)
                {
                    MessageBox.Show("Ingrese un puerto válido (ejemplo: 3306).", "Puerto Inválido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                btnNext.Enabled = false;
                lblConnResult.Text = "Verificando conexión con MySQL...";
                lblConnResult.ForeColor = Color.FromArgb(37, 99, 235);

                string srv = txtServer.Text.Trim();
                string db = txtDatabase.Text.Trim();
                string usr = txtUser.Text.Trim();
                string pwd = txtPassword.Text;

                string err = "";
                bool ok = await Task.Run(() => _installer.TestServerConnection(srv, port, usr, pwd, out err));
                if (!ok)
                {
                    btnNext.Enabled = true;
                    lblConnResult.Text = "● " + err;
                    lblConnResult.ForeColor = Color.FromArgb(220, 38, 38);
                    MessageBox.Show(err, "Conexión a Base de Datos", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                lblConnResult.Text = "● Conexión verificada.";
                lblConnResult.ForeColor = Color.FromArgb(5, 150, 105);

                // Precargar sucursales existentes en la BD
                var existingBranches = await Task.Run(() => _installer.GetExistingBranches(srv, port, db, usr, pwd));
                cboBranch.Items.Clear();
                if (existingBranches.Count > 0)
                {
                    foreach (var b in existingBranches)
                        cboBranch.Items.Add(b);

                    lblBranchHint.Text = $"Se encontraron {existingBranches.Count} sucursal(es) en la BD. Puede elegir una o escribir una nueva.";
                }
                else
                {
                    cboBranch.Items.Add("Central");
                    lblBranchHint.Text = "Base de datos nueva. Seleccione 'Central' o escriba el nombre de su sucursal.";
                }

                if (!string.IsNullOrWhiteSpace(AppConfig.Current.BranchName))
                    cboBranch.Text = AppConfig.Current.BranchName;
                else if (cboBranch.Items.Count > 0)
                    cboBranch.SelectedIndex = 0;

                ShowStep(2);
            }
            else if (_currentStep == 2)
            {
                string branch = cboBranch.Text.Trim();
                if (string.IsNullOrWhiteSpace(branch))
                {
                    MessageBox.Show("Debe seleccionar o escribir el nombre de la sucursal.", "Sucursal Requerida", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    cboBranch.Focus();
                    return;
                }

                if (cboCurrency.SelectedItem is not CurrencyOption currency)
                {
                    MessageBox.Show("Seleccione la moneda para los precios.", "Moneda Requerida", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                await RunInstallationAsync(branch, currency);
            }
            else if (_currentStep == 3 && _installSucceeded)
            {
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
        }

        private async Task RunInstallationAsync(string branch, CurrencyOption currency)
        {
            _installSucceeded = false;
            ShowStep(3);
            btnNext.Enabled = false;
            btnBack.Enabled = false;
            btnCancel.Enabled = false;
            progressBar.Value = 0;
            txtInstallLog.Clear();

            string srv = txtServer.Text.Trim();
            uint.TryParse(txtPort.Text.Trim(), out uint port);
            string db = txtDatabase.Text.Trim();
            string usr = txtUser.Text.Trim();
            string pwd = txtPassword.Text;

            void AppendLog(int pct, string msg)
            {
                if (this.IsDisposed) return;
                this.Invoke(() =>
                {
                    progressBar.Value = Math.Min(100, Math.Max(0, pct));
                    lblProgressStatus.Text = msg;
                    txtInstallLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}{Environment.NewLine}");
                });
            }

            AppConfig.Current.UpdateSourceUrl = txtUpdateUrl.Text.Trim();
            var result = await Task.Run(() => _installer.InstallAndSyncDatabase(
                srv, port, db, usr, pwd, branch, currency.Code, currency.Symbol, AppendLog));

            if (result.success)
            {
                _installSucceeded = true;
                txtInstallLog.AppendText(Environment.NewLine + result.message + Environment.NewLine);
                lblProgressStatus.Text = "¡Instalación y sincronización completadas!";
                lblProgressStatus.ForeColor = Color.FromArgb(5, 150, 105);
                ShowStep(3);
                btnNext.Enabled = true;

                MessageBox.Show(result.message, "Instalación Completada", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                lblProgressStatus.Text = "Error durante la instalación";
                lblProgressStatus.ForeColor = Color.FromArgb(220, 38, 38);
                txtInstallLog.AppendText(Environment.NewLine + "ERROR: " + result.message + Environment.NewLine);
                btnBack.Visible = true;
                btnBack.Enabled = true;
                btnCancel.Visible = true;
                btnCancel.Enabled = true;
                MessageBox.Show(result.message, "Error de Instalación", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
