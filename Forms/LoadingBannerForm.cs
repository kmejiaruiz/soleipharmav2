using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using SoleipharmaWin.Database;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Forms
{
    public class LoadingBannerForm : Form
    {
        private Label lblStatus = null!;
        private ProgressBar progressBar = null!;

        public bool DbConnected { get; private set; }

        public LoadingBannerForm()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Text = "Cargando - Soleipharma";
            this.ClientSize = new Size(460, 175);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.BackColor = Color.FromArgb(15, 23, 42);
            this.Font = new Font("Segoe UI", 9.5f);

            var pnlAccent = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 4,
                BackColor = Color.FromArgb(37, 99, 235)
            };

            var lblBrand = new Label
            {
                Text = "SOLEIPHARMA",
                Font = new Font("Segoe UI", 18f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(28, 24),
                AutoSize = true
            };

            var lblSubtitle = new Label
            {
                Text = "Cargando sistema, por favor espere...",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(30, 62),
                AutoSize = true
            };

            progressBar = new ProgressBar
            {
                Location = new Point(30, 98),
                Size = new Size(400, 18),
                Style = ProgressBarStyle.Marquee,
                MarqueeAnimationSpeed = 24
            };

            lblStatus = new Label
            {
                Text = "Conectando con la base de datos...",
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(96, 165, 250),
                Location = new Point(30, 126),
                Size = new Size(400, 22)
            };

            this.Controls.AddRange(new Control[] { lblBrand, lblSubtitle, progressBar, lblStatus, pnlAccent });
        }

        private void UpdateStatus(string text)
        {
            if (this.IsDisposed) return;
            if (this.InvokeRequired)
                this.Invoke(() => lblStatus.Text = text);
            else
                lblStatus.Text = text;
        }

        public static bool RunInitialLoad()
        {
            using var banner = new LoadingBannerForm();

            banner.Shown += async (s, e) =>
            {
                try
                {
                    banner.UpdateStatus("Conectando con la base de datos...");
                    string err = "";
                    bool ok = await Task.Run(() => DbConfig.TestConnection(out err));
                    banner.DbConnected = ok;

                    if (ok)
                    {
                        banner.UpdateStatus("Cargando sucursales y catálogos iniciales...");
                        await Task.Run(() =>
                        {
                            var branchSvc = new BranchService();
                            branchSvc.GetAllBranches();
                            branchSvc.GetAllSuppliers();
                        });
                        banner.UpdateStatus("Conexión lista.");
                        await Task.Delay(250);
                    }
                    else
                    {
                        banner.UpdateStatus("Sin conexión a la base de datos.");
                        MessageBox.Show(
                            DbConfig.ConnectionErrorMessage,
                            "Conexión a Base de Datos",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                    }
                }
                catch
                {
                    banner.DbConnected = false;
                }
                finally
                {
                    if (!banner.IsDisposed)
                        banner.Close();
                }
            };

            banner.ShowDialog();
            return banner.DbConnected;
        }
    }
}
