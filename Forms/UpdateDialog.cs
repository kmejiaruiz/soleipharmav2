using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Forms
{
    public class UpdateDialog : Form
    {
        private readonly UpdateService _updateService = new();
        private readonly UpdateCheckResult _updateInfo;

        private Label lblCurrentVer = null!;
        private Label lblStatus = null!;
        private Label lblUpdateBadge = null!;
        private TextBox txtNotes = null!;
        private ProgressBar progressBar = null!;
        private Button btnInstall = null!;
        private Button btnLater = null!;
        private Button btnNativeWyUpdate = null!;

        public UpdateDialog(UpdateCheckResult updateInfo)
        {
            _updateInfo = updateInfo ?? throw new ArgumentNullException(nameof(updateInfo));
            InitializeComponent();
            ApplyUpdateInfo();
        }

        private void InitializeComponent()
        {
            this.Text = "Actualización Disponible - Soleipharma";
            this.ClientSize = new Size(540, 365);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(20, 14, 20, 10)
            };

            var lblTitle = new Label
            {
                Text = "Nueva Actualización Disponible",
                Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(20, 14),
                AutoSize = true
            };

            lblCurrentVer = new Label
            {
                Text = $"Versión instalada: v{UpdateService.GetCurrentVersionString()}",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(22, 44),
                AutoSize = true
            };

            pnlHeader.Controls.AddRange(new Control[] { lblTitle, lblCurrentVer });

            lblUpdateBadge = new Label
            {
                Text = "",
                Location = new Point(20, 92),
                Size = new Size(500, 30),
                BackColor = Color.FromArgb(239, 246, 255),
                ForeColor = Color.FromArgb(30, 58, 138),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(10, 0, 10, 0)
            };

            var lblNotesTitle = new Label
            {
                Text = "Novedades de esta versión:",
                Location = new Point(20, 132),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };

            txtNotes = new TextBox
            {
                Location = new Point(20, 154),
                Size = new Size(500, 96),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(248, 250, 252)
            };

            progressBar = new ProgressBar
            {
                Location = new Point(20, 262),
                Size = new Size(500, 20),
                Minimum = 0,
                Maximum = 100
            };

            lblStatus = new Label
            {
                Text = "Listo para descargar e instalar antes de iniciar sesión.",
                Location = new Point(20, 286),
                Size = new Size(500, 20),
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(71, 85, 105)
            };

            btnNativeWyUpdate = new Button
            {
                Text = "Usar wyUpdate.exe",
                Location = new Point(20, 316),
                Size = new Size(140, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Visible = UpdateService.IsNativeWyUpdatePresent(),
                Cursor = Cursors.Hand
            };
            btnNativeWyUpdate.Click += (s, e) =>
            {
                if (UpdateService.LaunchNativeWyUpdate())
                    this.Close();
            };

            btnLater = new Button
            {
                Text = "Más tarde",
                Location = new Point(168, 316),
                Size = new Size(140, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = Color.FromArgb(71, 85, 105),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnLater.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnLater.Click += (s, e) =>
            {
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            };

            btnInstall = new Button
            {
                Text = "Actualizar Ahora",
                Location = new Point(316, 316),
                Size = new Size(204, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnInstall.FlatAppearance.BorderSize = 0;
            btnInstall.Click += async (s, e) => await InstallNowAsync();

            this.Controls.AddRange(new Control[] {
                pnlHeader, lblUpdateBadge, lblNotesTitle, txtNotes,
                progressBar, lblStatus, btnNativeWyUpdate, btnLater, btnInstall
            });
        }

        private void ApplyUpdateInfo()
        {
            string modeLabel = _updateInfo.Mode == UpdateMode.Progressive
                ? "ACTUALIZACIÓN PROGRESIVA"
                : "ACTUALIZACIÓN TOTAL";
            string sizeLabel = _updateInfo.PackageSizeBytes > 0
                ? $" • {_updateInfo.PackageSizeBytes / 1024.0:N0} KB"
                : "";

            lblUpdateBadge.Text = $"⬆ Versión v{_updateInfo.NewVersion} — {modeLabel}{sizeLabel}";
            txtNotes.Text = string.IsNullOrWhiteSpace(_updateInfo.Notes)
                ? $"Actualización disponible de v{_updateInfo.CurrentVersion} a v{_updateInfo.NewVersion}."
                : _updateInfo.Notes;
        }

        private async Task InstallNowAsync()
        {
            btnInstall.Enabled = false;
            btnLater.Enabled = false;
            btnNativeWyUpdate.Enabled = false;

            var progress = new Progress<(int percent, string status)>(p =>
            {
                progressBar.Value = Math.Min(100, Math.Max(0, p.percent));
                lblStatus.Text = p.status;
            });

            var dl = await _updateService.DownloadAndStageUpdateAsync(_updateInfo, progress);
            if (!dl.success)
            {
                MessageBox.Show(dl.message, "Error de Actualización", MessageBoxButtons.OK, MessageBoxIcon.Error);
                btnInstall.Enabled = true;
                btnLater.Enabled = true;
                btnNativeWyUpdate.Enabled = true;
                return;
            }

            lblStatus.Text = "Aplicando actualización y reiniciando...";
            this.Hide();
            _updateService.ApplyAndRestart(dl.stagingDir, _updateInfo.DeletedFiles);
        }
    }
}
