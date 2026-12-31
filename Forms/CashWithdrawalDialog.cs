using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Forms
{
    public class CashWithdrawalDialog : Form
    {
        private readonly CashSessionDto _session;
        private readonly bool _hideSystemExpected;
        private readonly Dictionary<int, TextBox> _groupInputs = new();
        private readonly Dictionary<int, TextBox> _looseInputs = new();
        private readonly Dictionary<int, Label> _totalQtyLabels = new();
        private readonly Dictionary<int, Label> _denomSubtotals = new();
        private TextBox txtReason = null!;
        private Label lblTotalValue = null!;
        private Button btnCheck = null!;

        public decimal WithdrawnAmount { get; private set; }
        public Dictionary<int, int> SelectedDenominations { get; private set; } = new();
        public string ReasonText { get; private set; } = string.Empty;

        public CashWithdrawalDialog(CashSessionDto session, bool hideSystemExpected = false)
        {
            _session = session;
            _hideSystemExpected = hideSystemExpected;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Text = $"Retiro de Caja - Sesión #{_session.Id:D4}";
            this.ClientSize = new Size(760, 625);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            // Header
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(22, 12, 22, 10)
            };

            var lblTitle = new Label
            {
                Text = $"RETIRO DE EFECTIVO  •  SESIÓN #{_session.Id:D4}",
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(22, 12),
                AutoSize = true
            };

            var lblSub = new Label
            {
                Text = _hideSystemExpected
                    ? $"Cajero: {_session.OpenedByUsername}   |   Sucursal: {_session.Branch}"
                    : $"Cajero: {_session.OpenedByUsername}   |   Sucursal: {_session.Branch}   |   Efectivo Esperado: C$ {_session.ExpectedCash:N2}",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(22, 42),
                AutoSize = true
            };
            pnlHeader.Controls.AddRange(new Control[] { lblTitle, lblSub });

            // Motivo
            var lblReason = new Label
            {
                Text = "Motivo / Concepto del Retiro (*):",
                Location = new Point(24, 90),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85)
            };

            txtReason = new TextBox
            {
                Location = new Point(24, 114),
                Width = 712,
                Text = _hideSystemExpected ? "Retiro parcial de caja POS" : "Retiro / Arqueo de cierre de caja",
                Font = new Font("Segoe UI", 10f)
            };

            // Encabezado de Denominaciones
            var lblDenomTitle = new Label
            {
                Text = "Desglose por Grupos de 50 y Cantidades Sueltas:",
                Location = new Point(24, 152),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42)
            };

            var pnlDenoms = new Panel
            {
                Location = new Point(24, 178),
                Size = new Size(712, 354),
                BackColor = Color.FromArgb(248, 250, 252),
                BorderStyle = BorderStyle.FixedSingle
            };

            // Cabecera de columnas
            var pnlCols = new Panel
            {
                Dock = DockStyle.Top,
                Height = 32,
                BackColor = Color.FromArgb(226, 232, 240)
            };
            pnlCols.Controls.AddRange(new Control[]
            {
                new Label { Text = "Denominación", Location = new Point(16, 7), Size = new Size(120, 20), Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = Color.FromArgb(30, 41, 59) },
                new Label { Text = "Grupos (x50)", Location = new Point(155, 7), Size = new Size(125, 20), TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = Color.FromArgb(30, 41, 59) },
                new Label { Text = "Sueltos", Location = new Point(300, 7), Size = new Size(125, 20), TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = Color.FromArgb(30, 41, 59) },
                new Label { Text = "Total Billetes", Location = new Point(445, 7), Size = new Size(105, 20), TextAlign = ContentAlignment.MiddleRight, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = Color.FromArgb(30, 41, 59) },
                new Label { Text = "Subtotal", Location = new Point(560, 7), Size = new Size(135, 20), TextAlign = ContentAlignment.MiddleRight, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = Color.FromArgb(30, 41, 59) }
            });
            pnlDenoms.Controls.Add(pnlCols);

            int y = 40;
            foreach (int d in CashService.Denominations)
            {
                var lblD = new Label
                {
                    Text = $"C$ {d,4:N0}",
                    Location = new Point(16, y + 4),
                    Size = new Size(120, 24),
                    Font = new Font("Consolas", 11f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(15, 23, 42)
                };

                var txtGroup = CreateNumericTextBox(new Point(155, y + 1), 125);
                var txtLoose = CreateNumericTextBox(new Point(300, y + 1), 125);

                var lblQty = new Label
                {
                    Text = "0 uds",
                    Location = new Point(445, y + 4),
                    Size = new Size(105, 24),
                    TextAlign = ContentAlignment.MiddleRight,
                    Font = new Font("Segoe UI", 9.5f),
                    ForeColor = Color.FromArgb(100, 116, 139)
                };

                var lblSubVal = new Label
                {
                    Text = "C$ 0.00",
                    Location = new Point(560, y + 4),
                    Size = new Size(135, 24),
                    TextAlign = ContentAlignment.MiddleRight,
                    Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(30, 41, 59)
                };

                _groupInputs[d] = txtGroup;
                _looseInputs[d] = txtLoose;
                _totalQtyLabels[d] = lblQty;
                _denomSubtotals[d] = lblSubVal;

                pnlDenoms.Controls.AddRange(new Control[] { lblD, txtGroup, txtLoose, lblQty, lblSubVal });
                y += 34;
            }

            // Footer con Total + Botón Check
            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 74,
                BackColor = Color.FromArgb(241, 245, 249),
                Padding = new Padding(24, 12, 24, 12)
            };

            var lblTotalTitle = new Label
            {
                Text = "TOTAL A RETIRAR:",
                Location = new Point(24, 12),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139)
            };

            lblTotalValue = new Label
            {
                Text = "C$ 0.00",
                Location = new Point(24, 30),
                AutoSize = true,
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                ForeColor = Color.FromArgb(5, 150, 105)
            };

            var btnCancel = new Button
            {
                Text = "Cancelar",
                Location = new Point(476, 17),
                Size = new Size(110, 40),
                BackColor = Color.FromArgb(226, 232, 240),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel,
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderSize = 0;

            btnCheck = new Button
            {
                Text = "✔ Confirmar Retiro",
                Location = new Point(596, 17),
                Size = new Size(140, 40),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnCheck.FlatAppearance.BorderSize = 0;
            btnCheck.Click += (s, e) => ConfirmWithdrawal();

            pnlFooter.Controls.AddRange(new Control[] { lblTotalTitle, lblTotalValue, btnCancel, btnCheck });

            this.Controls.AddRange(new Control[] {
                pnlHeader,
                lblReason, txtReason,
                lblDenomTitle, pnlDenoms,
                pnlFooter
            });

            this.CancelButton = btnCancel;
        }

        private TextBox CreateNumericTextBox(Point location, int width)
        {
            var tb = new TextBox
            {
                Location = location,
                Width = width,
                Text = "0",
                TextAlign = HorizontalAlignment.Right,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                BackColor = Color.White
            };

            tb.Enter += (s, e) =>
            {
                if (tb.Text == "0")
                    tb.Text = string.Empty;
                else
                    tb.SelectAll();
            };

            tb.Leave += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(tb.Text))
                    tb.Text = "0";
            };

            tb.KeyPress += (s, e) =>
            {
                if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
                    e.Handled = true;
            };

            tb.TextChanged += (s, e) => RecalculateTotal();
            return tb;
        }

        private static int ParseIntSafe(string text)
        {
            return int.TryParse(text.Trim(), out int val) && val > 0 ? val : 0;
        }

        private void RecalculateTotal()
        {
            decimal total = 0m;
            foreach (int d in CashService.Denominations)
            {
                int groups = ParseIntSafe(_groupInputs[d].Text);
                int loose = ParseIntSafe(_looseInputs[d].Text);
                int totalBills = (groups * 50) + loose;
                decimal sub = d * totalBills;
                total += sub;

                _totalQtyLabels[d].Text = $"{totalBills} uds";
                _denomSubtotals[d].Text = $"C$ {sub:N2}";
            }
            lblTotalValue.Text = $"C$ {total:N2}";
        }

        private void ConfirmWithdrawal()
        {
            var denoms = new Dictionary<int, int>();
            decimal total = 0m;

            foreach (int d in CashService.Denominations)
            {
                int groups = ParseIntSafe(_groupInputs[d].Text);
                int loose = ParseIntSafe(_looseInputs[d].Text);
                int totalBills = (groups * 50) + loose;

                if (totalBills > 0)
                {
                    denoms[d] = totalBills;
                    total += d * totalBills;
                }
            }

            if (total <= 0)
            {
                MessageBox.Show("Ingrese al menos una denominación mayor a cero.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(txtReason.Text))
            {
                MessageBox.Show("Debe ingresar el motivo del retiro.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtReason.Focus();
                return;
            }

            WithdrawnAmount = total;
            SelectedDenominations = denoms;
            ReasonText = txtReason.Text.Trim();

            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}
