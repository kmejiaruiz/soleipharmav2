using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using SoleipharmaWin.Database;

namespace SoleipharmaPOS.Forms
{
    public class PosCheckoutDialog : Form
    {
        private readonly decimal _totalToPay;
        private RadioButton rbCash = null!;
        private RadioButton rbCard = null!;
        private RadioButton rbMixed = null!;
        private TextBox txtCashReceived = null!;
        private TextBox txtCardAmount = null!;
        private Label lblChange = null!;

        public string PaymentMethod { get; private set; } = "efectivo";
        public decimal CashApplied { get; private set; }
        public decimal CardApplied { get; private set; }
        public decimal ChangeAmount { get; private set; }

        public PosCheckoutDialog(decimal totalToPay)
        {
            _totalToPay = Math.Round(totalToPay, 2);
            InitializeComponent();
            UpdateModeUi();
        }

        private void InitializeComponent()
        {
            this.Text = "Cobrar Venta — POS";
            this.ClientSize = new Size(440, 380);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 82, BackColor = Color.FromArgb(15, 23, 42) };
            pnlTop.Controls.Add(new Label
            {
                Text = "TOTAL A COBRAR",
                Location = new Point(20, 12),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(148, 163, 184)
            });
            pnlTop.Controls.Add(new Label
            {
                Text = $"{DbConfig.CurrencySymbol} {_totalToPay:N2}",
                Location = new Point(20, 34),
                AutoSize = true,
                Font = new Font("Segoe UI", 20f, FontStyle.Bold),
                ForeColor = Color.FromArgb(52, 211, 153)
            });

            var lblMethod = new Label
            {
                Text = "Forma de Pago:",
                Location = new Point(22, 98),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };

            rbCash = new RadioButton { Text = "Efectivo", Location = new Point(22, 124), AutoSize = true, Checked = true, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
            rbCard = new RadioButton { Text = "Tarjeta", Location = new Point(140, 124), AutoSize = true, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
            rbMixed = new RadioButton { Text = "Pago Mixto (Efectivo + Tarjeta)", Location = new Point(240, 124), AutoSize = true, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };

            rbCash.CheckedChanged += (s, e) => { if (rbCash.Checked) UpdateModeUi(); };
            rbCard.CheckedChanged += (s, e) => { if (rbCard.Checked) UpdateModeUi(); };
            rbMixed.CheckedChanged += (s, e) => { if (rbMixed.Checked) UpdateModeUi(); };

            var lblCash = new Label { Text = $"Efectivo Recibido ({DbConfig.CurrencySymbol}):", Location = new Point(22, 162), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtCashReceived = new TextBox { Location = new Point(22, 184), Width = 185, Font = new Font("Segoe UI", 12f, FontStyle.Bold) };
            txtCashReceived.TextChanged += (s, e) => RecalculateChange();

            var lblCard = new Label { Text = $"Monto Tarjeta ({DbConfig.CurrencySymbol}):", Location = new Point(228, 162), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtCardAmount = new TextBox { Location = new Point(228, 184), Width = 185, Font = new Font("Segoe UI", 12f, FontStyle.Bold) };
            txtCardAmount.TextChanged += (s, e) => RecalculateChange();

            lblChange = new Label
            {
                Text = $"Cambio / Vuelto: {DbConfig.CurrencySymbol} 0.00",
                Location = new Point(22, 236),
                Size = new Size(392, 42),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.FromArgb(239, 246, 255),
                ForeColor = Color.FromArgb(30, 58, 138),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold)
            };

            var btnCancel = new Button
            {
                Text = "Cancelar (Esc)",
                Location = new Point(22, 314),
                Size = new Size(135, 42),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel
            };
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

            var btnPay = new Button
            {
                Text = "✔ Confirmar Cobro",
                Location = new Point(168, 314),
                Size = new Size(246, 42),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnPay.FlatAppearance.BorderSize = 0;
            btnPay.Click += (s, e) => ConfirmPayment();

            this.Controls.AddRange(new Control[]
            {
                pnlTop, lblMethod, rbCash, rbCard, rbMixed,
                lblCash, txtCashReceived, lblCard, txtCardAmount,
                lblChange, btnCancel, btnPay
            });
            this.AcceptButton = btnPay;
            this.CancelButton = btnCancel;
        }

        private void UpdateModeUi()
        {
            if (rbCash.Checked)
            {
                txtCashReceived.Enabled = true;
                txtCardAmount.Enabled = false;
                txtCardAmount.Text = "0.00";
                txtCashReceived.Text = _totalToPay.ToString("0.00", CultureInfo.InvariantCulture);
                txtCashReceived.Focus();
                txtCashReceived.SelectAll();
            }
            else if (rbCard.Checked)
            {
                txtCashReceived.Enabled = false;
                txtCashReceived.Text = "0.00";
                txtCardAmount.Enabled = true;
                txtCardAmount.Text = _totalToPay.ToString("0.00", CultureInfo.InvariantCulture);
            }
            else
            {
                txtCashReceived.Enabled = true;
                txtCardAmount.Enabled = true;
                decimal half = Math.Round(_totalToPay / 2m, 2);
                txtCashReceived.Text = half.ToString("0.00", CultureInfo.InvariantCulture);
                txtCardAmount.Text = (_totalToPay - half).ToString("0.00", CultureInfo.InvariantCulture);
                txtCashReceived.Focus();
                txtCashReceived.SelectAll();
            }
            RecalculateChange();
        }

        private static decimal ParseAmt(TextBox tb)
        {
            string raw = tb.Text.Trim().Replace(",", ".");
            return decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal v) ? Math.Max(0m, v) : 0m;
        }

        private void RecalculateChange()
        {
            decimal cashIn = ParseAmt(txtCashReceived);
            decimal cardIn = ParseAmt(txtCardAmount);
            decimal totalIn = cashIn + cardIn;
            decimal diff = totalIn - _totalToPay;

            if (diff >= 0)
            {
                lblChange.Text = $"Cambio / Vuelto: {DbConfig.CurrencySymbol} {diff:N2}";
                lblChange.ForeColor = Color.FromArgb(5, 150, 105);
            }
            else
            {
                lblChange.Text = $"Faltante: {DbConfig.CurrencySymbol} {Math.Abs(diff):N2}";
                lblChange.ForeColor = Color.FromArgb(220, 38, 38);
            }
        }

        private void ConfirmPayment()
        {
            decimal cashIn = ParseAmt(txtCashReceived);
            decimal cardIn = ParseAmt(txtCardAmount);

            if (rbCash.Checked)
            {
                if (cashIn < _totalToPay)
                {
                    MessageBox.Show("El efectivo recibido es menor al total a cobrar.", "Cobro Incompleto", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtCashReceived.Focus();
                    return;
                }
                PaymentMethod = "efectivo";
                CashApplied = _totalToPay;
                CardApplied = 0m;
                ChangeAmount = Math.Round(cashIn - _totalToPay, 2);
            }
            else if (rbCard.Checked)
            {
                if (Math.Abs(cardIn - _totalToPay) > 0.01m)
                {
                    MessageBox.Show($"El monto con tarjeta debe ser igual a {DbConfig.CurrencySymbol} {_totalToPay:N2}.", "Cobro Tarjeta", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtCardAmount.Focus();
                    return;
                }
                PaymentMethod = "tarjeta";
                CashApplied = 0m;
                CardApplied = _totalToPay;
                ChangeAmount = 0m;
            }
            else
            {
                if (cashIn <= 0 || cardIn <= 0)
                {
                    MessageBox.Show("En pago mixto debe ingresar montos mayores a 0 tanto en Efectivo como en Tarjeta.", "Pago Mixto", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (cardIn >= _totalToPay)
                {
                    MessageBox.Show("El monto de tarjeta no puede cubrir o exceder el total en un pago mixto.", "Pago Mixto", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (cashIn + cardIn < _totalToPay)
                {
                    MessageBox.Show("La suma de Efectivo + Tarjeta es menor al total a cobrar.", "Cobro Incompleto", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                PaymentMethod = "mixto";
                CardApplied = Math.Round(cardIn, 2);
                CashApplied = Math.Round(_totalToPay - CardApplied, 2);
                ChangeAmount = Math.Round((cashIn + cardIn) - _totalToPay, 2);
            }

            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}
