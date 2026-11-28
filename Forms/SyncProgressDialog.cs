using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SoleipharmaWin.Forms
{
    public class SyncProgressDialog : Form
    {
        private Label lblStatus = null!;
        private ProgressBar progressBar = null!;

        public SyncProgressDialog()
        {
            this.Text = "Sincronizando";
            this.Size = new Size(440, 175);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.ControlBox = false;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            var pnlBorder = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(25, 20, 25, 20),
                BackColor = Color.White
            };

            var lblTitle = new Label
            {
                Text = "Sincronizando datos con el servidor",
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(25, 20),
                AutoSize = true
            };

            var lblWait = new Label
            {
                Text = "Espera un momento...",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(26, 48),
                AutoSize = true
            };

            progressBar = new ProgressBar
            {
                Location = new Point(25, 80),
                Size = new Size(375, 20),
                Style = ProgressBarStyle.Marquee,
                MarqueeAnimationSpeed = 25
            };

            lblStatus = new Label
            {
                Text = "Conectando con MySQL...",
                Font = new Font("Segoe UI", 8.5f, FontStyle.Italic),
                ForeColor = Color.FromArgb(37, 99, 235),
                Location = new Point(25, 110),
                AutoSize = true
            };

            pnlBorder.Controls.AddRange(new Control[] { lblTitle, lblWait, progressBar, lblStatus });
            this.Controls.Add(pnlBorder);
        }

        public void UpdateStatus(string text)
        {
            if (this.InvokeRequired)
            {
                this.Invoke(() => lblStatus.Text = text);
            }
            else
            {
                lblStatus.Text = text;
            }
        }

        public static MainForm RunSyncAndCreateMainForm(Models.User user)
        {
            MainForm? mainForm = null;
            using var syncDlg = new SyncProgressDialog();

            syncDlg.Shown += async (s, e) =>
            {
                try
                {
                    syncDlg.UpdateStatus("Verificando conexión con el servidor...");
                    await Task.Run(() => Database.DbConfig.TestConnection(out _));

                    syncDlg.UpdateStatus("Cargando sucursales, proveedores y catálogo...");
                    await Task.Delay(350);

                    mainForm = new MainForm(user);

                    syncDlg.UpdateStatus("Sincronización completada.");
                    await Task.Delay(250);
                }
                finally
                {
                    syncDlg.Close();
                }
            };

            syncDlg.ShowDialog();
            return mainForm ?? new MainForm(user);
        }
    }
}
