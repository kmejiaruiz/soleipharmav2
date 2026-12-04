using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Database;
using SoleipharmaWin.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Views
{
    public class GoodsEntryKardexControl : UserControl
    {
        private readonly AuditService _auditService = new();
        private readonly GoodsEntryService _entryService = new();

        private TextBox txtSearch = null!;
        private DateTimePicker dtpFrom = null!;
        private DateTimePicker dtpTo = null!;
        private DataGridView dgv = null!;
        private Label lblSummary = null!;
        private Button btnPrintTotal = null!;
        private List<GoodsEntrySummaryDto> _entries = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

        public GoodsEntryKardexControl()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                BackColor = Color.White,
                Padding = new Padding(12, 10, 12, 8)
            };

            var lblTitle = new Label
            {
                Text = "Control de Entradas de Mercadería",
                Location = new Point(12, 16),
                AutoSize = true,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42)
            };
            pnlTop.Controls.Add(lblTitle);

            var flp = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            txtSearch = new TextBox { Width = 200, PlaceholderText = "Proveedor, factura o boleta...", Margin = new Padding(0, 3, 10, 0) };
            txtSearch.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; LoadEntries(); } };
            flp.Controls.Add(txtSearch);

            flp.Controls.Add(new Label { Text = "Desde:", AutoSize = true, Margin = new Padding(0, 7, 4, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            dtpFrom = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110, Value = DateTime.Today.AddDays(-7), Margin = new Padding(0, 3, 8, 0) };
            flp.Controls.Add(dtpFrom);

            flp.Controls.Add(new Label { Text = "Hasta:", AutoSize = true, Margin = new Padding(0, 7, 4, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            dtpTo = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110, Value = DateTime.Today, Margin = new Padding(0, 3, 10, 0) };
            dtpTo.ValueChanged += (s, e) =>
            {
                if (dtpTo.Value.Date < dtpFrom.Value.Date)
                    MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };
            flp.Controls.Add(dtpTo);

            var btnSearch = CreateBtn("Consultar", Color.FromArgb(37, 99, 235), 95);
            btnSearch.Click += (s, e) => LoadEntries();
            flp.Controls.Add(btnSearch);

            btnPrintTotal = CreateBtn("Imprimir Totalizado", Color.FromArgb(15, 23, 42), 145);
            btnPrintTotal.Enabled = false;
            btnPrintTotal.Click += (s, e) =>
            {
                if (_entries.Count == 0) return;
                ReportPrinter.PreviewGoodsEntriesTotalReport(CurrentBranch, dtpFrom.Value, dtpTo.Value, _entries);
            };
            flp.Controls.Add(btnPrintTotal);

            var btnExport = CreateBtn("Excel (CSV)", Color.FromArgb(16, 185, 129), 105);
            btnExport.Click += (s, e) => CsvExporter.ExportDataGridView(dgv, $"Control_Entradas_{CurrentBranch}");
            flp.Controls.Add(btnExport);

            pnlTop.Controls.Add(flp);

            dgv = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 30 },
                Font = new Font("Segoe UI", 9f)
            };
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgv.ColumnHeadersHeight = 32;
            dgv.EnableHeadersVisualStyles = false;

            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Boleta", FillWeight = 8, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha", FillWeight = 13 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Proveedor", FillWeight = 23 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nº Factura", FillWeight = 11 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Pedido", FillWeight = 8, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Boleta (Sist.)", FillWeight = 13, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "IVA Boleta (Sist.)", FillWeight = 12, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Total Boleta (Sist.)", FillWeight = 13, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Responsable", FillWeight = 11 });

            dgv.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= _entries.Count) return;
                OpenEntryReceiptModal(_entries[e.RowIndex].EntryId);
            };

            var pnlFooter = new Panel { Dock = DockStyle.Bottom, Height = 38, BackColor = Color.White, Padding = new Padding(12, 9, 12, 6) };
            lblSummary = new Label { Text = "Boletas: 0   |   Doble clic en una fila para ver detalle de la entrada.", AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = Color.FromArgb(51, 65, 85) };
            pnlFooter.Controls.Add(lblSummary);

            this.Controls.Add(dgv);
            this.Controls.Add(pnlFooter);
            this.Controls.Add(pnlTop);
        }

        private static Button CreateBtn(string text, Color bg, int w)
        {
            var b = new Button
            {
                Text = text,
                AutoSize = true,
                MinimumSize = new Size(w, 30),
                Padding = new Padding(10, 0, 10, 0),
                BackColor = bg,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(4, 1, 4, 0)
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        public void LoadEntries()
        {
            if (dtpTo.Value.Date < dtpFrom.Value.Date)
            {
                MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                dtpTo.Focus();
                return;
            }

            try
            {
                _entries = _auditService.GetGoodsEntriesSummary(CurrentBranch, txtSearch.Text, dtpFrom.Value, dtpTo.Value);
                dgv.Rows.Clear();

                string cur = DbConfig.CurrencySymbol;
                decimal sumSub = 0m, sumTax = 0m, sumTot = 0m;

                foreach (var e in _entries)
                {
                    dgv.Rows.Add(
                        $"#{e.EntryId}",
                        e.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                        e.SupplierName,
                        e.InvoiceNumber,
                        e.OrderId > 0 ? $"#{e.OrderId}" : "—",
                        $"{cur} {e.SystemSubtotal:N2}",
                        $"{cur} {e.SystemTax:N2}",
                        $"{cur} {e.SystemTotal:N2}",
                        e.AdminName
                    );

                    sumSub += e.SystemSubtotal;
                    sumTax += e.SystemTax;
                    sumTot += e.SystemTotal;
                }

                btnPrintTotal.Enabled = _entries.Count > 0;
                lblSummary.Text = $"Boletas: {_entries.Count}   |   Costo: {cur} {sumSub:N2}   |   IVA: {cur} {sumTax:N2}   |   Total: {cur} {sumTot:N2}   (Doble clic para ver boleta)";
            }
            catch (Exception ex)
            {
                MessageBox.Show(DbConfig.FormatError(ex, "Error al cargar control de entradas"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenEntryReceiptModal(long entryId)
        {
            try
            {
                var data = _entryService.LoadEntryById(entryId);
                if (!data.found)
                {
                    MessageBox.Show("No se pudo cargar el detalle de la entrada.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                using var dlg = new GoodsEntryReceiptDialog(
                    data.entryId, data.orderId, data.invoiceNumber, data.supplierName,
                    data.branch, data.date, data.receivedBy, data.authorizedBy,
                    data.subtotal, data.tax, data.total,
                    data.debitNoteId, data.debitNoteType, data.debitNoteAmount, data.items
                );
                dlg.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show(DbConfig.FormatError(ex, "Error al abrir boleta de entrada"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
