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
        private readonly decimal _usdRate;
        private Button btnModeCash = null!;
        private Button btnModeCard = null!;
        private Button btnModeTransfer = null!;
        private Button btnModeMixed = null!;
        private string _selectedMode = "efectivo";

        private Label lblCard = null!;
        private TextBox txtCashReceived = null!;
        private TextBox txtUsdReceived = null!;
        private Label lblUsdEquiv = null!;
        private TextBox txtCardAmount = null!;
        private FlowLayoutPanel flpQuickCash = null!;
        private Label lblChange = null!;

        public string PaymentMethod { get; private set; } = "efectivo";
        public decimal CashApplied { get; private set; }
        public decimal CardApplied { get; private set; }
        public decimal ChangeAmount { get; private set; }

        public PosCheckoutDialog(decimal totalToPay, decimal usdExchangeRate = 36.62m)
        {
            _totalToPay = Math.Round(totalToPay, 2);
            _usdRate = usdExchangeRate > 0 ? usdExchangeRate : 36.62m;
            InitializeComponent();
            SelectMode("efectivo");
        }

        private void InitializeComponent()
        {
            var cur = DbConfig.CurrencySymbol;

            Text = "Cobrar Venta — POS";
            ClientSize = new Size(490, 520);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 88,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(22, 12, 22, 12)
            };
            pnlTop.Controls.Add(new Label
            {
                Text = "TOTAL A COBRAR",
                Location = new Point(22, 12),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(148, 163, 184)
            });
            pnlTop.Controls.Add(new Label
            {
                Text = $"{cur} {_totalToPay:N2}",
                Location = new Point(20, 34),
                AutoSize = true,
                Font = new Font("Segoe UI", 23f, FontStyle.Bold),
                ForeColor = Color.FromArgb(52, 211, 153)
            });
            decimal totalUsd = Math.Round(_totalToPay / _usdRate, 2);
            pnlTop.Controls.Add(new Label
            {
                Text = $"USD $ {totalUsd:N2}\nTasa: {cur} {_usdRate:N2}",
                Location = new Point(280, 20),
                Size = new Size(190, 48),
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(148, 163, 184)
            });

            var lblMethod = new Label
            {
                Text = "SELECCIONE FORMA DE PAGO",
                Location = new Point(22, 102),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139)
            };

            btnModeCash = CreateModeButton("Efectivo", 22, 126, 106);
            btnModeCard = CreateModeButton("Tarjeta", 135, 126, 106);
            btnModeTransfer = CreateModeButton("Transferencia", 248, 126, 108);
            btnModeMixed = CreateModeButton("Pago Mixto", 363, 126, 105);

            btnModeCash.Click += (_, _) => SelectMode("efectivo");
            btnModeCard.Click += (_, _) => SelectMode("tarjeta");
            btnModeTransfer.Click += (_, _) => SelectMode("transferencia");
            btnModeMixed.Click += (_, _) => SelectMode("mixto");

            var lblCash = new Label
            {
                Text = $"Efectivo Recibido ({cur}):",
                Location = new Point(22, 184),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };
            txtCashReceived = new TextBox
            {
                Location = new Point(22, 208),
                Width = 214,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                TextAlign = HorizontalAlignment.Right
            };
            txtCashReceived.TextChanged += (_, _) => RecalculateChange();

            lblCard = new Label
            {
                Text = $"Monto Tarjeta ({cur}):",
                Location = new Point(254, 184),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };
            txtCardAmount = new TextBox
            {
                Location = new Point(254, 208),
                Width = 214,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                TextAlign = HorizontalAlignment.Right
            };
            txtCardAmount.TextChanged += (_, _) => RecalculateChange();

            flpQuickCash = new FlowLayoutPanel
            {
                Location = new Point(22, 250),
                Size = new Size(446, 36),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };

            AddQuickCashBtn("Exacto", () =>
            {
                txtUsdReceived.Text = "0.00";
                txtCashReceived.Text = _totalToPay.ToString("0.00", CultureInfo.InvariantCulture);
            });
            foreach (var bill in new[] { 100m, 200m, 500m, 1000m })
            {
                decimal addAmt = bill;
                AddQuickCashBtn($"+{cur} {bill:0}", () =>
                {
                    decimal current = ParseAmt(txtCashReceived);
                    txtCashReceived.Text = (current + addAmt).ToString("0.00", CultureInfo.InvariantCulture);
                });
            }

            var lblUsd = new Label
            {
                Text = $"Efectivo Recibido en Dólares (USD $) — Tasa {cur} {_usdRate:N2}:",
                Location = new Point(22, 294),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(21, 128, 61)
            };
            txtUsdReceived = new TextBox
            {
                Location = new Point(22, 316),
                Width = 214,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                TextAlign = HorizontalAlignment.Right,
                Text = "0.00"
            };
            txtUsdReceived.Enter += (_, _) =>
            {
                if (ParseAmt(txtUsdReceived) == 0m && Math.Abs(ParseAmt(txtCashReceived) - _totalToPay) < 0.01m)
                    txtCashReceived.Text = "0.00";
                txtUsdReceived.SelectAll();
            };
            txtUsdReceived.TextChanged += (_, _) => RecalculateChange();

            lblUsdEquiv = new Label
            {
                Text = $"Equiv.: {cur} 0.00",
                Location = new Point(254, 316),
                Size = new Size(214, 30),
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = Color.FromArgb(51, 65, 85),
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(0, 0, 8, 0),
                Font = new Font("Segoe UI", 10f, FontStyle.Bold)
            };

            lblChange = new Label
            {
                Text = $"Cambio / Vuelto: {cur} 0.00",
                Location = new Point(22, 366),
                Size = new Size(446, 52),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.FromArgb(240, 253, 244),
                ForeColor = Color.FromArgb(21, 128, 61),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold)
            };

            var btnCancel = new Button
            {
                Text = "Cancelar (Esc)",
                Location = new Point(22, 448),
                Size = new Size(150, 46),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel,
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

            var btnPay = new Button
            {
                Text = "✔ Confirmar Cobro",
                Location = new Point(184, 448),
                Size = new Size(284, 46),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnPay.FlatAppearance.BorderSize = 0;
            btnPay.Click += (_, _) => ConfirmPayment();

            Controls.AddRange(new Control[]
            {
                pnlTop, lblMethod, btnModeCash, btnModeCard, btnModeTransfer, btnModeMixed,
                lblCash, txtCashReceived, lblCard, txtCardAmount,
                flpQuickCash, lblUsd, txtUsdReceived, lblUsdEquiv, lblChange, btnCancel, btnPay
            });
            AcceptButton = btnPay;
            CancelButton = btnCancel;
        }

        private static Button CreateModeButton(string text, int x, int y, int width)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, 40),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.8f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 1;
            return btn;
        }

        private void AddQuickCashBtn(string text, Action onClick)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                Height = 30,
                Margin = new Padding(0, 0, 8, 0),
                Padding = new Padding(8, 0, 8, 0),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btn.Click += (_, _) => onClick();
            flpQuickCash.Controls.Add(btn);
        }

        private void SelectMode(string mode)
        {
            _selectedMode = mode;
            StyleModeButton(btnModeCash, mode == "efectivo");
            StyleModeButton(btnModeCard, mode == "tarjeta");
            StyleModeButton(btnModeTransfer, mode == "transferencia");
            StyleModeButton(btnModeMixed, mode == "mixto");
            UpdateModeUi();
        }

        private static void StyleModeButton(Button btn, bool active)
        {
            btn.BackColor = active ? Color.FromArgb(37, 99, 235) : Color.FromArgb(248, 250, 252);
            btn.ForeColor = active ? Color.White : Color.FromArgb(51, 65, 85);
            btn.FlatAppearance.BorderColor = active ? Color.FromArgb(29, 78, 216) : Color.FromArgb(203, 213, 225);
        }

        private void UpdateModeUi()
        {
            var cur = DbConfig.CurrencySymbol;
            if (_selectedMode == "efectivo")
            {
                lblCard.Text = $"Monto Tarjeta ({cur}):";
                txtCashReceived.Enabled = true;
                txtUsdReceived.Enabled = true;
                txtUsdReceived.Text = "0.00";
                txtCardAmount.Enabled = false;
                flpQuickCash.Enabled = true;
                txtCardAmount.Text = "0.00";
                txtCashReceived.Text = _totalToPay.ToString("0.00", CultureInfo.InvariantCulture);
                txtCashReceived.Focus();
                txtCashReceived.SelectAll();
            }
            else if (_selectedMode == "tarjeta" || _selectedMode == "transferencia")
            {
                lblCard.Text = _selectedMode == "transferencia"
                    ? $"Monto Transferencia ({cur}):"
                    : $"Monto Tarjeta ({cur}):";
                txtCashReceived.Enabled = false;
                txtUsdReceived.Enabled = false;
                txtUsdReceived.Text = "0.00";
                flpQuickCash.Enabled = false;
                txtCashReceived.Text = "0.00";
                txtCardAmount.Enabled = true;
                txtCardAmount.Text = _totalToPay.ToString("0.00", CultureInfo.InvariantCulture);
                txtCardAmount.Focus();
                txtCardAmount.SelectAll();
            }
            else
            {
                lblCard.Text = $"Monto Tarjeta ({cur}):";
                txtCashReceived.Enabled = true;
                txtUsdReceived.Enabled = true;
                txtUsdReceived.Text = "0.00";
                txtCardAmount.Enabled = true;
                flpQuickCash.Enabled = true;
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
            decimal nioIn = ParseAmt(txtCashReceived);
            decimal usdIn = ParseAmt(txtUsdReceived);
            decimal usdEquiv = Math.Round(usdIn * _usdRate, 2);
            lblUsdEquiv.Text = $"Equiv.: {DbConfig.CurrencySymbol} {usdEquiv:N2}";

            decimal cashIn = nioIn + usdEquiv;
            decimal cardIn = ParseAmt(txtCardAmount);
            decimal totalIn = cashIn + cardIn;
            decimal diff = totalIn - _totalToPay;

            if (diff >= 0)
            {
                lblChange.Text = $"Cambio / Vuelto: {DbConfig.CurrencySymbol} {diff:N2}";
                lblChange.BackColor = Color.FromArgb(240, 253, 244);
                lblChange.ForeColor = Color.FromArgb(21, 128, 61);
            }
            else
            {
                lblChange.Text = $"Faltante: {DbConfig.CurrencySymbol} {Math.Abs(diff):N2}";
                lblChange.BackColor = Color.FromArgb(254, 242, 242);
                lblChange.ForeColor = Color.FromArgb(220, 38, 38);
            }
        }

        private void ConfirmPayment()
        {
            decimal cashIn = ParseAmt(txtCashReceived) + Math.Round(ParseAmt(txtUsdReceived) * _usdRate, 2);
            decimal cardIn = ParseAmt(txtCardAmount);

            if (_selectedMode == "efectivo")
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
            else if (_selectedMode == "tarjeta" || _selectedMode == "transferencia")
            {
                string labelMode = _selectedMode == "transferencia" ? "transferencia" : "tarjeta";
                if (Math.Abs(cardIn - _totalToPay) > 0.01m)
                {
                    MessageBox.Show($"El monto por {labelMode} debe ser igual a {DbConfig.CurrencySymbol} {_totalToPay:N2}.", $"Cobro {labelMode}", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtCardAmount.Focus();
                    return;
                }
                PaymentMethod = _selectedMode;
                CashApplied = 0m;
                CardApplied = _selectedMode == "tarjeta" ? _totalToPay : 0m;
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

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
