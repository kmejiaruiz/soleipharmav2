using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using SoleipharmaPOS.Services;
using SoleipharmaWin.Database;

namespace SoleipharmaPOS.Forms
{
    public class PosOpenRegisterDialog : Form
    {
        private TextBox txtAmount = null!;
        public decimal OpeningAmount { get; private set; }

        public PosOpenRegisterDialog(string branch, string cashierName)
        {
            this.Text = $"Apertura de Caja — {branch}";
            this.ClientSize = new Size(420, 250);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            var pnlHdr = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Color.FromArgb(15, 23, 42) };
            pnlHdr.Controls.Add(new Label
            {
                Text = "Apertura de Caja POS",
                Location = new Point(18, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.White
            });
            pnlHdr.Controls.Add(new Label
            {
                Text = $"Sucursal: {branch}   |   Cajero: {cashierName}",
                Location = new Point(18, 36),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(148, 163, 184)
            });

            var lblAmt = new Label
            {
                Text = $"Monto Inicial en Caja ({DbConfig.CurrencySymbol}) — Mínimo {DbConfig.CurrencySymbol} {PosService.MinimumOpeningAmount:N2}:",
                Location = new Point(20, 82),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };

            txtAmount = new TextBox
            {
                Location = new Point(20, 108),
                Width = 380,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                Text = PosService.MinimumOpeningAmount.ToString("0.00", CultureInfo.InvariantCulture)
            };

            var lblNote = new Label
            {
                Text = "La caja quedará ligada a su usuario hasta enviarse a cierre en Trastienda.",
                Location = new Point(20, 148),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.3f, FontStyle.Italic),
                ForeColor = Color.FromArgb(100, 116, 139)
            };

            var btnCancel = new Button
            {
                Text = "Salir",
                Location = new Point(20, 188),
                Size = new Size(115, 38),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel
            };
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

            var btnOpen = new Button
            {
                Text = "✔ Abrir Caja",
                Location = new Point(148, 188),
                Size = new Size(252, 38),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnOpen.FlatAppearance.BorderSize = 0;
            btnOpen.Click += (s, e) => Confirm();

            this.Controls.AddRange(new Control[] { pnlHdr, lblAmt, txtAmount, lblNote, btnCancel, btnOpen });
            this.AcceptButton = btnOpen;
            this.CancelButton = btnCancel;
            this.Shown += (s, e) => { txtAmount.Focus(); txtAmount.SelectAll(); };
        }

        private void Confirm()
        {
            string raw = txtAmount.Text.Trim().Replace(",", ".");
            if (!decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal amt) || amt < PosService.MinimumOpeningAmount)
            {
                MessageBox.Show(
                    $"El monto de apertura debe ser de al menos {DbConfig.CurrencySymbol} {PosService.MinimumOpeningAmount:N2}.",
                    "Monto Insuficiente",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                txtAmount.Focus();
                txtAmount.SelectAll();
                return;
            }

            OpeningAmount = Math.Round(amt, 2);
            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}
