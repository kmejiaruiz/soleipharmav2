using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Views
{
    public class InventoryBatchesPanel : UserControl
    {
        private readonly ProductBatchService _batchService = new();
        private ComboBox cboFilter = null!;
        private TextBox txtSearch = null!;
        private DataGridView dgv = null!;
        private Label lblSummary = null!;
        private List<ProductBatchDto> _batches = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

        public event Action<ProductBatchDto>? SendToReturnRequested;

        public InventoryBatchesPanel()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 48,
                BackColor = Color.White,
                Padding = new Padding(10, 8, 10, 6),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };

            pnlTop.Controls.Add(new Label { Text = "Estado:", AutoSize = true, Margin = new Padding(0, 7, 4, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            cboFilter = new ComboBox { Width = 210, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 3, 10, 0) };
            cboFilter.Items.AddRange(new object[] { "Todos los lotes", "Próximos a vencer (<= 90 días)", "Vencidos" });
            cboFilter.SelectedIndex = 0;
            cboFilter.SelectedIndexChanged += (s, e) => LoadBatches();
            pnlTop.Controls.Add(cboFilter);

            txtSearch = new TextBox { Width = 220, PlaceholderText = "Buscar producto, código o lote...", Margin = new Padding(0, 3, 8, 0) };
            txtSearch.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; LoadBatches(); } };
            pnlTop.Controls.Add(txtSearch);

            var btnSearch = CreateBtn("🔍 Consultar", Color.FromArgb(37, 99, 235), 110);
            btnSearch.Click += (s, e) => LoadBatches();
            pnlTop.Controls.Add(btnSearch);

            var btnSendReturn = CreateBtn("↩ Enviar a Devolución", Color.FromArgb(234, 88, 12), 165);
            btnSendReturn.Click += (s, e) =>
            {
                if (dgv.SelectedRows.Count == 0) return;
                int idx = dgv.SelectedRows[0].Index;
                if (idx >= 0 && idx < _batches.Count)
                    SendToReturnRequested?.Invoke(_batches[idx]);
            };
            pnlTop.Controls.Add(btnSendReturn);

            var btnExport = CreateBtn("📊 Excel (CSV)", Color.FromArgb(16, 185, 129), 120);
            btnExport.Click += (s, e) => CsvExporter.ExportDataGridView(dgv, $"Lotes_{CurrentBranch}");
            pnlTop.Controls.Add(btnExport);

            var btnAudit = CreateBtn("📜 Auditoría FEFO", Color.FromArgb(15, 23, 42), 140);
            btnAudit.Click += (s, e) => OpenBatchAuditDialog();
            pnlTop.Controls.Add(btnAudit);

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
                RowTemplate = { Height = 28 },
                Font = new Font("Segoe UI", 9f)
            };
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgv.ColumnHeadersHeight = 30;
            dgv.EnableHeadersVisualStyles = false;

            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 13 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 28 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Lote", FillWeight = 13 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Vencimiento", FillWeight = 12 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Días Rest.", FillWeight = 10 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cantidad", FillWeight = 9 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Proveedor", FillWeight = 15 });

            var pnlFooter = new Panel { Dock = DockStyle.Bottom, Height = 36, BackColor = Color.White, Padding = new Padding(12, 8, 12, 6) };
            lblSummary = new Label { Text = "Lotes: 0", AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = Color.FromArgb(51, 65, 85) };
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
                Size = new Size(w, 30),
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

        public void LoadBatches()
        {
            try
            {
                _batchService.ReconcileSalesFefo(CurrentBranch, AuthService.CurrentUser?.DisplayName ?? "Sistema FEFO");

                string mode = cboFilter.SelectedIndex switch
                {
                    1 => "expiring",
                    2 => "expired",
                    _ => "all"
                };

                _batches = _batchService.GetBatches(CurrentBranch, mode, 90, txtSearch.Text);
                dgv.Rows.Clear();

                int expiredCount = 0;
                int soonCount = 0;

                foreach (var b in _batches)
                {
                    int days = b.DaysToExpire;
                    string daysText = days < 0 ? $"VENCIDO ({Math.Abs(days)}d)" : $"{days} días";

                    int idx = dgv.Rows.Add(
                        b.Barcode,
                        b.ProductName,
                        b.BatchNumber,
                        b.ExpirationDate.ToString("dd/MM/yyyy"),
                        daysText,
                        b.Quantity,
                        b.SupplierName
                    );

                    var row = dgv.Rows[idx];
                    if (days < 0)
                    {
                        expiredCount++;
                        row.DefaultCellStyle.BackColor = Color.FromArgb(254, 226, 226);
                        row.DefaultCellStyle.ForeColor = Color.FromArgb(185, 28, 28);
                    }
                    else if (days <= 90)
                    {
                        soonCount++;
                        row.DefaultCellStyle.BackColor = Color.FromArgb(254, 249, 195);
                        row.DefaultCellStyle.ForeColor = Color.FromArgb(146, 64, 14);
                    }
                }

                lblSummary.Text = $"Total lotes activos: {_batches.Count}   |   Vencidos: {expiredCount}   |   Por vencer (<=90d): {soonCount}";
            }
            catch (Exception ex)
            {
                MessageBox.Show(DbConfig.FormatError(ex, "Error al cargar lotes"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenBatchAuditDialog()
        {
            using var dlg = new Form
            {
                Text = $"Auditoría de Movimientos FEFO por Lote — {CurrentBranch}",
                Size = new Size(1020, 560),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(245, 247, 250),
                Font = new Font("Segoe UI", 9.5f)
            };

            var pnlTop = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 48,
                BackColor = Color.White,
                Padding = new Padding(10, 8, 10, 6),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };

            var txtQ = new TextBox { Width = 220, PlaceholderText = "Producto, código o lote...", Margin = new Padding(0, 3, 10, 0) };
            pnlTop.Controls.Add(txtQ);

            pnlTop.Controls.Add(new Label { Text = "Desde:", AutoSize = true, Margin = new Padding(0, 7, 4, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            var dtpF = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110, Value = DateTime.Today.AddDays(-7), Margin = new Padding(0, 3, 8, 0) };
            pnlTop.Controls.Add(dtpF);

            pnlTop.Controls.Add(new Label { Text = "Hasta:", AutoSize = true, Margin = new Padding(0, 7, 4, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            var dtpT = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110, Value = DateTime.Today, Margin = new Padding(0, 3, 10, 0) };
            dtpT.ValueChanged += (s, e) =>
            {
                if (dtpT.Value.Date < dtpF.Value.Date)
                    MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };
            pnlTop.Controls.Add(dtpT);

            var btnSearch = CreateBtn("🔍 Consultar", Color.FromArgb(37, 99, 235), 110);
            var btnExp = CreateBtn("📊 Excel (CSV)", Color.FromArgb(16, 185, 129), 120);
            pnlTop.Controls.AddRange(new Control[] { btnSearch, btnExp });

            var dgvAud = new DataGridView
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
            dgvAud.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvAud.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvAud.ColumnHeadersHeight = 30;
            dgvAud.EnableHeadersVisualStyles = false;

            dgvAud.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha", FillWeight = 13 });
            dgvAud.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 20 });
            dgvAud.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Lote", FillWeight = 11 });
            dgvAud.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Movimiento", FillWeight = 14 });
            dgvAud.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Ant.", FillWeight = 6 });
            dgvAud.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cambio", Name = "colChg", FillWeight = 7 });
            dgvAud.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nuevo", FillWeight = 6 });
            dgvAud.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Responsable", FillWeight = 11 });
            dgvAud.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Detalle / Auditoría", FillWeight = 22 });

            void LoadAudit()
            {
                if (dtpT.Value.Date < dtpF.Value.Date)
                {
                    MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                try
                {
                    var logs = _batchService.GetBatchAuditLogs(CurrentBranch, dtpF.Value, dtpT.Value, txtQ.Text);
                    dgvAud.Rows.Clear();
                    foreach (var l in logs)
                    {
                        string chg = l.QuantityChange > 0 ? $"+{l.QuantityChange}" : l.QuantityChange.ToString();
                        int idx = dgvAud.Rows.Add(
                            l.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                            l.ProductName,
                            l.BatchNumber,
                            l.MovementType,
                            l.PreviousQty,
                            chg,
                            l.NewQty,
                            l.PerformedBy,
                            l.Notes
                        );
                        var cell = dgvAud.Rows[idx].Cells["colChg"];
                        cell.Style.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                        cell.Style.ForeColor = l.QuantityChange >= 0 ? Color.FromArgb(5, 150, 105) : Color.FromArgb(220, 38, 38);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(DbConfig.FormatError(ex, "Error al cargar auditoría de lotes"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }

            btnSearch.Click += (s, e) => LoadAudit();
            txtQ.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; LoadAudit(); } };
            btnExp.Click += (s, e) => CsvExporter.ExportDataGridView(dgvAud, $"Auditoria_Lotes_FEFO_{CurrentBranch}");

            dlg.Controls.Add(dgvAud);
            dlg.Controls.Add(pnlTop);
            LoadAudit();
            dlg.ShowDialog();
        }
    }
}
