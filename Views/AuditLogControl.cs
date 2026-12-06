using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using MySqlConnector;
using SoleipharmaWin.Database;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Views
{
    public class AuditLogControl : UserControl
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

        private ComboBox cboModule = null!;
        private TextBox txtSearch = null!;
        private DateTimePicker dtpFrom = null!;
        private DateTimePicker dtpTo = null!;
        private DataGridView dgv = null!;
        private Label lblCount = null!;

        private class AuditRow
        {
            public DateTime Date { get; set; }
            public string Module { get; set; } = "";
            public string User { get; set; } = "";
            public string Branch { get; set; } = "";
            public string Detail { get; set; } = "";
        }

        public AuditLogControl()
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
                Height = 54,
                BackColor = Color.White,
                Padding = new Padding(12, 10, 12, 8),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };

            var lblTitle = new Label
            {
                Text = "Bitácora Unificada (Superadmin)",
                AutoSize = true,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Margin = new Padding(0, 4, 14, 0)
            };

            cboModule = new ComboBox { Width = 145, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 2, 8, 0) };
            cboModule.Items.AddRange(new object[] { "Todos", "Precios/Costos", "Inventario", "Descartes", "Retiros Caja", "Abonos Prov." });
            cboModule.SelectedIndex = 0;

            txtSearch = new TextBox { Width = 175, PlaceholderText = "Buscar usuario o detalle...", Margin = new Padding(0, 2, 8, 0) };

            dtpFrom = new DateTimePicker { Width = 105, Format = DateTimePickerFormat.Short, Value = DateTime.Today.AddDays(-7), Margin = new Padding(0, 2, 6, 0) };
            dtpTo = new DateTimePicker { Width = 105, Format = DateTimePickerFormat.Short, Value = DateTime.Today, Margin = new Padding(0, 2, 8, 0) };

            var btnQuery = new Button
            {
                Text = "Consultar",
                Size = new Size(95, 30),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 6, 0)
            };
            btnQuery.FlatAppearance.BorderSize = 0;
            btnQuery.Click += (s, e) => LoadAudit();

            var btnExport = new Button
            {
                Text = "Excel (CSV)",
                Size = new Size(95, 30),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 6, 0)
            };
            btnExport.FlatAppearance.BorderSize = 0;
            btnExport.Click += (s, e) => CsvExporter.ExportDataGridView(dgv, $"Bitacora_{CurrentBranch}");

            var btnPdf = new Button
            {
                Text = "PDF",
                Size = new Size(70, 30),
                BackColor = Color.FromArgb(220, 38, 38),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 0, 0)
            };
            btnPdf.FlatAppearance.BorderSize = 0;
            btnPdf.Click += (s, e) => PdfReportExporter.ExportPdf(dgv, "Bitácora Unificada de Auditoría", CurrentBranch, $"Bitacora_{CurrentBranch}", lblCount.Text);

            pnlTop.Controls.AddRange(new Control[] { lblTitle, cboModule, txtSearch, dtpFrom, dtpTo, btnQuery, btnExport, btnPdf });

            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };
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
            dgv.EnableHeadersVisualStyles = false;

            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha / Hora", FillWeight = 15 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Módulo", FillWeight = 13 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Usuario / Autorizó", FillWeight = 16 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sucursal", FillWeight = 13 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Detalle de Acción", FillWeight = 43 });

            pnlCenter.Controls.Add(dgv);

            var pnlFoot = new Panel { Dock = DockStyle.Bottom, Height = 30, BackColor = Color.White, Padding = new Padding(12, 6, 12, 0) };
            lblCount = new Label { Text = "Eventos: 0", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), ForeColor = Color.FromArgb(71, 85, 105) };
            pnlFoot.Controls.Add(lblCount);

            this.Controls.Add(pnlCenter);
            this.Controls.Add(pnlFoot);
            this.Controls.Add(pnlTop);
        }

        public void LoadAudit()
        {
            var events = new List<AuditRow>();
            DateTime from = dtpFrom.Value.Date;
            DateTime to = dtpTo.Value.Date.AddDays(1).AddSeconds(-1);
            string mod = cboModule.SelectedItem?.ToString() ?? "Todos";

            try
            {
                using var conn = DbConfig.GetConnection();

                if (mod == "Todos" || mod == "Precios/Costos")
                {
                    TryQuery(conn, @"
                        SELECT pcl.created_at, COALESCE(u.name, 'Superadmin') AS uname, COALESCE(p.branch, @br) AS br,
                               CONCAT(COALESCE(p.name, CONCAT('Prod #', pcl.product_id)), ': Costo ', pcl.old_cost, ' -> ', pcl.new_cost, ', Precio ', pcl.old_price, ' -> ', pcl.new_price) AS det
                        FROM price_change_logs pcl
                        LEFT JOIN products p ON p.id = pcl.product_id
                        LEFT JOIN users u ON u.id = pcl.changed_by
                        WHERE pcl.created_at BETWEEN @f AND @t;",
                        from, to, CurrentBranch, "Precios/Costos", events);
                }

                if (mod == "Todos" || mod == "Inventario")
                {
                    TryQuery(conn, @"
                        SELECT il.created_at, COALESCE(il.admin_name, 'Sistema') AS uname, COALESCE(il.branch, @br) AS br,
                               CONCAT('[', il.change_type, '] ', COALESCE(p.name, CONCAT('Prod #', il.product_id)), ' (', il.previous_stock, ' -> ', il.new_stock, ') ', COALESCE(il.description, '')) AS det
                        FROM inventory_log il
                        LEFT JOIN products p ON p.id = il.product_id
                        WHERE il.created_at BETWEEN @f AND @t;",
                        from, to, CurrentBranch, "Inventario", events);
                }

                if (mod == "Todos" || mod == "Descartes")
                {
                    TryQuery(conn, @"
                        SELECT created_at, COALESCE(admin_name, 'Superadmin') AS uname, branch AS br,
                               CONCAT('Descarte ', discard_number, ' — Total: ', total_cost, ' (', status, ') ', COALESCE(notes, '')) AS det
                        FROM inventory_discards
                        WHERE created_at BETWEEN @f AND @t;",
                        from, to, CurrentBranch, "Descartes", events);
                }

                if (mod == "Todos" || mod == "Retiros Caja")
                {
                    TryQuery(conn, @"
                        SELECT cw.created_at, COALESCE(u.name, 'Admin') AS uname, COALESCE(cs.branch, @br) AS br,
                               CONCAT('Retiro de caja por ', cw.total_amount, ' — ', COALESCE(cw.reason, '')) AS det
                        FROM cash_withdrawals cw
                        LEFT JOIN cash_sessions cs ON cs.id = cw.session_id
                        LEFT JOIN users u ON u.id = cw.withdrawn_by
                        WHERE cw.created_at BETWEEN @f AND @t;",
                        from, to, CurrentBranch, "Retiros Caja", events);
                }

                if (mod == "Todos" || mod == "Abonos Prov.")
                {
                    TryQuery(conn, @"
                        SELECT sp.payment_date, COALESCE(sp.paid_by_name, 'Admin') AS uname, sp.branch AS br,
                               CONCAT('Abono a ', COALESCE(s.name, 'Proveedor'), ' por ', sp.amount, ' (', sp.payment_method, ') ', COALESCE(sp.reference, '')) AS det
                        FROM supplier_payments sp
                        LEFT JOIN suppliers s ON s.id = sp.supplier_id
                        WHERE sp.payment_date BETWEEN @f AND @t;",
                        from, to, CurrentBranch, "Abonos Prov.", events);
                }

                string q = txtSearch.Text.Trim().ToLowerInvariant();
                var filtered = events
                    .Where(e => string.IsNullOrEmpty(q) ||
                        e.User.ToLowerInvariant().Contains(q) ||
                        e.Detail.ToLowerInvariant().Contains(q) ||
                        e.Module.ToLowerInvariant().Contains(q) ||
                        e.Branch.ToLowerInvariant().Contains(q))
                    .OrderByDescending(e => e.Date)
                    .Take(500)
                    .ToList();

                dgv.Rows.Clear();
                foreach (var ev in filtered)
                    dgv.Rows.Add(ev.Date.ToString("dd/MM/yyyy HH:mm"), ev.Module, ev.User, ev.Branch, ev.Detail);

                lblCount.Text = $"Eventos encontrados: {filtered.Count:N0}";
            }
            catch (Exception ex)
            {
                MessageBox.Show(DbConfig.FormatError(ex, "Error al consultar bitácora"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static void TryQuery(MySqlConnection conn, string sql, DateTime from, DateTime to, string branch, string module, List<AuditRow> list)
        {
            try
            {
                using var cmd = new MySqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@f", from);
                cmd.Parameters.AddWithValue("@t", to);
                cmd.Parameters.AddWithValue("@br", branch);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    list.Add(new AuditRow
                    {
                        Date = r.GetDateTime(0),
                        User = r.IsDBNull(1) ? "—" : r.GetString(1),
                        Branch = r.IsDBNull(2) ? branch : r.GetString(2),
                        Detail = r.IsDBNull(3) ? "" : r.GetString(3),
                        Module = module
                    });
                }
            }
            catch
            {
                // Ignorar si una tabla opcional aún no existe en la BD
            }
        }
    }
}
