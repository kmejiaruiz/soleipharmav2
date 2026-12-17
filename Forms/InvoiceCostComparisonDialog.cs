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
            string branchTag = string.IsNullOrWhiteSpace(_branchName) ? "" : $" ({_branchName})";
            this.Text = $"LDTRAS - Facturas Asociadas a Entrada de Mercadería Local{branchTag}";
            this.ClientSize = new Size(1040, 400);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = SystemColors.Control;
            this.Font = new Font("Segoe UI", 9f);

            // Panel derecho con botones ✔ y ✕ estilo clásico
            var pnlRight = new Panel
            {
                Dock = DockStyle.Right,
                Width = 64,
                BackColor = SystemColors.Control
            };

            btnConfirm = new Button
            {
                Text = "✔",
                Location = new Point(10, 12),
                Size = new Size(42, 38),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnConfirm.FlatAppearance.BorderSize = 0;
            btnConfirm.Click += (s, e) => ConfirmValues();

            btnCancel = new Button
            {
                Text = "✕",
                Location = new Point(10, 56),
                Size = new Size(42, 38),
                BackColor = Color.FromArgb(30, 64, 175),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderSize = 0;
            btnCancel.Click += (s, e) => { this.DialogResult = DialogResult.Cancel; this.Close(); };

            var tip = new ToolTip();
            tip.SetToolTip(btnConfirm, "Aceptar y confirmar montos");
            tip.SetToolTip(btnCancel, "Salir sin guardar");

            pnlRight.Controls.AddRange(new Control[] { btnConfirm, btnCancel });

            // Barra inferior: Factura | Factura Física | Nota | Nota Bono + estado de discrepancia
            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 68,
                BackColor = SystemColors.Control,
                Padding = new Padding(10, 4, 10, 6)
            };

            var flpTabs = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 32,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            Button MakeTabBtn(string text, bool active, Action onClick)
            {
                var b = new Button
                {
                    Text = text,
                    Size = new Size(108, 26),
                    BackColor = active ? Color.FromArgb(59, 130, 246) : SystemColors.ControlLight,
                    ForeColor = active ? Color.White : Color.Black,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 8.5f, active ? FontStyle.Bold : FontStyle.Regular),
                    Margin = new Padding(0, 2, 6, 0),
                    Cursor = Cursors.Hand
                };
                b.FlatAppearance.BorderColor = Color.FromArgb(148, 163, 184);
                b.Click += (s, e) => onClick();
                return b;
            }

            flpTabs.Controls.Add(MakeTabBtn("Factura", true, () => FocusInvoiceRow(0)));
            flpTabs.Controls.Add(MakeTabBtn("Factura Física", false, () => FocusInvoiceRow(1)));
            flpTabs.Controls.Add(MakeTabBtn("Nota", false, () => FocusInvoiceRow(2)));
            flpTabs.Controls.Add(MakeTabBtn("Nota Bono", false, () => FocusInvoiceRow(3)));

            lblDiscrepancyStatus = new Label
            {
                Text = "Evaluando discrepancias...",
                Dock = DockStyle.Bottom,
                Height = 24,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(16, 185, 129),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 6, 0)
            };

            pnlBottom.Controls.Add(lblDiscrepancyStatus);
            pnlBottom.Controls.Add(flpTabs);

            // Grilla central con las 10 columnas exactas de la captura
            var pnlCenter = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(10, 10, 4, 4)
            };

            dgvInvoices = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = SystemColors.Window,
                BorderStyle = BorderStyle.Fixed3D,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                SelectionMode = DataGridViewSelectionMode.CellSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 28,
                RowTemplate = { Height = 24 },
                Font = new Font("Segoe UI", 8.8f)
            };
            dgvInvoices.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.2f, FontStyle.Bold);
            dgvInvoices.ColumnHeadersDefaultCellStyle.BackColor = SystemColors.Control;
            dgvInvoices.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            dgvInvoices.EnableHeadersVisualStyles = false;

            dgvInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Línea", Name = "colLine", FillWeight = 6, ReadOnly = true });
            dgvInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Factura", Name = "colFact", FillWeight = 13 });
            dgvInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha", Name = "colDate", FillWeight = 10, ReadOnly = true });
            dgvInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Subtotal Grv.", Name = "colSubGrv", FillWeight = 12, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Subtotal Ex.", Name = "colSubEx", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Desc. Grv.", Name = "colDesc", FillWeight = 10, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Desc. Ex.", Name = "colDescEx", FillWeight = 9, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Impuesto", Name = "colTax", FillWeight = 10, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Total", Name = "colTotal", FillWeight = 11, ReadOnly = true, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvInvoices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Total Fact.", Name = "colTotalFact", FillWeight = 12, ReadOnly = true, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });

            dgvInvoices.CellEndEdit += DgvInvoices_CellEndEdit;
            pnlCenter.Controls.Add(dgvInvoices);

            this.Controls.Add(pnlCenter);
            this.Controls.Add(pnlRight);
            this.Controls.Add(pnlBottom);
            this.AcceptButton = btnConfirm;
            this.CancelButton = btnCancel;
        }

        private void FocusInvoiceRow(int rowIdx)
        {
            if (rowIdx < 0 || rowIdx >= dgvInvoices.Rows.Count) return;
            dgvInvoices.CurrentCell = dgvInvoices.Rows[rowIdx].Cells["colSubGrv"];
            if (rowIdx == 1) dgvInvoices.BeginEdit(true);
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
                int r1 = dgvInvoices.Rows.Add(
                    "1", factStr, dateStr,
                    _systemSubtotal.ToString("N4"), "0.0000", _systemDiscount.ToString("N4"), "0.0000",
                    _systemTax.ToString("N4"), _systemTotal.ToString("N4"), _systemTotal.ToString("N4"));
                dgvInvoices.Rows[r1].ReadOnly = true;
                dgvInvoices.Rows[r1].DefaultCellStyle.BackColor = Color.FromArgb(0, 102, 204);
                dgvInvoices.Rows[r1].DefaultCellStyle.ForeColor = Color.White;

                // Línea 2: Factura Física (editable)
                int r2 = dgvInvoices.Rows.Add(
                    "2", InvoiceNumber, dateStr,
                    InvoiceSubtotal.ToString("0.0000", CultureInfo.InvariantCulture), "0.0000", "0.0000", "0.0000",
                    InvoiceTax.ToString("0.0000", CultureInfo.InvariantCulture), InvoiceTotal.ToString("N4"), InvoiceTotal.ToString("N4"));
                dgvInvoices.Rows[r2].DefaultCellStyle.BackColor = Color.FromArgb(207, 232, 243);

                // Líneas 3 y 4: Nota / Nota Bono (referencia visual)
                int r3 = dgvInvoices.Rows.Add("3", factStr, dateStr, "0.0000", "0.0000", "0.0000", "0.0000", "0.0000", "0.0000", "0.0000");
                dgvInvoices.Rows[r3].ReadOnly = true;
                dgvInvoices.Rows[r3].DefaultCellStyle.BackColor = Color.FromArgb(224, 242, 249);

                int r4 = dgvInvoices.Rows.Add("4", factStr, dateStr, "0.0000", "0.0000", "0.0000", "0.0000", "0.0000", "0.0000", "0.0000");
                dgvInvoices.Rows[r4].ReadOnly = true;
                dgvInvoices.Rows[r4].DefaultCellStyle.BackColor = Color.FromArgb(207, 232, 243);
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
                decimal descEx = ParseCellDecimal(row.Cells["colDescEx"].Value);
                decimal netGrv = Math.Max(0m, subGrv - descGrv);
                decimal netEx = Math.Max(0m, subEx - descEx);

                if (e.ColumnIndex == dgvInvoices.Columns["colSubGrv"]!.Index ||
                    e.ColumnIndex == dgvInvoices.Columns["colDesc"]!.Index)
                {
                    InvoiceTax = Math.Round(netGrv * 0.15m, 2);
                    row.Cells["colTax"].Value = InvoiceTax.ToString("0.0000", CultureInfo.InvariantCulture);
                }
                else
                {
                    InvoiceTax = Math.Max(0m, ParseCellDecimal(row.Cells["colTax"].Value));
                }

                InvoiceSubtotal = Math.Round(netGrv + netEx, 2);
                row.Cells["colTotal"].Value = InvoiceTotal.ToString("N4");
                row.Cells["colTotalFact"].Value = InvoiceTotal.ToString("N4");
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
