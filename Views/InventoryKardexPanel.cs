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
    public class InventoryKardexPanel : UserControl
    {
        private readonly AuditService _auditService = new();
        private TextBox txtSearch = null!;
        private DateTimePicker dtpFrom = null!;
        private DateTimePicker dtpTo = null!;
        private DataGridView dgv = null!;
        private Label lblSummary = null!;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

        public InventoryKardexPanel()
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

            txtSearch = new TextBox { Width = 230, PlaceholderText = "Producto, código o descripción...", Margin = new Padding(0, 3, 10, 0) };
            txtSearch.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; LoadKardex(); } };
            pnlTop.Controls.Add(txtSearch);

            pnlTop.Controls.Add(new Label { Text = "Desde:", AutoSize = true, Margin = new Padding(0, 7, 4, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            dtpFrom = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110, Value = DateTime.Today.AddDays(-7), Margin = new Padding(0, 3, 8, 0) };
            pnlTop.Controls.Add(dtpFrom);

            pnlTop.Controls.Add(new Label { Text = "Hasta:", AutoSize = true, Margin = new Padding(0, 7, 4, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
            dtpTo = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110, Value = DateTime.Today, Margin = new Padding(0, 3, 10, 0) };
            dtpTo.ValueChanged += (s, e) =>
            {
                if (dtpTo.Value.Date < dtpFrom.Value.Date)
                    MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };
            pnlTop.Controls.Add(dtpTo);

            var btnSearch = CreateBtn("🔍 Consultar", Color.FromArgb(37, 99, 235), 110);
            btnSearch.Click += (s, e) => LoadKardex();
            pnlTop.Controls.Add(btnSearch);

            var btnExport = CreateBtn("📊 Excel (CSV)", Color.FromArgb(16, 185, 129), 120);
            btnExport.Click += (s, e) => CsvExporter.ExportDataGridView(dgv, $"Kardex_{CurrentBranch}");
            pnlTop.Controls.Add(btnExport);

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

            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha", FillWeight = 13 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 11 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 22 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tipo Movimiento", FillWeight = 13 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Anterior", FillWeight = 7 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dif.", Name = "colDiff", FillWeight = 7 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nuevo", FillWeight = 7 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Usuario", FillWeight = 10 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Descripción", FillWeight = 20 });

            var pnlFooter = new Panel { Dock = DockStyle.Bottom, Height = 34, BackColor = Color.White, Padding = new Padding(12, 7, 12, 6) };
            lblSummary = new Label { Text = "Movimientos: 0", AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = Color.FromArgb(51, 65, 85) };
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

        public void LoadKardex()
        {
            if (dtpTo.Value.Date < dtpFrom.Value.Date)
            {
                MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                dtpTo.Focus();
                return;
            }

            try
            {
                List<InventoryLogDto> logs = _auditService.GetKardex(CurrentBranch, txtSearch.Text, dtpFrom.Value, dtpTo.Value);
                dgv.Rows.Clear();

                foreach (var l in logs)
                {
                    string diffStr = l.Difference > 0 ? $"+{l.Difference}" : l.Difference.ToString();
                    int idx = dgv.Rows.Add(
                        l.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                        l.Barcode,
                        l.ProductName,
                        l.ChangeType.ToUpper(),
                        l.PreviousStock,
                        diffStr,
                        l.NewStock,
                        l.AdminName,
                        l.Description
                    );

                    var cell = dgv.Rows[idx].Cells["colDiff"];
                    cell.Style.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                    cell.Style.ForeColor = l.Difference >= 0 ? Color.FromArgb(5, 150, 105) : Color.FromArgb(220, 38, 38);
                }

                lblSummary.Text = $"Movimientos encontrados: {logs.Count} ({dtpFrom.Value:dd/MM/yyyy} - {dtpTo.Value:dd/MM/yyyy})";
            }
            catch (Exception ex)
            {
                MessageBox.Show(DbConfig.FormatError(ex, "Error al cargar Kardex"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
