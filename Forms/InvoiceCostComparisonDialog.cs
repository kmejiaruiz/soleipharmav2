using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Forms
{
    public class InvoiceCostComparisonDialog : Form
    {
        private readonly decimal _systemSubtotal;
        private readonly decimal _systemTax;
        private readonly decimal _systemTotal;
        private readonly int _qtyExcessCount;

        private TextBox txtInvoiceSubtotal = null!;
        private TextBox txtInvoiceTax = null!;
        private Label lblCalculatedInvoiceTotal = null!;
        private Label lblDiscrepancyStatus = null!;
        private Button btnConfirm = null!;
        private Button btnCancel = null!;

        public decimal InvoiceSubtotal { get; private set; }
        public decimal InvoiceTax { get; private set; }
        public decimal InvoiceTotal => InvoiceSubtotal + InvoiceTax;

        public InvoiceCostComparisonDialog(
            decimal systemSubtotal,
            decimal systemTax,
            int qtyExcessCount,
            decimal initialInvoiceSubtotal = 0,
            decimal initialInvoiceTax = 0)
        {
            _systemSubtotal = systemSubtotal;
            _systemTax = systemTax;
            _systemTotal = systemSubtotal + systemTax;
            _qtyExcessCount = qtyExcessCount;

            InvoiceSubtotal = initialInvoiceSubtotal > 0 ? initialInvoiceSubtotal : _systemSubtotal;
            InvoiceTax = initialInvoiceTax > 0 ? initialInvoiceTax : _systemTax;

            InitializeComponent();
            CalculateAndCompare();
        }

        private void InitializeComponent()
        {
            this.Text = "Comparación de Costos y Factura Física - Soleipharma";
            this.Size = new Size(820, 520);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.FromArgb(248, 250, 252);
            this.Font = new Font("Segoe UI", 9.5f);

            // 1. Título Superior
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 70,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(20, 12, 20, 12)
            };

            var lblTitle = new Label
            {
                Text = "💰 Comparación de Costos: Sistema vs. Factura Física",
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(20, 12),
                AutoSize = true
            };

            var lblSub = new Label
            {
                Text = "Verifique los montos del sistema y digite los valores de la factura física para el cálculo de discrepancias.",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(22, 38),
                AutoSize = true
            };

            pnlHeader.Controls.AddRange(new Control[] { lblTitle, lblSub });

            // 2. Contenedor de las dos tarjetas (Azul y Celeste)
            var pnlCards = new Panel
            {
                Location = new Point(20, 85),
                Size = new Size(765, 260),
                BackColor = Color.Transparent
            };

            // ── TARJETA AZUL (Montos del Sistema) ──────────────────────────
            var cardSystem = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(370, 260),
                BackColor = Color.FromArgb(29, 78, 216), // Color Azul oscuro / real
                Padding = new Padding(20)
            };

            var lblCardSysTitle = new Label
            {
                Text = "🖥️ MONTOS DEL SISTEMA",
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(20, 15),
                AutoSize = true
            };

            var lblSysSubTitle = new Label
            {
                Text = "Subtotal Sistema (Calculado):",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(191, 219, 254),
                Location = new Point(20, 55),
                AutoSize = true
            };

            var lblSysSubVal = new Label
            {
                Text = $"C$ {_systemSubtotal:N2}",
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(20, 75),
                AutoSize = true
            };

            var lblSysTaxTitle = new Label
            {
                Text = "IVA Sistema (15%):",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(191, 219, 254),
                Location = new Point(20, 115),
                AutoSize = true
            };

            var lblSysTaxVal = new Label
            {
                Text = $"C$ {_systemTax:N2}",
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(20, 135),
                AutoSize = true
            };

            var lblSysTotalTitle = new Label
            {
                Text = "TOTAL SISTEMA:",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(147, 197, 253),
                Location = new Point(20, 180),
                AutoSize = true
            };

            var lblSysTotalVal = new Label
            {
                Text = $"C$ {_systemTotal:N2}",
                Font = new Font("Segoe UI", 18f, FontStyle.Bold),
                ForeColor = Color.FromArgb(254, 240, 138), // Amarillo suave para resaltar
                Location = new Point(20, 202),
                AutoSize = true
            };

            cardSystem.Controls.AddRange(new Control[] {
                lblCardSysTitle,
                lblSysSubTitle, lblSysSubVal,
                lblSysTaxTitle, lblSysTaxVal,
                lblSysTotalTitle, lblSysTotalVal
            });

            // ── TARJETA CELESTE (Ingreso a Mano de Factura) ────────────────
            var cardInvoice = new Panel
            {
                Location = new Point(395, 0),
                Size = new Size(370, 260),
                BackColor = Color.FromArgb(224, 242, 254), // Color Celeste suave
                Padding = new Padding(20)
            };

            var lblCardInvTitle = new Label
            {
                Text = "📄 FACTURA FÍSICA (Ingreso a Mano)",
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Color.FromArgb(3, 105, 161), // Celeste intenso
                Location = new Point(20, 15),
                AutoSize = true
            };

            var lblInvSubTitle = new Label
            {
                Text = "Subtotal Factura (*):",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(14, 116, 144),
                Location = new Point(20, 55),
                AutoSize = true
            };

            txtInvoiceSubtotal = new TextBox
            {
                Location = new Point(20, 75),
                Width = 220,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Text = InvoiceSubtotal > 0 ? InvoiceSubtotal.ToString("N2") : "",
                BackColor = Color.White
            };
            txtInvoiceSubtotal.TextChanged += (s, e) => OnSubtotalInputChanged();

            var lblInvTaxTitle = new Label
            {
                Text = "IVA Factura (*):",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(14, 116, 144),
                Location = new Point(20, 115),
                AutoSize = true
            };

            txtInvoiceTax = new TextBox
            {
                Location = new Point(20, 135),
                Width = 220,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Text = InvoiceTax > 0 ? InvoiceTax.ToString("N2") : "",
                BackColor = Color.White
            };
            txtInvoiceTax.TextChanged += (s, e) => CalculateAndCompare();

            var lblInvTotalTitle = new Label
            {
                Text = "TOTAL FACTURA (Calculado solo):",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(3, 105, 161),
                Location = new Point(20, 180),
                AutoSize = true
            };

            lblCalculatedInvoiceTotal = new Label
            {
                Text = "C$ 0.00",
                Font = new Font("Segoe UI", 18f, FontStyle.Bold),
                ForeColor = Color.FromArgb(2, 132, 199),
                Location = new Point(20, 202),
                AutoSize = true
            };

            cardInvoice.Controls.AddRange(new Control[] {
                lblCardInvTitle,
                lblInvSubTitle, txtInvoiceSubtotal,
                lblInvTaxTitle, txtInvoiceTax,
                lblInvTotalTitle, lblCalculatedInvoiceTotal
            });

            pnlCards.Controls.AddRange(new Control[] { cardSystem, cardInvoice });

            // 3. Panel de Análisis de Discrepancia
            var pnlNotice = new Panel
            {
                Location = new Point(20, 355),
                Size = new Size(765, 45),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(12, 10, 12, 10)
            };

            lblDiscrepancyStatus = new Label
            {
                Text = "Evaluando discrepancias...",
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.FromArgb(16, 185, 129),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };

            pnlNotice.Controls.Add(lblDiscrepancyStatus);

            // 4. Panel Inferior de Botones
            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 65,
                BackColor = Color.White,
                Padding = new Padding(20, 12, 20, 12)
            };

            btnCancel = new Button
            {
                Text = "Cancelar",
                Location = new Point(20, 14),
                Size = new Size(130, 38),
                BackColor = Color.FromArgb(241, 245, 249),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnCancel.Click += (s, e) => { this.DialogResult = DialogResult.Cancel; this.Close(); };

            btnConfirm = new Button
            {
                Text = "✔️ Confirmar y Guardar Montos de Factura",
                Location = new Point(430, 14),
                Size = new Size(355, 38),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnConfirm.FlatAppearance.BorderSize = 0;
            btnConfirm.Click += (s, e) => ConfirmValues();

            pnlBottom.Controls.AddRange(new Control[] { btnCancel, btnConfirm });

            this.Controls.AddRange(new Control[] {
                pnlHeader,
                pnlCards,
                pnlNotice,
                pnlBottom
            });
        }

        private void OnSubtotalInputChanged()
        {
            if (decimal.TryParse(txtInvoiceSubtotal.Text.Trim(), out decimal sub) && sub >= 0)
            {
                decimal autoTax = Math.Round(sub * 0.15m, 2);
                txtInvoiceTax.Text = autoTax.ToString("N2");
            }
            CalculateAndCompare();
        }

        private void CalculateAndCompare()
        {
            decimal.TryParse(txtInvoiceSubtotal.Text.Trim(), out decimal invSub);
            decimal.TryParse(txtInvoiceTax.Text.Trim(), out decimal invTax);
            decimal invTotal = invSub + invTax;

            lblCalculatedInvoiceTotal.Text = $"C$ {invTotal:N2}";

            bool hasCostDiff = invTotal > _systemTotal;
            bool hasQtyExcess = _qtyExcessCount > 0;

            if (hasCostDiff && hasQtyExcess)
            {
                decimal diff = invTotal - _systemTotal;
                lblDiscrepancyStatus.Text = $"⚠️ NOTA DE DÉBITO (AMBOS): Factura excede al sistema por C$ {diff:N2} y hay {_qtyExcessCount} producto(s) con exceso de cantidad.";
                lblDiscrepancyStatus.ForeColor = Color.FromArgb(220, 38, 38);
            }
            else if (hasCostDiff)
            {
                decimal diff = invTotal - _systemTotal;
                lblDiscrepancyStatus.Text = $"⚠️ NOTA DE DÉBITO (POR COSTOS): Total Factura es C$ {diff:N2} mayor al Total Sistema.";
                lblDiscrepancyStatus.ForeColor = Color.FromArgb(217, 119, 6);
            }
            else if (hasQtyExcess)
            {
                lblDiscrepancyStatus.Text = $"⚠️ NOTA DE DÉBITO (POR CANTIDADES): Hay {_qtyExcessCount} producto(s) con cantidades recibidas mayores a lo pedido.";
                lblDiscrepancyStatus.ForeColor = Color.FromArgb(147, 51, 234);
            }
            else
            {
                lblDiscrepancyStatus.Text = "● Montos y cantidades coinciden. No se generará Nota de Débito.";
                lblDiscrepancyStatus.ForeColor = Color.FromArgb(16, 185, 129);
            }
        }

        private void ConfirmValues()
        {
            if (!decimal.TryParse(txtInvoiceSubtotal.Text.Trim(), out decimal sub) || sub <= 0)
            {
                MessageBox.Show("Por favor ingrese un subtotal de factura física válido mayor a 0.", "Subtotal Inválido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtInvoiceSubtotal.Focus();
                return;
            }

            decimal.TryParse(txtInvoiceTax.Text.Trim(), out decimal tax);

            InvoiceSubtotal = sub;
            InvoiceTax = tax;

            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}
