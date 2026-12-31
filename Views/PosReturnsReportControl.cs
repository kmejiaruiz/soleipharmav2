using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Views
{
    public class PosReturnsReportControl : UserControl
    {
        private readonly CashService _cashService = new();
        private List<PosReturnReportDto> _rows = new();

        private DateTimePicker dtpFrom = null!;
        private DateTimePicker dtpTo = null!;
        private Button btnRefresh = null!;
        private Button btnPrint = null!;
        private DataGridView dgv = null!;
        private DataGridView dgvItems = null!;
        private Label lblDetailTitle = null!;
        private Label lblSummary = null!;

        public string CurrentBranch { get; set; } = "Principal";

        public PosReturnsReportControl()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            Dock = DockStyle.Fill;
            BackColor = Color.FromArgb(245, 247, 250);
            Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 60,
                BackColor = Color.White,
                Padding = new Padding(14, 10, 14, 10)
            };

            var lblTitle = new Label
            {
                Text = "Reportes > Caja > Devoluciones POS (Detallado)",
                Location = new Point(14, 17),
                AutoSize = true,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42)
            };

            var flpRight = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 4, 0, 0)
            };

            flpRight.Controls.Add(new Label { Text = "Desde:", AutoSize = true, Margin = new Padding(6, 7, 4, 0) });
            dtpFrom = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Width = 115,
                Value = DateTime.Today,
                Margin = new Padding(0, 3, 10, 0)
            };
            flpRight.Controls.Add(dtpFrom);

            flpRight.Controls.Add(new Label { Text = "Hasta:", AutoSize = true, Margin = new Padding(4, 7, 4, 0) });
            dtpTo = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Width = 115,
                Value = DateTime.Today,
                Margin = new Padding(0, 3, 10, 0)
            };
            flpRight.Controls.Add(dtpTo);

            btnRefresh = new Button
            {
                Text = "Consultar",
                Size = new Size(100, 32),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(4, 1, 8, 0)
            };
            btnRefresh.FlatAppearance.BorderSize = 0;
            btnRefresh.Click += (_, _) => LoadReport();
            flpRight.Controls.Add(btnRefresh);

            btnPrint = new Button
            {
                Text = "Imprimir Reporte",
                Size = new Size(135, 32),
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 0, 0)
            };
            btnPrint.FlatAppearance.BorderSize = 0;
            btnPrint.Click += (_, _) =>
            {
                if (_rows.Count == 0)
                {
                    MessageBox.Show("No hay devoluciones en el período seleccionado para imprimir.",
                        "Sin Datos", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                PdfReportExporter.ShowPreview(dgv, "Reporte Detallado de Devoluciones POS", CurrentBranch, lblSummary.Text);
            };
            flpRight.Controls.Add(btnPrint);

            pnlTop.Controls.Add(lblTitle);
            pnlTop.Controls.Add(flpRight);

            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 280,
                Padding = new Padding(12)
            };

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

            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "N° Dev.", FillWeight = 8 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha Dev.", FillWeight = 12 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Factura", FillWeight = 7 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha Factura", FillWeight = 12 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Estado Fact.", FillWeight = 11 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sucursal", FillWeight = 10 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Caja Ingreso", FillWeight = 9 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Caja Origen", FillWeight = 11 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cajero", FillWeight = 10 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Autorizó", FillWeight = 10 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Monto Devuelto", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = Color.FromArgb(185, 28, 28) } });

            dgv.SelectionChanged += (_, _) => LoadSelectedReturnItems();
            split.Panel1.Controls.Add(dgv);

            lblDetailTitle = new Label
            {
                Text = "Artículos devueltos en el comprobante seleccionado:",
                Dock = DockStyle.Top,
                Height = 28,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Padding = new Padding(0, 4, 0, 0)
            };

            dgvItems = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 28 },
                Font = new Font("Segoe UI", 9f)
            };
            dgvItems.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvItems.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvItems.ColumnHeadersHeight = 30;
            dgvItems.EnableHeadersVisualStyles = false;

            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 18 });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto Devuelto", FillWeight = 42 });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cant. Devuelta", FillWeight = 13, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Precio Unit.", FillWeight = 13, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Subtotal Devuelto", FillWeight = 14, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = Color.FromArgb(185, 28, 28) } });

            split.Panel2.Controls.Add(dgvItems);
            split.Panel2.Controls.Add(lblDetailTitle);

            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 44,
                BackColor = Color.White,
                Padding = new Padding(14, 10, 14, 10)
            };
            lblSummary = new Label
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Text = "Total devoluciones: 0 | Monto total devuelto: C$ 0.00"
            };
            pnlFooter.Controls.Add(lblSummary);

            Controls.Add(split);
            Controls.Add(pnlFooter);
            Controls.Add(pnlTop);
        }

        public void LoadReport()
        {
            if (dtpTo.Value.Date < dtpFrom.Value.Date)
            {
                MessageBox.Show("Hasta tiene que ser mayor o igual que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                var curUser = AuthService.CurrentUser;
                bool isSuper = curUser?.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;
                string? branchParam = (isSuper && CurrentBranch.Equals("Todas", StringComparison.OrdinalIgnoreCase)) ? null : CurrentBranch;

                _rows = _cashService.GetPosReturnsReport(branchParam, dtpFrom.Value, dtpTo.Value);
                dgv.Rows.Clear();

                decimal totalDev = 0m;
                int prevSessionCount = 0;

                foreach (var r in _rows)
                {
                    totalDev += r.TotalReturned;
                    if (r.IsFromPreviousSession) prevSessionCount++;

                    string retBox = r.ReturnSessionId.HasValue ? $"#CS-{r.ReturnSessionId.Value:D4}" : "—";
                    string origBox = r.OriginalSessionId.HasValue
                        ? (r.IsFromPreviousSession ? $"#CS-{r.OriginalSessionId.Value:D4} (Turno Ant.)" : $"#CS-{r.OriginalSessionId.Value:D4}")
                        : "—";
                    string ordDate = r.OrderCreatedAt.HasValue ? r.OrderCreatedAt.Value.ToString("dd/MM/yyyy HH:mm") : "—";
                    string ordSt = string.IsNullOrWhiteSpace(r.OrderStatus) ? "—" : r.OrderStatus.ToUpper();

                    int idx = dgv.Rows.Add(
                        $"#DEV-{r.ReturnId:D4}",
                        r.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                        $"#{r.OrderId}",
                        ordDate,
                        ordSt,
                        r.Branch,
                        retBox,
                        origBox,
                        r.CashierName,
                        r.AuthorizedByName,
                        $"C$ {r.TotalReturned:N2}"
                    );
                    if (r.IsFromPreviousSession)
                    {
                        dgv.Rows[idx].Cells[7].Style.ForeColor = Color.FromArgb(217, 119, 6);
                        dgv.Rows[idx].Cells[7].Style.Font = new Font("Segoe UI", 8.8f, FontStyle.Bold);
                    }
                }

                lblSummary.Text = $"Total devoluciones: {_rows.Count}   |   De turnos anteriores: {prevSessionCount}   |   Monto devuelto: C$ {totalDev:N2}";
                LoadSelectedReturnItems();
            }
            catch (Exception ex)
            {
                MessageBox.Show(DbConfig.FormatError(ex, "Error al cargar devoluciones POS"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadSelectedReturnItems()
        {
            dgvItems.Rows.Clear();
            if (dgv.SelectedRows.Count == 0)
            {
                lblDetailTitle.Text = "Artículos devueltos en el comprobante seleccionado:";
                return;
            }

            int idx = dgv.SelectedRows[0].Index;
            if (idx < 0 || idx >= _rows.Count) return;

            var sel = _rows[idx];
            lblDetailTitle.Text = $"Artículos devueltos en #DEV-{sel.ReturnId:D4} (Factura #{sel.OrderId} • Autorizó: {sel.AuthorizedByName}):";

            try
            {
                var items = _cashService.GetPosReturnItems(sel.ReturnId);
                foreach (var it in items)
                {
                    dgvItems.Rows.Add(
                        string.IsNullOrWhiteSpace(it.Barcode) ? "—" : it.Barcode,
                        it.ProductName,
                        it.Quantity,
                        $"C$ {it.UnitPrice:N2}",
                        $"C$ {it.LineTotal:N2}"
                    );
                }
            }
            catch { }
        }
    }
}
