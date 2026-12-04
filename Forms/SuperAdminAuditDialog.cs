using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Forms
{
    public class SuperAdminAuditDialog : Form
    {
        private readonly AuditService _auditService = new();
        private readonly string _currentBranch;

        private DataGridView dgvSessions = null!;
        private CheckBox chkOnlyActive = null!;
        private Button btnForceClose = null!;
        private List<ActiveSessionDto> _sessions = new();

        private DateTimePicker dtpFrom = null!;
        private DateTimePicker dtpTo = null!;
        private DataGridView dgvPrices = null!;

        public SuperAdminAuditDialog(string currentBranch)
        {
            _currentBranch = currentBranch;
            InitializeComponent();
            LoadSessions();
            LoadPriceLogs();
        }

        private void InitializeComponent()
        {
            this.Text = "Auditoría de Superadmin — Sesiones y Bitácora de Precios";
            this.Size = new Size(960, 560);
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f);

            var tabs = new TabControl { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
            var tabSess = new TabPage("🖥 Sesiones de Usuario") { BackColor = Color.FromArgb(245, 247, 250), Padding = new Padding(8) };
            var tabPrices = new TabPage("💲 Bitácora de Cambios de Precios") { BackColor = Color.FromArgb(245, 247, 250), Padding = new Padding(8) };

            // --- Tab 1: Sesiones ---
            var pnlSessTop = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, BackColor = Color.White, Padding = new Padding(8, 7, 8, 6), FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            chkOnlyActive = new CheckBox { Text = "Mostrar solo sesiones activas", Checked = true, AutoSize = true, Margin = new Padding(4, 6, 16, 0) };
            chkOnlyActive.CheckedChanged += (s, e) => LoadSessions();
            pnlSessTop.Controls.Add(chkOnlyActive);

            var btnRefSess = CreateBtn("🔄 Actualizar", Color.FromArgb(37, 99, 235), 115);
            btnRefSess.Click += (s, e) => LoadSessions();
            pnlSessTop.Controls.Add(btnRefSess);

            btnForceClose = CreateBtn("⛔ Cerrar Sesión Remota", Color.FromArgb(220, 38, 38), 185);
            btnForceClose.Enabled = false;
            btnForceClose.Click += ForceCloseSelectedSession;
            pnlSessTop.Controls.Add(btnForceClose);

            dgvSessions = CreateGrid();
            dgvSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Usuario", FillWeight = 13 });
            dgvSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nombre", FillWeight = 20 });
            dgvSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Rol", FillWeight = 11 });
            dgvSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Equipo", FillWeight = 16 });
            dgvSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "PID", FillWeight = 8 });
            dgvSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Estado", Name = "colSessState", FillWeight = 11 });
            dgvSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Inicio", FillWeight = 14 });
            dgvSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cierre", FillWeight = 14 });

            dgvSessions.SelectionChanged += (s, e) =>
            {
                if (dgvSessions.SelectedRows.Count == 0) { btnForceClose.Enabled = false; return; }
                int idx = dgvSessions.SelectedRows[0].Index;
                btnForceClose.Enabled = idx >= 0 && idx < _sessions.Count && _sessions[idx].IsActive;
            };

            tabSess.Controls.Add(dgvSessions);
            tabSess.Controls.Add(pnlSessTop);

            // --- Tab 2: Bitácora de Precios ---
            var pnlPrTop = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, BackColor = Color.White, Padding = new Padding(8, 7, 8, 6), FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            pnlPrTop.Controls.Add(new Label { Text = "Desde:", AutoSize = true, Margin = new Padding(4, 6, 4, 0) });
            dtpFrom = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110, Value = DateTime.Today.AddDays(-7), Margin = new Padding(0, 2, 10, 0) };
            pnlPrTop.Controls.Add(dtpFrom);

            pnlPrTop.Controls.Add(new Label { Text = "Hasta:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
            dtpTo = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110, Value = DateTime.Today, Margin = new Padding(0, 2, 10, 0) };
            dtpTo.ValueChanged += (s, e) =>
            {
                if (dtpTo.Value.Date < dtpFrom.Value.Date)
                    MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };
            pnlPrTop.Controls.Add(dtpTo);

            var btnRefPr = CreateBtn("🔍 Consultar", Color.FromArgb(37, 99, 235), 110);
            btnRefPr.Click += (s, e) => LoadPriceLogs();
            pnlPrTop.Controls.Add(btnRefPr);

            var btnExpPr = CreateBtn("📊 Excel (CSV)", Color.FromArgb(16, 185, 129), 120);
            btnExpPr.Click += (s, e) => CsvExporter.ExportDataGridView(dgvPrices, $"Bitacora_Precios_{_currentBranch}");
            pnlPrTop.Controls.Add(btnExpPr);

            dgvPrices = CreateGrid();
            dgvPrices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha", FillWeight = 14 });
            dgvPrices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sucursal", FillWeight = 13 });
            dgvPrices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 23 });
            dgvPrices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Ant.", FillWeight = 10 });
            dgvPrices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Nuevo", FillWeight = 10 });
            dgvPrices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Precio Ant.", FillWeight = 10 });
            dgvPrices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Precio Nuevo", FillWeight = 10 });
            dgvPrices.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Autorizado Por", FillWeight = 14 });

            tabPrices.Controls.Add(dgvPrices);
            tabPrices.Controls.Add(pnlPrTop);

            tabs.TabPages.AddRange(new[] { tabSess, tabPrices });
            this.Controls.Add(tabs);
        }

        private static DataGridView CreateGrid()
        {
            var g = new DataGridView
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
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            g.ColumnHeadersHeight = 30;
            g.EnableHeadersVisualStyles = false;
            return g;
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
                Margin = new Padding(4, 0, 6, 0)
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        private void LoadSessions()
        {
            try
            {
                _sessions = _auditService.GetSessions(chkOnlyActive.Checked);
                dgvSessions.Rows.Clear();
                foreach (var s in _sessions)
                {
                    int idx = dgvSessions.Rows.Add(
                        s.Username,
                        s.DisplayName,
                        s.Role.ToUpper(),
                        s.MachineName,
                        s.ProcessId,
                        s.IsActive ? "ACTIVA" : "CERRADA",
                        s.LoggedInAt.ToString("dd/MM/yyyy HH:mm"),
                        s.LoggedOutAt.HasValue ? s.LoggedOutAt.Value.ToString("dd/MM/yyyy HH:mm") : "—"
                    );
                    var cell = dgvSessions.Rows[idx].Cells["colSessState"];
                    cell.Style.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
                    cell.Style.ForeColor = s.IsActive ? Color.FromArgb(5, 150, 105) : Color.Gray;
                }
                btnForceClose.Enabled = false;
            }
            catch (Exception ex)
            {
                MessageBox.Show(DbConfig.FormatError(ex, "Error al cargar sesiones"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ForceCloseSelectedSession(object? sender, EventArgs e)
        {
            if (dgvSessions.SelectedRows.Count == 0) return;
            int idx = dgvSessions.SelectedRows[0].Index;
            if (idx < 0 || idx >= _sessions.Count) return;

            var sel = _sessions[idx];
            if (!sel.IsActive) return;

            if (MessageBox.Show(
                $"¿Desea cerrar remotamente la sesión de '{sel.Username}' en el equipo '{sel.MachineName}'?",
                "Cerrar Sesión Remota", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            var res = _auditService.ForceCloseSession(sel.Id);
            MessageBox.Show(res.message, res.success ? "Sesión Cerrada" : "Aviso", MessageBoxButtons.OK, res.success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            if (res.success) LoadSessions();
        }

        private void LoadPriceLogs()
        {
            if (dtpTo.Value.Date < dtpFrom.Value.Date)
            {
                MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                var logs = _auditService.GetPriceChangeLogs("", dtpFrom.Value, dtpTo.Value);
                dgvPrices.Rows.Clear();
                string cur = DbConfig.CurrencySymbol;
                foreach (var l in logs)
                {
                    dgvPrices.Rows.Add(
                        l.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                        l.Branch,
                        l.ProductName,
                        $"{cur} {l.OldCost:N2}",
                        $"{cur} {l.NewCost:N2}",
                        $"{cur} {l.OldPrice:N2}",
                        $"{cur} {l.NewPrice:N2}",
                        l.ChangedByName
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(DbConfig.FormatError(ex, "Error al cargar bitácora de precios"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
