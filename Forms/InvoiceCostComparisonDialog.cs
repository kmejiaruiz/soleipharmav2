using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using SoleipharmaWin.Database;

namespace SoleipharmaWin.Forms
{
    public class InvoiceCostComparisonDialog : Form
    {
        private readonly decimal _systemSubtotal;
        private readonly decimal _systemDiscount;
        private readonly decimal _systemTax;
        private readonly decimal _systemTotal;
        private readonly int _qtyExcessCount;
        private readonly DateTime _invoiceDate;
        private readonly string _branchName;

        private DataGridView dgvInvoices = null!;
        private Label lblDiscrepancyStatus = null!;
        private Button btnConfirm = null!;
        private Button btnCancel = null!;
        private bool _updatingGrid = false;

        public string InvoiceNumber { get; private set; }
        public decimal InvoiceSubtotal { get; private set; }
        public decimal InvoiceTax { get; private set; }
        public decimal InvoiceTotal => InvoiceSubtotal + InvoiceTax;

        public InvoiceCostComparisonDialog(
            decimal systemSubtotal,
            decimal systemTax,
            int qtyExcessCount,
            decimal initialInvoiceSubtotal = 0,
            decimal initialInvoiceTax = 0,
            string invoiceNumber = "",
            DateTime? invoiceDate = null,
            decimal systemDiscount = 0,
            string branchName = "")
        {
            _systemSubtotal = Math.Round(systemSubtotal, 2);
            _systemDiscount = Math.Round(systemDiscount, 2);
            _systemTax = Math.Round(systemTax, 2);
            _systemTotal = Math.Round(_systemSubtotal + _systemTax, 2);
            _qtyExcessCount = qtyExcessCount;
            _invoiceDate = invoiceDate ?? DateTime.Today;
            _branchName = branchName;

            InvoiceNumber = invoiceNumber ?? "";
            InvoiceSubtotal = initialInvoiceSubtotal > 0 ? Math.Round(initialInvoiceSubtotal, 2) : _systemSubtotal;
            InvoiceTax = initialInvoiceTax > 0 ? Math.Round(initialInvoiceTax, 2) : _systemTax;

            InitializeComponent();
            LoadRows();
            CalculateAndCompare();
        }

        private void InitializeComponent()
        {
            string branchTag = string.IsNullOrWhiteSpace(_branchName) ? "" : $" — {_branchName}";
            this.Text = $"Facturas Asociadas a Entrada de Mercadería{branchTag}";
            this.ClientSize = new Size(940, 390);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.FromArgb(248, 250, 252);
            this.Font = new Font("Segoe UI", 9.5f);

            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 58,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(18, 10, 18, 10)
            };

            var lblTitle = new Label
            {
                Text = "📄 Facturas Asociadas a Entrada de Mercadería (Sistema vs. Factura Física)",
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(18, 10),
                AutoSize = true
            };

            var lblSub = new Label
            {
                Text = "Edite la Línea 2 (Factura Física) con los valores reales del documento para calcular diferencias y validar la entrada.",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(18, 34),
                AutoSize = true
            };
            pnlHeader.Controls.AddRange(new Control[] { lblTitle, lblSub });

            var pnlCenter = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16, 14, 16, 10)
            };

            dgvInvoices = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                SelectionMode = DataGridViewSelectionMode.CellSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 34 },
                Font = new Font("Segoe UI", 9.2f)
            };
            dgvInvoices.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvInvoices.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvInvoices.ColumnHeadersHeight = 32;
            dgvInvoices.EnableHeadersVisualStyles = false;

            dgvInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Línea", Name = "colLine", FillWeight = 16, ReadOnly = true });
            dgvInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Factura ✏", Name = "colFact", FillWeight = 14 });
            dgvInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha", Name = "colDate", FillWeight = 11, ReadOnly = true });
            dgvInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Subtotal Grv. ✏", Name = "colSubGrv", FillWeight = 13, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Subtotal Ex. ✏", Name = "colSubEx", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Desc. Grv. ✏", Name = "colDesc", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Impuesto ✏", Name = "colTax", FillWeight = 12, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Total", Name = "colTotal", FillWeight = 13, ReadOnly = true, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9.2f, FontStyle.Bold) } });

            dgvInvoices.CellEndEdit += DgvInvoices_CellEndEdit;
            pnlCenter.Controls.Add(dgvInvoices);

            var pnlNotice = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 44,
                BackColor = Color.White,
                Padding = new Padding(16, 6, 16, 6)
            };
            lblDiscrepancyStatus = new Label
            {
                Text = "Evaluando discrepancias...",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(16, 185, 129),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            pnlNotice.Controls.Add(lblDiscrepancyStatus);

            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 60,
                BackColor = Color.FromArgb(241, 245, 249),
                Padding = new Padding(16, 10, 16, 10)
            };

            btnCancel = new Button
            {
                Text = "Cancelar (Esc)",
                Location = new Point(16, 11),
                Size = new Size(135, 38),
                BackColor = Color.White,
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnCancel.Click += (s, e) => { this.DialogResult = DialogResult.Cancel; this.Close(); };

            btnConfirm = new Button
            {
                Text = "✔ Confirmar y Aplicar Montos",
                Location = new Point(660, 11),
                Size = new Size(264, 38),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnConfirm.FlatAppearance.BorderSize = 0;
            btnConfirm.Click += (s, e) => ConfirmValues();

            pnlBottom.Controls.AddRange(new Control[] { btnCancel, btnConfirm });

            this.Controls.Add(pnlCenter);
            this.Controls.Add(pnlNotice);
            this.Controls.Add(pnlBottom);
            this.Controls.Add(pnlHeader);
            this.CancelButton = btnCancel;
        }

        private void LoadRows()
        {
            _updatingGrid = true;
            try
            {
                dgvInvoices.Rows.Clear();
                string dateStr = _invoiceDate.ToString("dd/MM/yyyy");
                string factStr = string.IsNullOrWhiteSpace(InvoiceNumber) ? "—" : InvoiceNumber;

                // Línea 1: Sistema
                int rSys = dgvInvoices.Rows.Add(
                    "1 - Sistema",
                    factStr,
                    dateStr,
                    _systemSubtotal.ToString("N2"),
                    "0.00",
                    _systemDiscount.ToString("N2"),
                    _systemTax.ToString("N2"),
                    _systemTotal.ToString("N2")
                );
                dgvInvoices.Rows[rSys].ReadOnly = true;
                dgvInvoices.Rows[rSys].DefaultCellStyle.BackColor = Color.FromArgb(239, 246, 255);
                dgvInvoices.Rows[rSys].DefaultCellStyle.ForeColor = Color.FromArgb(30, 58, 138);
                dgvInvoices.Rows[rSys].DefaultCellStyle.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);

                // Línea 2: Factura Física (editable)
                int rInv = dgvInvoices.Rows.Add(
                    "2 - Factura Física",
                    InvoiceNumber,
                    dateStr,
                    InvoiceSubtotal.ToString("0.00", CultureInfo.InvariantCulture),
                    "0.00",
                    "0.00",
                    InvoiceTax.ToString("0.00", CultureInfo.InvariantCulture),
                    InvoiceTotal.ToString("N2")
                );
                dgvInvoices.Rows[rInv].DefaultCellStyle.BackColor = Color.White;
                dgvInvoices.Rows[rInv].Cells["colFact"].Style.BackColor = Color.FromArgb(254, 249, 195);
                dgvInvoices.Rows[rInv].Cells["colSubGrv"].Style.BackColor = Color.FromArgb(240, 253, 244);
                dgvInvoices.Rows[rInv].Cells["colSubEx"].Style.BackColor = Color.FromArgb(240, 253, 244);
                dgvInvoices.Rows[rInv].Cells["colDesc"].Style.BackColor = Color.FromArgb(240, 253, 244);
                dgvInvoices.Rows[rInv].Cells["colTax"].Style.BackColor = Color.FromArgb(240, 253, 244);
            }
            finally
            {
                _updatingGrid = false;
            }
        }

        private void DgvInvoices_CellEndEdit(object? sender, DataGridViewCellEventArgs e)
        {
            if (_updatingGrid || e.RowIndex != 1) return;

            _updatingGrid = true;
            try
            {
                var row = dgvInvoices.Rows[1];
                InvoiceNumber = (row.Cells["colFact"].Value?.ToString() ?? "").Trim();

                decimal subGrv = ParseCellDecimal(row.Cells["colSubGrv"].Value);
                decimal subEx = ParseCellDecimal(row.Cells["colSubEx"].Value);
                decimal descGrv = ParseCellDecimal(row.Cells["colDesc"].Value);
                decimal netGrv = Math.Max(0m, subGrv - descGrv);

                if (e.ColumnIndex == dgvInvoices.Columns["colSubGrv"]!.Index ||
                    e.ColumnIndex == dgvInvoices.Columns["colDesc"]!.Index)
                {
                    InvoiceTax = Math.Round(netGrv * 0.15m, 2);
                    row.Cells["colTax"].Value = InvoiceTax.ToString("0.00", CultureInfo.InvariantCulture);
                }
                else
                {
                    InvoiceTax = Math.Max(0m, ParseCellDecimal(row.Cells["colTax"].Value));
                }

                InvoiceSubtotal = Math.Round(netGrv + Math.Max(0m, subEx), 2);
                row.Cells["colTotal"].Value = InvoiceTotal.ToString("N2");
            }
            finally
            {
                _updatingGrid = false;
            }

            CalculateAndCompare();
        }

        private static decimal ParseCellDecimal(object? val)
        {
            string raw = (val?.ToString() ?? "0").Trim().Replace(",", ".");
            return decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal d) ? Math.Max(0m, d) : 0m;
        }

        private void CalculateAndCompare()
        {
            string cur = DbConfig.CurrencySymbol;
            bool hasCostDiff = InvoiceTotal > _systemTotal;
            bool hasQtyExcess = _qtyExcessCount > 0;

            if (hasCostDiff && hasQtyExcess)
            {
                decimal diff = InvoiceTotal - _systemTotal;
                lblDiscrepancyStatus.Text = $"⚠️ NOTA DE DÉBITO (AMBOS): Factura excede al sistema por {cur} {diff:N2} y hay {_qtyExcessCount} producto(s) con exceso de cantidad.";
                lblDiscrepancyStatus.ForeColor = Color.FromArgb(220, 38, 38);
            }
            else if (hasCostDiff)
            {
                decimal diff = InvoiceTotal - _systemTotal;
                lblDiscrepancyStatus.Text = $"⚠️ NOTA DE DÉBITO (POR COSTOS): Total Factura es {cur} {diff:N2} mayor al Total Sistema.";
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
            if (InvoiceSubtotal <= 0)
            {
                MessageBox.Show("Por favor ingrese un subtotal de factura física válido mayor a 0.", "Subtotal Inválido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                dgvInvoices.CurrentCell = dgvInvoices.Rows[1].Cells["colSubGrv"];
                dgvInvoices.BeginEdit(true);
                return;
            }

            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}
