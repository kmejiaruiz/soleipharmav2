using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using SoleipharmaWin.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Views
{
    public class SubdepositsControl : UserControl
    {
        private readonly CashService _cashService = new();

        private DateTimePicker dtpFrom = null!;
        private DateTimePicker dtpTo = null!;
        private ComboBox cboStatus = null!;
        private CheckBox chkAllBranches = null!;
        private Button btnSearch = null!;
        private Button btnExpandAll = null!;
        private Button btnCollapseAll = null!;
        private DataGridView dgvItems = null!;

        private Label lblSelectedSum = null!;
        private Label lblAppliedSum = null!;
        private Button btnSelectAllPending = null!;
        private Button btnManualAdjustment = null!;
        private Button btnApplySelected = null!;

        private List<SubdepositItemDto> _items = new();
        private readonly List<DayGroupNode> _dayGroups = new();
        private bool _isUpdatingChecks = false;

        private sealed class DayGroupNode
        {
            public DateTime Date { get; set; }
            public bool IsExpanded { get; set; }
            public DataGridViewRow HeaderRow { get; set; } = null!;
            public List<DataGridViewRow> ChildRows { get; } = new();
            public List<SubdepositItemDto> Items { get; } = new();
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

        public SubdepositsControl()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f);

            // 1. Barra superior
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 96,
                BackColor = Color.White,
                Padding = new Padding(14, 8, 14, 8)
            };

            var pnlRow1 = new Panel { Dock = DockStyle.Top, Height = 38 };
            var lblTitle = new Label
            {
                Text = "Archivo > Solicitud Subdepósitos  •  Retiros de Caja y Cierres",
                Location = new Point(0, 6),
                AutoSize = true,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42)
            };

            chkAllBranches = new CheckBox
            {
                Text = "Mostrar todas las sucursales",
                Dock = DockStyle.Right,
                AutoSize = true,
                Padding = new Padding(0, 6, 0, 0),
                Font = new Font("Segoe UI", 9f)
            };
            chkAllBranches.CheckedChanged += (s, e) => LoadData();

            pnlRow1.Controls.Add(lblTitle);
            pnlRow1.Controls.Add(chkAllBranches);

            var pnlRow2 = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 40,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 4, 0, 0)
            };

            pnlRow2.Controls.Add(new Label { Text = "Desde:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
            dtpFrom = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Width = 115,
                Value = DateTime.Today.AddDays(-7),
                Margin = new Padding(0, 2, 12, 0)
            };
            pnlRow2.Controls.Add(dtpFrom);

            pnlRow2.Controls.Add(new Label { Text = "Hasta:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
            dtpTo = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Width = 115,
                Value = DateTime.Today,
                Margin = new Padding(0, 2, 12, 0)
            };
            dtpTo.ValueChanged += (s, e) =>
            {
                if (dtpTo.Value.Date < dtpFrom.Value.Date)
                    MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };
            pnlRow2.Controls.Add(dtpTo);

            pnlRow2.Controls.Add(new Label { Text = "Estado:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
            cboStatus = new ComboBox
            {
                Width = 135,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 2, 12, 0)
            };
            cboStatus.Items.AddRange(new object[] { "Todos", "Pendientes", "Aplicados" });
            cboStatus.SelectedIndex = 1; // Pendientes por defecto para que al aplicar se quiten de la lista
            cboStatus.SelectedIndexChanged += (s, e) => LoadData();
            pnlRow2.Controls.Add(cboStatus);

            btnSearch = new Button
            {
                Text = "Consultar",
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(96, 30),
                Padding = new Padding(10, 0, 10, 0),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 8, 0)
            };
            btnSearch.FlatAppearance.BorderSize = 0;
            btnSearch.Click += (s, e) => LoadData();
            pnlRow2.Controls.Add(btnSearch);

            btnExpandAll = new Button
            {
                Text = "▾ Expandir Todo",
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(110, 30),
                Padding = new Padding(8, 0, 8, 0),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 6, 0)
            };
            btnExpandAll.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnExpandAll.Click += (s, e) => SetAllDaysExpanded(true);
            pnlRow2.Controls.Add(btnExpandAll);

            btnCollapseAll = new Button
            {
                Text = "▸ Contraer Todo",
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(110, 30),
                Padding = new Padding(8, 0, 8, 0),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnCollapseAll.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnCollapseAll.Click += (s, e) => SetAllDaysExpanded(false);
            pnlRow2.Controls.Add(btnCollapseAll);

            pnlTop.Controls.Add(pnlRow2);
            pnlTop.Controls.Add(pnlRow1);

            // 2. Grilla central con columna Check
            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };

            dgvItems = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 30 },
                Font = new Font("Segoe UI", 9f)
            };
            dgvItems.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvItems.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvItems.ColumnHeadersHeight = 32;
            dgvItems.EnableHeadersVisualStyles = false;

            var colCheck = new DataGridViewCheckBoxColumn
            {
                Name = "colCheck",
                HeaderText = "Sel.",
                FillWeight = 5,
                ReadOnly = false
            };
            dgvItems.Columns.Add(colCheck);
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "colDate", HeaderText = "Fecha", FillWeight = 13, ReadOnly = true });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Hora", FillWeight = 9, ReadOnly = true });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sesión", FillWeight = 9, ReadOnly = true });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sucursal", FillWeight = 12, ReadOnly = true });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cajero", FillWeight = 10, ReadOnly = true });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Autorizó / Cerró", FillWeight = 11, ReadOnly = true });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Documento", FillWeight = 11, ReadOnly = true });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Motivo / Justificación", FillWeight = 22, ReadOnly = true });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Monto", Name = "colAmount", FillWeight = 12, ReadOnly = true, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvItems.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Estado", Name = "colStatus", FillWeight = 10, ReadOnly = true, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });

            dgvItems.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (dgvItems.IsCurrentCellDirty && dgvItems.CurrentCell is DataGridViewCheckBoxCell)
                {
                    dgvItems.CommitEdit(DataGridViewDataErrorContexts.Commit);
                }
            };
            dgvItems.CellValueChanged += (s, e) =>
            {
                if (_isUpdatingChecks || e.RowIndex < 0 || e.ColumnIndex != 0) return;

                var row = dgvItems.Rows[e.RowIndex];
                bool isChecked = Convert.ToBoolean(row.Cells["colCheck"].Value ?? false);

                if (row.Tag is DayGroupNode group)
                {
                    _isUpdatingChecks = true;
                    try
                    {
                        for (int i = 0; i < group.ChildRows.Count; i++)
                        {
                            if (!group.Items[i].IsApplied)
                                group.ChildRows[i].Cells["colCheck"].Value = isChecked;
                        }
                    }
                    finally
                    {
                        _isUpdatingChecks = false;
                    }
                }
                else if (row.Tag is SubdepositItemDto item)
                {
                    SyncParentCheckForDate(item.EventDate.Date);
                }

                UpdateSelectionSummary();
            };
            dgvItems.CellClick += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != 1) return;
                if (dgvItems.Rows[e.RowIndex].Tag is DayGroupNode group)
                    ToggleDayGroup(group);
            };
            dgvItems.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex == 0) return;
                if (dgvItems.Rows[e.RowIndex].Tag is DayGroupNode group)
                    ToggleDayGroup(group);
            };

            pnlCenter.Controls.Add(dgvItems);

            // 3. Footer con sumatorias y botones de acción
            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 76,
                BackColor = Color.White,
                Padding = new Padding(14, 10, 14, 10)
            };

            var pnlSums = new Panel
            {
                Dock = DockStyle.Left,
                Width = 490
            };

            lblSelectedSum = new Label
            {
                Text = "Seleccionados: 0  •  C$ 0.00",
                Location = new Point(0, 4),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(37, 99, 235)
            };

            lblAppliedSum = new Label
            {
                Text = "Sumatoria Subdepósitos Aplicados: C$ 0.00",
                Location = new Point(0, 28),
                AutoSize = true,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(5, 150, 105)
            };
            pnlSums.Controls.AddRange(new Control[] { lblSelectedSum, lblAppliedSum });

            var flpBtns = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Padding = new Padding(0, 8, 0, 0)
            };

            btnApplySelected = new Button
            {
                Text = "Aplicar Subdepósitos",
                Size = new Size(185, 40),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 0, 0)
            };
            btnApplySelected.FlatAppearance.BorderSize = 0;
            btnApplySelected.Click += (s, e) => ApplySelectedSubdeposits();

            btnManualAdjustment = new Button
            {
                Text = "Ajuste Manual",
                Size = new Size(140, 40),
                BackColor = Color.FromArgb(217, 119, 6),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 0, 0)
            };
            btnManualAdjustment.FlatAppearance.BorderSize = 0;
            btnManualAdjustment.Click += (s, e) => OpenManualAdjustmentFlow();

            btnSelectAllPending = new Button
            {
                Text = "Marcar Pendientes",
                Size = new Size(145, 40),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSelectAllPending.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnSelectAllPending.Click += (s, e) => ToggleAllPending();

            flpBtns.Controls.AddRange(new Control[] { btnApplySelected, btnManualAdjustment, btnSelectAllPending });

            pnlFooter.Controls.Add(pnlSums);
            pnlFooter.Controls.Add(flpBtns);

            this.Controls.Add(pnlCenter);
            this.Controls.Add(pnlFooter);
            this.Controls.Add(pnlTop);
        }

        public void LoadData()
        {
            if (dtpTo.Value.Date < dtpFrom.Value.Date)
            {
                MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                dtpTo.Focus();
                return;
            }

            try
            {
                var cur = AuthService.CurrentUser;
                bool isSuperAdmin = cur?.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;
                chkAllBranches.Visible = isSuperAdmin;

                string? branch = (isSuperAdmin && chkAllBranches.Checked) ? null : CurrentBranch;
                string statusF = cboStatus.SelectedIndex switch
                {
                    1 => "pending",
                    2 => "applied",
                    _ => "all"
                };

                _items = _cashService.GetSubdepositItems(branch, dtpFrom.Value, dtpTo.Value, statusF);
                decimal appliedTotal = _cashService.GetTotalAppliedSubdeposits(branch, dtpFrom.Value, dtpTo.Value);

                _isUpdatingChecks = true;
                dgvItems.Rows.Clear();
                _dayGroups.Clear();

                var groupedByDay = _items
                    .GroupBy(it => it.EventDate.Date)
                    .OrderByDescending(g => g.Key)
                    .ToList();

                var dayFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                var statusFont = new Font("Segoe UI", 8.5f, FontStyle.Bold);

                for (int gIdx = 0; gIdx < groupedByDay.Count; gIdx++)
                {
                    var grp = groupedByDay[gIdx];
                    var dayItems = grp.OrderByDescending(x => x.EventDate).ToList();
                    bool isExpanded = gIdx == 0; // Primer día expandido por defecto para mostrar el árbol

                    int pendingCount = dayItems.Count(x => !x.IsApplied);
                    int appliedCount = dayItems.Count(x => x.IsApplied);
                    decimal pendingSum = dayItems.Where(x => !x.IsApplied).Sum(x => x.Amount);
                    decimal appliedSum = dayItems.Where(x => x.IsApplied).Sum(x => x.Amount);
                    decimal dayTotal = dayItems.Sum(x => x.Amount);

                    var distinctBranches = dayItems.Select(x => x.Branch).Where(b => !string.IsNullOrWhiteSpace(b)).Distinct().ToList();
                    string branchText = distinctBranches.Count == 1 ? distinctBranches[0] : (distinctBranches.Count > 1 ? "Varias" : "—");
                    string dayStatus = pendingCount == 0 ? "APLICADO" : (appliedCount == 0 ? "PENDIENTE" : "PARCIAL");

                    var groupNode = new DayGroupNode
                    {
                        Date = grp.Key,
                        IsExpanded = isExpanded
                    };
                    groupNode.Items.AddRange(dayItems);

                    int hdrIdx = dgvItems.Rows.Add(
                        false,
                        $"{(isExpanded ? "▾" : "▸")}  {grp.Key:dd/MM/yyyy}",
                        $"{dayItems.Count} mov.",
                        "DÍA",
                        branchText,
                        "—",
                        "—",
                        $"{pendingCount} pend. / {appliedCount} apl.",
                        $"Pendiente: C$ {pendingSum:N2}  •  Aplicado: C$ {appliedSum:N2}",
                        $"C$ {dayTotal:N2}",
                        dayStatus
                    );

                    var hdrRow = dgvItems.Rows[hdrIdx];
                    hdrRow.Tag = groupNode;
                    hdrRow.DefaultCellStyle.BackColor = Color.FromArgb(239, 246, 255);
                    hdrRow.DefaultCellStyle.Font = dayFont;
                    hdrRow.DefaultCellStyle.ForeColor = Color.FromArgb(15, 23, 42);
                    if (pendingCount == 0)
                        hdrRow.Cells["colCheck"].ReadOnly = true;

                    var hdrStCell = hdrRow.Cells["colStatus"];
                    hdrStCell.Style.Font = statusFont;
                    hdrStCell.Style.ForeColor = pendingCount == 0
                        ? Color.FromArgb(5, 150, 105)
                        : (appliedCount == 0 ? Color.FromArgb(217, 119, 6) : Color.FromArgb(37, 99, 235));

                    groupNode.HeaderRow = hdrRow;

                    for (int i = 0; i < dayItems.Count; i++)
                    {
                        var it = dayItems[i];
                        string branchConnector = (i == dayItems.Count - 1) ? "    └─ " : "    ├─ ";

                        int idx = dgvItems.Rows.Add(
                            false,
                            branchConnector + it.EventDate.ToString("dd/MM/yyyy"),
                            it.EventDate.ToString("HH:mm:ss"),
                            it.SessionId.HasValue ? $"#CS-{it.SessionId.Value:D4}" : "—",
                            it.Branch,
                            it.CashierUsername,
                            it.ClosedByUsername,
                            it.DocumentLabel,
                            it.Description,
                            $"C$ {it.Amount:N2}",
                            it.IsApplied ? "APLICADO" : "PENDIENTE"
                        );

                        var row = dgvItems.Rows[idx];
                        row.Tag = it;
                        row.Visible = isExpanded;

                        if (it.IsApplied)
                        {
                            row.Cells["colCheck"].ReadOnly = true;
                            row.DefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
                        }

                        var amtCell = row.Cells["colAmount"];
                        if (it.Amount < 0)
                            amtCell.Style.ForeColor = Color.FromArgb(220, 38, 38);
                        else if (it.IsManualAdjustment)
                            amtCell.Style.ForeColor = Color.FromArgb(37, 99, 235);

                        var stCell = row.Cells["colStatus"];
                        stCell.Style.Font = statusFont;
                        stCell.Style.ForeColor = it.IsApplied ? Color.FromArgb(5, 150, 105) : Color.FromArgb(217, 119, 6);

                        groupNode.ChildRows.Add(row);
                    }

                    _dayGroups.Add(groupNode);
                }

                _isUpdatingChecks = false;
                UiHelper.StyleDataGridView(dgvItems);
                lblAppliedSum.Text = $"Sumatoria Subdepósitos Aplicados: C$ {appliedTotal:N2}";
                UpdateSelectionSummary();
            }
            catch (Exception ex)
            {
                _isUpdatingChecks = false;
                MessageBox.Show(Database.DbConfig.FormatError(ex, "Error al cargar subdepósitos"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ToggleDayGroup(DayGroupNode group)
        {
            group.IsExpanded = !group.IsExpanded;
            group.HeaderRow.Cells["colDate"].Value = $"{(group.IsExpanded ? "▾" : "▸")}  {group.Date:dd/MM/yyyy}";
            foreach (var childRow in group.ChildRows)
                childRow.Visible = group.IsExpanded;
        }

        private void SetAllDaysExpanded(bool expanded)
        {
            foreach (var group in _dayGroups)
            {
                group.IsExpanded = expanded;
                group.HeaderRow.Cells["colDate"].Value = $"{(expanded ? "▾" : "▸")}  {group.Date:dd/MM/yyyy}";
                foreach (var childRow in group.ChildRows)
                    childRow.Visible = expanded;
            }
        }

        private void SyncParentCheckForDate(DateTime date)
        {
            var group = _dayGroups.Find(g => g.Date == date.Date);
            if (group == null) return;

            bool hasPending = false;
            bool allPendingChecked = true;
            for (int i = 0; i < group.ChildRows.Count; i++)
            {
                if (!group.Items[i].IsApplied)
                {
                    hasPending = true;
                    if (!Convert.ToBoolean(group.ChildRows[i].Cells["colCheck"].Value ?? false))
                    {
                        allPendingChecked = false;
                        break;
                    }
                }
            }

            _isUpdatingChecks = true;
            try
            {
                group.HeaderRow.Cells["colCheck"].Value = hasPending && allPendingChecked;
            }
            finally
            {
                _isUpdatingChecks = false;
            }
        }

        private void UpdateSelectionSummary()
        {
            int count = 0;
            decimal sum = 0m;

            foreach (DataGridViewRow row in dgvItems.Rows)
            {
                if (row.Tag is SubdepositItemDto item && !item.IsApplied && Convert.ToBoolean(row.Cells["colCheck"].Value ?? false))
                {
                    count++;
                    sum += item.Amount;
                }
            }

            lblSelectedSum.Text = $"Seleccionados: {count}  •  C$ {sum:N2}";
        }

        private void ToggleAllPending()
        {
            bool anyUnchecked = false;
            foreach (DataGridViewRow row in dgvItems.Rows)
            {
                if (row.Tag is SubdepositItemDto item && !item.IsApplied && !Convert.ToBoolean(row.Cells["colCheck"].Value ?? false))
                {
                    anyUnchecked = true;
                    break;
                }
            }

            _isUpdatingChecks = true;
            try
            {
                foreach (var group in _dayGroups)
                {
                    bool hasPending = false;
                    for (int i = 0; i < group.ChildRows.Count; i++)
                    {
                        if (!group.Items[i].IsApplied)
                        {
                            hasPending = true;
                            group.ChildRows[i].Cells["colCheck"].Value = anyUnchecked;
                        }
                    }
                    if (hasPending)
                        group.HeaderRow.Cells["colCheck"].Value = anyUnchecked;
                }
            }
            finally
            {
                _isUpdatingChecks = false;
            }
            UpdateSelectionSummary();
        }

        private void ApplySelectedSubdeposits()
        {
            var cur = AuthService.CurrentUser;
            if (cur == null) return;

            var selected = new List<SubdepositItemDto>();
            foreach (DataGridViewRow row in dgvItems.Rows)
            {
                if (row.Tag is SubdepositItemDto item && !item.IsApplied && Convert.ToBoolean(row.Cells["colCheck"].Value ?? false))
                    selected.Add(item);
            }

            if (selected.Count == 0)
            {
                MessageBox.Show("Marque con check al menos un retiro pendiente para aplicar.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var res = _cashService.ApplySubdeposits(selected, cur.Id);
            if (res.success)
            {
                MessageBox.Show(res.message, "Subdepósitos Aplicados", MessageBoxButtons.OK, MessageBoxIcon.Information);
                string branchLabel = chkAllBranches.Checked ? "Todas las sucursales" : CurrentBranch;
                ReportPrinter.PreviewSubdepositThermal(selected, cur, branchLabel);
                LoadData();
            }
            else
            {
                MessageBox.Show(res.message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenManualAdjustmentFlow()
        {
            var cur = AuthService.CurrentUser;
            if (cur == null) return;

            // 1. Solicitar credenciales de Administrador / Superadmin antes del ajuste manual
            User? authorizedAdmin = null;
            using (var authDlg = new AdminAuthorizationDialog())
            {
                var authRes = authDlg.ShowDialog();
                if (authRes != DialogResult.OK || authDlg.AuthorizedAdmin == null)
                    return;
                authorizedAdmin = authDlg.AuthorizedAdmin;
            }

            // Determinar si hay una fila seleccionada para asociar su sesión/retiro (opcional)
            SubdepositItemDto? selectedRow = null;
            if (dgvItems.SelectedRows.Count > 0)
            {
                selectedRow = dgvItems.SelectedRows[0].Tag as SubdepositItemDto;
            }

            // 2. Modal de Ajuste Manual (permite monto negativo o positivo + justificación obligatoria)
            using var dlg = new Form
            {
                Text = "Ajuste Manual de Subdepósito",
                ClientSize = new Size(490, 340),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };

            var pnlHdr = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Color.FromArgb(15, 23, 42) };
            pnlHdr.Controls.Add(new Label
            {
                Text = "AJUSTE MANUAL DE SUBDEPÓSITO",
                Location = new Point(20, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.White
            });
            pnlHdr.Controls.Add(new Label
            {
                Text = $"Autorizado por: {authorizedAdmin.Username}  |  Sucursal: {CurrentBranch}",
                Location = new Point(20, 36),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(148, 163, 184)
            });

            var lblInfo = new Label
            {
                Text = selectedRow?.SessionId != null
                    ? $"Referencia seleccionada: Sesión #CS-{selectedRow.SessionId.Value:D4} ({selectedRow.DocumentLabel})"
                    : $"Ajuste general para sucursal: {CurrentBranch}",
                Location = new Point(20, 76),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(37, 99, 235)
            };

            var lblAmt = new Label
            {
                Text = "Monto del Ajuste C$ (puede ser positivo o negativo, ej: -200 o 200):",
                Location = new Point(20, 104),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85)
            };

            var txtAmount = new TextBox
            {
                Location = new Point(20, 128),
                Width = 450,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                PlaceholderText = "Ej: -150.00 o 150.00"
            };

            var lblJust = new Label
            {
                Text = "Justificación del Ajuste (*):",
                Location = new Point(20, 168),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85)
            };

            var txtJust = new TextBox
            {
                Location = new Point(20, 192),
                Size = new Size(450, 72),
                Multiline = true,
                Font = new Font("Segoe UI", 9.5f),
                PlaceholderText = "Explique el faltante o sobrante irreal a compensar..."
            };

            var pnlFoot = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = Color.FromArgb(248, 250, 252) };
            var btnCancel = new Button
            {
                Text = "Cancelar",
                Location = new Point(225, 11),
                Size = new Size(105, 36),
                BackColor = Color.FromArgb(226, 232, 240),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel,
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderSize = 0;

            var btnSave = new Button
            {
                Text = "Aplicar Ajuste",
                Location = new Point(338, 11),
                Size = new Size(132, 36),
                BackColor = Color.FromArgb(217, 119, 6),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += (s, e) =>
            {
                string raw = txtAmount.Text.Trim().Replace(",", ".");
                if (!decimal.TryParse(raw, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal amt) || amt == 0)
                {
                    MessageBox.Show("Ingrese un monto numérico válido distinto de cero (puede ser positivo o negativo).", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtAmount.Focus();
                    return;
                }

                var res = _cashService.CreateManualAdjustment(
                    selectedRow?.Branch ?? CurrentBranch,
                    selectedRow?.SessionId,
                    selectedRow?.WithdrawalId,
                    amt,
                    txtJust.Text,
                    cur.Id,
                    authorizedAdmin.Id);

                if (res.success)
                {
                    MessageBox.Show(res.message, "Ajuste Registrado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(res.message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            pnlFoot.Controls.AddRange(new Control[] { btnCancel, btnSave });
            dlg.Controls.AddRange(new Control[] { pnlHdr, lblInfo, lblAmt, txtAmount, lblJust, txtJust, pnlFoot });
            dlg.CancelButton = btnCancel;

            if (dlg.ShowDialog() == DialogResult.OK)
                LoadData();
        }
    }
}
