using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SoleipharmaWin.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Views
{
    public class BranchTransferControl : UserControl
    {
        private readonly BranchTransferService _transferService = new();
        private readonly BranchService _branchService = new();
        private readonly ProductService _productService = new();

        private ComboBox cboStatus = null!;
        private ComboBox cboDirection = null!;
        private TextBox txtSearch = null!;
        private DateTimePicker dtpFrom = null!;
        private DateTimePicker dtpTo = null!;
        private Button btnNew = null!;
        private Button btnReceive = null!;
        private Button btnPrintBoleta = null!;
        private Button btnPrintShortage = null!;
        private Button btnRefresh = null!;

        private Label lblKpiTotal = null!;
        private Label lblKpiPending = null!;
        private Label lblKpiReceived = null!;
        private Label lblKpiDirection = null!;

        private DataGridView dgvTransfers = null!;
        private DataGridView dgvDetails = null!;
        private Label lblDetailTitle = null!;
        private Label lblDetailSummary = null!;

        private List<BranchTransferDto> _allTransfers = new();
        private List<BranchTransferDto> _transfers = new();
        private BranchTransferDto? _selectedTransfer = null;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

        public BranchTransferControl()
        {
            InitializeComponent();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.F2:
                    ShowCreateTransferDialog();
                    return true;
                case Keys.F4:
                    if (btnReceive.Enabled) OpenReceiveDialog();
                    return true;
                case Keys.F5:
                    if (btnPrintBoleta.Enabled && _selectedTransfer != null)
                        ReportPrinter.PreviewBranchTransfer(_selectedTransfer);
                    return true;
                case Keys.F6:
                    if (btnPrintShortage.Enabled && _selectedTransfer != null)
                        ReportPrinter.PreviewBranchTransferShortage(_selectedTransfer);
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.FromArgb(241, 245, 249);
            this.Font = new Font("Segoe UI", 9.5f);

            // 1. Barra Superior (Título + Filtros)
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 98,
                BackColor = Color.White,
                Padding = new Padding(16, 10, 16, 10)
            };

            var pnlTopAccent = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = Color.FromArgb(226, 232, 240)
            };

            var pnlHeaderRow = new Panel { Dock = DockStyle.Top, Height = 36 };
            var lblTitle = new Label
            {
                Text = "Traslados entre Sucursales",
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(0, 2),
                AutoSize = true
            };
            var lblSubtitle = new Label
            {
                Text = "Control de envíos, recepciones y actas de faltantes",
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Dock = DockStyle.Right,
                TextAlign = ContentAlignment.MiddleRight,
                AutoSize = true,
                Padding = new Padding(0, 6, 0, 0)
            };
            pnlHeaderRow.Controls.Add(lblTitle);
            pnlHeaderRow.Controls.Add(lblSubtitle);

            var flpFilters = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 38,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            flpFilters.Controls.Add(new Label { Text = "Buscar:", AutoSize = true, Margin = new Padding(0, 6, 4, 0), Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), ForeColor = Color.FromArgb(51, 65, 85) });
            txtSearch = new TextBox
            {
                Width = 175,
                PlaceholderText = "Boleta, sucursal o usuario...",
                Font = new Font("Segoe UI", 9f),
                Margin = new Padding(0, 2, 12, 0)
            };
            txtSearch.TextChanged += (s, e) => ApplyClientFilters();
            flpFilters.Controls.Add(txtSearch);

            flpFilters.Controls.Add(new Label { Text = "Dirección:", AutoSize = true, Margin = new Padding(0, 6, 4, 0), Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), ForeColor = Color.FromArgb(51, 65, 85) });
            cboDirection = new ComboBox
            {
                Width = 115,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9f),
                Margin = new Padding(0, 2, 12, 0)
            };
            cboDirection.Items.AddRange(new object[] { "Todas", "Entrantes", "Salientes" });
            cboDirection.SelectedIndex = 0;
            cboDirection.SelectedIndexChanged += (s, e) => ApplyClientFilters();
            flpFilters.Controls.Add(cboDirection);

            flpFilters.Controls.Add(new Label { Text = "Estado:", AutoSize = true, Margin = new Padding(0, 6, 4, 0), Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), ForeColor = Color.FromArgb(51, 65, 85) });
            cboStatus = new ComboBox
            {
                Width = 120,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9f),
                Margin = new Padding(0, 2, 12, 0)
            };
            cboStatus.Items.AddRange(new object[] { "Todos", "Pendientes", "Recibidos", "Cancelados" });
            cboStatus.SelectedIndex = 0;
            cboStatus.SelectedIndexChanged += (s, e) => LoadTransfers();
            flpFilters.Controls.Add(cboStatus);

            flpFilters.Controls.Add(new Label { Text = "Desde:", AutoSize = true, Margin = new Padding(0, 6, 4, 0), Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), ForeColor = Color.FromArgb(51, 65, 85) });
            dtpFrom = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Width = 110,
                Value = DateTime.Today,
                Margin = new Padding(0, 2, 10, 0)
            };
            flpFilters.Controls.Add(dtpFrom);

            flpFilters.Controls.Add(new Label { Text = "Hasta:", AutoSize = true, Margin = new Padding(0, 6, 4, 0), Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), ForeColor = Color.FromArgb(51, 65, 85) });
            dtpTo = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Width = 110,
                Value = DateTime.Today,
                Margin = new Padding(0, 2, 12, 0)
            };
            dtpTo.ValueChanged += (s, e) =>
            {
                if (dtpTo.Value.Date < dtpFrom.Value.Date)
                    MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };
            flpFilters.Controls.Add(dtpTo);

            btnRefresh = CreateActionBtn("🔄 Consultar", Color.FromArgb(37, 99, 235), 112, 30);
            btnRefresh.Margin = new Padding(0, 0, 0, 0);
            btnRefresh.Click += (s, e) => LoadTransfers();
            flpFilters.Controls.Add(btnRefresh);

            pnlTop.Controls.Add(flpFilters);
            pnlTop.Controls.Add(pnlHeaderRow);
            pnlTop.Controls.Add(pnlTopAccent);

            // 2. Barra de KPIs / Resumen
            var pnlKpis = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = Color.FromArgb(241, 245, 249),
                Padding = new Padding(16, 10, 16, 4)
            };

            var tlpKpis = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            for (int i = 0; i < 4; i++)
                tlpKpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

            lblKpiTotal = CreateKpiCard(tlpKpis, 0, "TOTAL TRASLADOS", "0", Color.FromArgb(37, 99, 235));
            lblKpiPending = CreateKpiCard(tlpKpis, 1, "PENDIENTES", "0", Color.FromArgb(217, 119, 6));
            lblKpiReceived = CreateKpiCard(tlpKpis, 2, "RECIBIDOS", "0", Color.FromArgb(5, 150, 105));
            lblKpiDirection = CreateKpiCard(tlpKpis, 3, "ENTRANTES / SALIENTES", "0 / 0", Color.FromArgb(79, 70, 229));

            pnlKpis.Controls.Add(tlpKpis);

            // 3. Footer con botones de acción
            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 60,
                BackColor = Color.White,
                Padding = new Padding(16, 11, 16, 11)
            };
            pnlFooter.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(226, 232, 240) });

            var lblShortcuts = new Label
            {
                Text = "Atajos: F2 Nuevo  •  F4 Recibir  •  F5 Boleta  •  F6 Faltantes  •  Doble clic para acción rápida",
                Dock = DockStyle.Left,
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Padding = new Padding(0, 10, 0, 0)
            };

            var flpFooter = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            btnNew = CreateActionBtn("➕ F2 Nuevo Traslado", Color.FromArgb(37, 99, 235), 160, 36);
            btnNew.Click += (s, e) => ShowCreateTransferDialog();

            btnReceive = CreateActionBtn("📥 F4 Recibir", Color.FromArgb(16, 185, 129), 130, 36);
            btnReceive.Enabled = false;
            btnReceive.Click += (s, e) => OpenReceiveDialog();

            btnPrintBoleta = CreateActionBtn("🖨 F5 Boleta", Color.FromArgb(79, 70, 229), 125, 36);
            btnPrintBoleta.Enabled = false;
            btnPrintBoleta.Click += (s, e) =>
            {
                if (_selectedTransfer != null)
                    ReportPrinter.PreviewBranchTransfer(_selectedTransfer);
            };

            btnPrintShortage = CreateActionBtn("⚠ F6 Faltantes", Color.FromArgb(220, 38, 38), 135, 36);
            btnPrintShortage.Enabled = false;
            btnPrintShortage.Click += (s, e) =>
            {
                if (_selectedTransfer != null)
                    ReportPrinter.PreviewBranchTransferShortage(_selectedTransfer);
            };

            flpFooter.Controls.AddRange(new Control[] { btnPrintShortage, btnPrintBoleta, btnReceive, btnNew });
            pnlFooter.Controls.Add(lblShortcuts);
            pnlFooter.Controls.Add(flpFooter);

            // 4. Contenedor Split: Arriba Listado, Abajo Detalle
            var pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16, 8, 16, 12),
                BackColor = Color.FromArgb(241, 245, 249)
            };

            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 285,
                SplitterWidth = 8,
                BackColor = Color.FromArgb(241, 245, 249)
            };

            // Tarjeta superior: Lista de traslados
            var cardTransfers = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(1)
            };

            var pnlListHdr = new Panel { Dock = DockStyle.Top, Height = 36, BackColor = Color.FromArgb(248, 250, 252), Padding = new Padding(12, 0, 12, 0) };
            pnlListHdr.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Color.FromArgb(226, 232, 240) });
            pnlListHdr.Controls.Add(new Label
            {
                Text = "Listado de Traslados",
                Dock = DockStyle.Left,
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Padding = new Padding(0, 8, 0, 0)
            });

            dgvTransfers = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(241, 245, 249),
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 33 },
                Font = new Font("Segoe UI", 9f)
            };
            dgvTransfers.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvTransfers.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvTransfers.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(51, 65, 85);
            dgvTransfers.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            dgvTransfers.ColumnHeadersHeight = 34;
            dgvTransfers.EnableHeadersVisualStyles = false;
            dgvTransfers.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            dgvTransfers.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            dgvTransfers.DefaultCellStyle.SelectionForeColor = Color.FromArgb(15, 23, 42);

            dgvTransfers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Boleta", Name = "colId", FillWeight = 10 });
            dgvTransfers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dirección", Name = "colDir", FillWeight = 12 });
            dgvTransfers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Origen", Name = "colFrom", FillWeight = 16 });
            dgvTransfers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Destino", Name = "colTo", FillWeight = 16 });
            dgvTransfers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Estado", Name = "colStatus", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgvTransfers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Enviado Por", Name = "colCreated", FillWeight = 13 });
            dgvTransfers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Recibido Por", Name = "colReceived", FillWeight = 13 });
            dgvTransfers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha", Name = "colDate", FillWeight = 14 });

            dgvTransfers.SelectionChanged += DgvTransfers_SelectionChanged;
            dgvTransfers.DoubleClick += (s, e) =>
            {
                if (btnReceive.Enabled) OpenReceiveDialog();
                else if (btnPrintBoleta.Enabled && _selectedTransfer != null)
                    ReportPrinter.PreviewBranchTransfer(_selectedTransfer);
            };

            cardTransfers.Controls.Add(dgvTransfers);
            cardTransfers.Controls.Add(pnlListHdr);

            // Tarjeta inferior: Detalle de productos
            var cardDetails = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(1)
            };

            var pnlDetailHeader = new Panel { Dock = DockStyle.Top, Height = 36, BackColor = Color.FromArgb(248, 250, 252), Padding = new Padding(12, 0, 12, 0) };
            pnlDetailHeader.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Color.FromArgb(226, 232, 240) });

            lblDetailTitle = new Label
            {
                Text = "Detalle de Productos del Traslado",
                Dock = DockStyle.Left,
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Padding = new Padding(0, 8, 0, 0)
            };
            lblDetailSummary = new Label
            {
                Text = "Seleccione un traslado para ver sus productos",
                Dock = DockStyle.Right,
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139),
                Padding = new Padding(0, 9, 0, 0)
            };
            pnlDetailHeader.Controls.Add(lblDetailTitle);
            pnlDetailHeader.Controls.Add(lblDetailSummary);

            dgvDetails = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(241, 245, 249),
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 30 },
                Font = new Font("Segoe UI", 9f)
            };
            dgvDetails.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvDetails.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            dgvDetails.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(51, 65, 85);
            dgvDetails.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            dgvDetails.ColumnHeadersHeight = 32;
            dgvDetails.EnableHeadersVisualStyles = false;
            dgvDetails.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            dgvDetails.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            dgvDetails.DefaultCellStyle.SelectionForeColor = Color.FromArgb(15, 23, 42);

            dgvDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 16 });
            dgvDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 36 });
            dgvDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Unit.", FillWeight = 12, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Enviado", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Recibido", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgvDetails.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Diferencia", FillWeight = 14, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });

            cardDetails.Controls.Add(dgvDetails);
            cardDetails.Controls.Add(pnlDetailHeader);

            split.Panel1.Controls.Add(cardTransfers);
            split.Panel2.Controls.Add(cardDetails);
            pnlBody.Controls.Add(split);

            this.Controls.Add(pnlBody);
            this.Controls.Add(pnlKpis);
            this.Controls.Add(pnlFooter);
            this.Controls.Add(pnlTop);
        }

        private static Label CreateKpiCard(TableLayoutPanel parent, int col, string title, string value, Color accentColor)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = new Padding(col == 0 ? 0 : 6, 0, col == 3 ? 0 : 6, 0),
                Padding = new Padding(12, 8, 12, 6)
            };
            card.Controls.Add(new Panel
            {
                Dock = DockStyle.Left,
                Width = 4,
                BackColor = accentColor
            });

            var lblT = new Label
            {
                Text = title,
                Location = new Point(16, 7),
                AutoSize = true,
                Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139)
            };
            var lblV = new Label
            {
                Text = value,
                Location = new Point(16, 23),
                AutoSize = true,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42)
            };

            card.Controls.Add(lblT);
            card.Controls.Add(lblV);
            parent.Controls.Add(card, col, 0);
            return lblV;
        }

        private static Button CreateActionBtn(string text, Color bg, int minWidth, int height)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(minWidth, height),
                Padding = new Padding(12, 0, 12, 0),
                BackColor = bg,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 0, 0),
                Tag = bg
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.EnabledChanged += (s, e) =>
            {
                if (btn.Tag is not Color baseBg) return;
                if (btn.Enabled)
                {
                    btn.BackColor = baseBg;
                    btn.ForeColor = Color.White;
                }
                else
                {
                    btn.BackColor = Color.FromArgb(226, 232, 240);
                    btn.ForeColor = Color.FromArgb(148, 163, 184);
                }
            };
            return btn;
        }

        private string GetSelectedStatusCode()
        {
            return cboStatus.SelectedIndex switch
            {
                1 => "pendiente",
                2 => "recibido",
                3 => "cancelado",
                _ => "all"
            };
        }

        public void LoadTransfers()
        {
            if (dtpTo.Value.Date < dtpFrom.Value.Date)
            {
                MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                dtpTo.Focus();
                return;
            }

            try
            {
                string status = GetSelectedStatusCode();
                _allTransfers = _transferService.GetTransfers(CurrentBranch, status, dtpFrom.Value, dtpTo.Value);
                ApplyClientFilters();
            }
            catch (Exception ex)
            {
                MessageBox.Show(Database.DbConfig.FormatError(ex, "Error al cargar traslados"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ApplyClientFilters()
        {
            string q = txtSearch?.Text?.Trim() ?? "";
            int dirIdx = cboDirection?.SelectedIndex ?? 0;

            IEnumerable<BranchTransferDto> query = _allTransfers;

            if (dirIdx == 1) // Entrantes
                query = query.Where(t => !t.FromBranch.Equals(CurrentBranch, StringComparison.OrdinalIgnoreCase));
            else if (dirIdx == 2) // Salientes
                query = query.Where(t => t.FromBranch.Equals(CurrentBranch, StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(q))
            {
                query = query.Where(t =>
                    $"#BT-{t.Id:D4}".Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    t.FromBranch.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    t.ToBranch.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    (t.CreatedByName?.Contains(q, StringComparison.OrdinalIgnoreCase) == true) ||
                    (t.ReceivedByName?.Contains(q, StringComparison.OrdinalIgnoreCase) == true));
            }

            _transfers = query.ToList();

            dgvTransfers.Rows.Clear();
            dgvDetails.Rows.Clear();
            _selectedTransfer = null;
            lblDetailTitle.Text = "Detalle de Productos del Traslado";
            lblDetailSummary.Text = "Seleccione un traslado para ver sus productos";
            UpdateActionButtons();

            int incoming = 0, outgoing = 0, pending = 0, received = 0;

            foreach (var t in _transfers)
            {
                bool isOutgoing = t.FromBranch.Equals(CurrentBranch, StringComparison.OrdinalIgnoreCase);
                if (isOutgoing) outgoing++; else incoming++;
                if (t.Status == "pendiente") pending++;
                else if (t.Status == "recibido") received++;

                string dir = isOutgoing ? "📤 Saliente" : "📥 Entrante";

                int idx = dgvTransfers.Rows.Add(
                    $"#BT-{t.Id:D4}",
                    dir,
                    t.FromBranch,
                    t.ToBranch,
                    t.Status.ToUpper(),
                    t.CreatedByName,
                    string.IsNullOrEmpty(t.ReceivedByName) ? "—" : t.ReceivedByName,
                    t.CreatedAt.ToString("dd/MM/yyyy HH:mm")
                );

                var row = dgvTransfers.Rows[idx];
                row.Cells["colId"].Style.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                row.Cells["colStatus"].Style.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);

                if (t.Status == "pendiente")
                    row.Cells["colStatus"].Style.ForeColor = Color.FromArgb(202, 138, 4);
                else if (t.Status == "recibido")
                    row.Cells["colStatus"].Style.ForeColor = Color.FromArgb(5, 150, 105);
                else
                    row.Cells["colStatus"].Style.ForeColor = Color.Gray;
            }

            lblKpiTotal.Text = _transfers.Count.ToString();
            lblKpiPending.Text = pending.ToString();
            lblKpiReceived.Text = received.ToString();
            lblKpiDirection.Text = $"{incoming} / {outgoing}";
        }

        private void DgvTransfers_SelectionChanged(object? sender, EventArgs e)
        {
            if (dgvTransfers.SelectedRows.Count == 0)
            {
                _selectedTransfer = null;
                UpdateActionButtons();
                return;
            }

            int idx = dgvTransfers.SelectedRows[0].Index;
            if (idx < 0 || idx >= _transfers.Count) return;

            var summary = _transfers[idx];
            _selectedTransfer = _transferService.GetTransferWithItems(summary.Id);

            dgvDetails.Rows.Clear();
            if (_selectedTransfer != null)
            {
                lblDetailTitle.Text = $"Detalle del Traslado #BT-{_selectedTransfer.Id:D4}  ({_selectedTransfer.FromBranch} ➔ {_selectedTransfer.ToBranch})";
                int totalUnits = _selectedTransfer.Items.Sum(i => i.QuantitySent);
                decimal totalCost = _selectedTransfer.Items.Sum(i => i.UnitCost * i.QuantitySent);
                lblDetailSummary.Text = $"{_selectedTransfer.Items.Count} producto(s)  •  {totalUnits} unidades  •  Costo Total: C$ {totalCost:N2}";

                foreach (var it in _selectedTransfer.Items)
                {
                    string recStr = it.QuantityReceived.HasValue ? it.QuantityReceived.Value.ToString() : "Pendiente";
                    string diffStr = "—";
                    if (it.QuantityReceived.HasValue)
                    {
                        int d = it.QuantityReceived.Value - it.QuantitySent;
                        diffStr = d == 0 ? "✓ Completo" : (d < 0 ? $"{d} Faltante" : $"+{d}");
                    }

                    int rIdx = dgvDetails.Rows.Add(
                        string.IsNullOrEmpty(it.Barcode) ? "—" : it.Barcode,
                        it.ProductName,
                        $"C$ {it.UnitCost:N2}",
                        it.QuantitySent,
                        recStr,
                        diffStr
                    );

                    if (it.QuantityReceived.HasValue && it.QuantityReceived.Value < it.QuantitySent)
                    {
                        dgvDetails.Rows[rIdx].Cells[5].Style.ForeColor = Color.FromArgb(220, 38, 38);
                        dgvDetails.Rows[rIdx].Cells[5].Style.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                    }
                    else if (it.QuantityReceived.HasValue && it.QuantityReceived.Value == it.QuantitySent)
                    {
                        dgvDetails.Rows[rIdx].Cells[5].Style.ForeColor = Color.FromArgb(5, 150, 105);
                        dgvDetails.Rows[rIdx].Cells[5].Style.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
                    }
                }
            }

            UpdateActionButtons();
        }

        private void UpdateActionButtons()
        {
            if (_selectedTransfer == null)
            {
                btnReceive.Enabled = false;
                btnPrintBoleta.Enabled = false;
                btnPrintShortage.Enabled = false;
                return;
            }

            bool isPending = _selectedTransfer.Status == "pendiente";
            bool isDest = _selectedTransfer.ToBranch.Equals(CurrentBranch, StringComparison.OrdinalIgnoreCase);
            bool isSuperAdmin = AuthService.CurrentUser?.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;

            btnReceive.Enabled = isPending && (isDest || isSuperAdmin);
            btnPrintBoleta.Enabled = true;

            bool hasShortage = _selectedTransfer.Status == "recibido" &&
                _selectedTransfer.Items.Any(i => i.QuantityReceived.HasValue && i.QuantityReceived.Value < i.QuantitySent);
            btnPrintShortage.Enabled = hasShortage;
        }

        private void OpenReceiveDialog()
        {
            if (_selectedTransfer == null || _selectedTransfer.Status != "pendiente") return;

            using var dlg = new ReceiveTransferDialog(_selectedTransfer);
            if (dlg.ShowDialog() == DialogResult.OK && dlg.ReceivedSuccessfully)
            {
                var updated = _transferService.GetTransferWithItems(_selectedTransfer.Id);
                LoadTransfers();

                if (updated != null)
                {
                    if (dlg.HasShortage)
                    {
                        if (MessageBox.Show("El traslado se recibió con faltantes.\n¿Desea ver la vista previa del Acta de Faltantes?", "Acta de Faltantes", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                            ReportPrinter.PreviewBranchTransferShortage(updated);
                    }
                    else
                    {
                        if (MessageBox.Show("¿Desea imprimir la Boleta de Traslado recibido?", "Boleta", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                            ReportPrinter.PreviewBranchTransfer(updated);
                    }
                }
            }
        }

        private void ShowCreateTransferDialog()
        {
            using var dlg = new Form
            {
                Text = $"Nuevo Traslado desde {CurrentBranch} — Soleipharma",
                ClientSize = new Size(860, 600),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.FromArgb(241, 245, 249),
                Font = new Font("Segoe UI", 9.5f),
                AutoScaleMode = AutoScaleMode.Dpi
            };

            // Header oscuro profesional
            var pnlHdr = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Color.FromArgb(15, 23, 42), Padding = new Padding(18, 10, 18, 10) };
            pnlHdr.Controls.Add(new Label
            {
                Text = "NUEVO TRASLADO ENTRE SUCURSALES",
                Location = new Point(18, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.White
            });
            pnlHdr.Controls.Add(new Label
            {
                Text = $"Sucursal Origen: {CurrentBranch}  •  Envío de inventario con autorización administrativa",
                Location = new Point(18, 36),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(148, 163, 184)
            });

            // Panel de formulario estructurado con TableLayoutPanel
            var pnlForm = new Panel
            {
                Dock = DockStyle.Top,
                Height = 122,
                BackColor = Color.White,
                Padding = new Padding(16, 12, 16, 12)
            };
            pnlForm.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Color.FromArgb(226, 232, 240) });

            var tlpForm = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 6,
                RowCount = 2
            };
            tlpForm.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));       // Label 1
            tlpForm.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));   // Control 1
            tlpForm.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));       // Label 2
            tlpForm.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));   // Control 2
            tlpForm.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));       // Label 3 / Qty
            tlpForm.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));       // Button

            tlpForm.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            tlpForm.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));

            var lblTo = new Label { Text = "Sucursal Destino:", AutoSize = true, Anchor = AnchorStyles.Left, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Margin = new Padding(0, 0, 8, 0) };
            var cboTo = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 6, 16, 6) };
            var branches = _branchService.GetAllBranches();
            foreach (var b in branches)
            {
                if (!b.Name.Equals(CurrentBranch, StringComparison.OrdinalIgnoreCase))
                    cboTo.Items.Add(b.Name);
            }
            if (cboTo.Items.Count > 0) cboTo.SelectedIndex = 0;

            var lblNotes = new Label { Text = "Notas / Referencia:", AutoSize = true, Anchor = AnchorStyles.Left, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Margin = new Padding(0, 0, 8, 0) };
            var txtNotes = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Observaciones opcionales del envío...", Margin = new Padding(0, 6, 0, 6) };

            tlpForm.Controls.Add(lblTo, 0, 0);
            tlpForm.Controls.Add(cboTo, 1, 0);
            tlpForm.Controls.Add(lblNotes, 2, 0);
            tlpForm.Controls.Add(txtNotes, 3, 0);
            tlpForm.SetColumnSpan(txtNotes, 3);

            var lblProd = new Label { Text = "Producto:", AutoSize = true, Anchor = AnchorStyles.Left, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Margin = new Padding(0, 0, 8, 0) };
            var txtProd = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Escanear código o escribir nombre y presionar Enter...", Margin = new Padding(0, 8, 16, 6) };
            var lblQty = new Label { Text = "Cantidad:", AutoSize = true, Anchor = AnchorStyles.Left, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Margin = new Padding(0, 0, 8, 0) };
            var nudQty = new NumericUpDown { Width = 90, Minimum = 1, Maximum = 99999, Value = 1, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 12, 6) };
            var btnAdd = CreateActionBtn("➕ Agregar", Color.FromArgb(37, 99, 235), 130, 32);
            btnAdd.Anchor = AnchorStyles.Right;
            btnAdd.Margin = new Padding(4, 5, 0, 5);

            tlpForm.Controls.Add(lblProd, 0, 1);
            tlpForm.Controls.Add(txtProd, 1, 1);
            tlpForm.SetColumnSpan(txtProd, 2);
            tlpForm.Controls.Add(lblQty, 3, 1);
            tlpForm.Controls.Add(nudQty, 4, 1);
            tlpForm.Controls.Add(btnAdd, 5, 1);

            pnlForm.Controls.Add(tlpForm);

            var dgvNew = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(241, 245, 249),
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 32 },
                Font = new Font("Segoe UI", 9f)
            };
            dgvNew.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvNew.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvNew.ColumnHeadersHeight = 32;
            dgvNew.EnableHeadersVisualStyles = false;

            dgvNew.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 20, ReadOnly = true });
            dgvNew.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 45, ReadOnly = true });
            dgvNew.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Stock Disp.", FillWeight = 14, ReadOnly = true, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgvNew.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cant. Enviar", FillWeight = 14, ReadOnly = true, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgvNew.Columns.Add(new DataGridViewButtonColumn { HeaderText = "Quitar", Text = "✕", UseColumnTextForButtonValue = true, FillWeight = 9 });

            var newItems = new List<(Product prod, int qty)>();

            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 62, BackColor = Color.White, Padding = new Padding(16, 12, 16, 12) };
            pnlBottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(226, 232, 240) });

            var lblNewTotals = new Label
            {
                Text = "0 productos  •  0 unidades a enviar",
                Dock = DockStyle.Left,
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Padding = new Padding(0, 8, 0, 0)
            };

            var flpDlgBtns = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false
            };

            var btnSave = CreateActionBtn("✅ Enviar Traslado", Color.FromArgb(16, 185, 129), 175, 36);
            var btnCancel = CreateActionBtn("Cancelar", Color.FromArgb(100, 116, 139), 105, 36);
            btnCancel.DialogResult = DialogResult.Cancel;

            flpDlgBtns.Controls.AddRange(new Control[] { btnSave, btnCancel });
            pnlBottom.Controls.Add(lblNewTotals);
            pnlBottom.Controls.Add(flpDlgBtns);

            Action refreshNewGrid = () =>
            {
                dgvNew.Rows.Clear();
                int totalU = 0;
                foreach (var it in newItems)
                {
                    dgvNew.Rows.Add(it.prod.Barcode ?? "—", it.prod.Name, it.prod.Stock, it.qty);
                    totalU += it.qty;
                }
                lblNewTotals.Text = $"{newItems.Count} producto(s)  •  {totalU} unidades a enviar";
            };

            Action addProd = () =>
            {
                string q = txtProd.Text.Trim();
                if (string.IsNullOrEmpty(q)) return;

                var p = _productService.FindByBarcode(q, CurrentBranch);
                if (p == null)
                {
                    var found = _productService.SearchProducts(q, CurrentBranch);
                    if (found.Count == 1 && !ProductService.IsWildcardAll(q)) p = found[0];
                    else if (found.Count >= 1)
                    {
                        p = SoleipharmaWin.Forms.ProductPickerDialog.Pick(
                            found,
                            $"Catálogo de Productos — Traslado desde {CurrentBranch}",
                            q);
                    }
                }

                if (p == null)
                {
                    MessageBox.Show($"Producto '{q}' no encontrado en {CurrentBranch}.", "No encontrado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int qty = (int)nudQty.Value;
                if (p.Stock < qty)
                {
                    MessageBox.Show($"Stock insuficiente en {CurrentBranch}.\nDisponible: {p.Stock}", "Stock Insuficiente", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                int existingIdx = newItems.FindIndex(x => x.prod.Id == p.Id);
                if (existingIdx >= 0)
                {
                    int tot = newItems[existingIdx].qty + qty;
                    if (tot > p.Stock)
                    {
                        MessageBox.Show($"Stock insuficiente. Disponible: {p.Stock}", "Stock Insuficiente", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    newItems[existingIdx] = (p, tot);
                }
                else
                {
                    newItems.Add((p, qty));
                }

                refreshNewGrid();
                txtProd.Clear();
                nudQty.Value = 1;
                txtProd.Focus();
            };

            txtProd.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; addProd(); } };
            btnAdd.Click += (s, e) => addProd();
            dgvNew.CellContentClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == 4)
                {
                    newItems.RemoveAt(e.RowIndex);
                    refreshNewGrid();
                }
            };

            btnSave.Click += (s, e) =>
            {
                if (cboTo.SelectedItem == null)
                {
                    MessageBox.Show("Seleccione la sucursal destino.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (newItems.Count == 0)
                {
                    MessageBox.Show("Agregue al menos un producto.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                using var auth = new AdminAuthorizationDialog();
                if (auth.ShowDialog() != DialogResult.OK || auth.AuthorizedAdmin == null) return;

                var payload = newItems.Select(x => (x.prod.Id, x.qty)).ToList();
                var res = _transferService.CreateTransfer(CurrentBranch, cboTo.SelectedItem.ToString()!, txtNotes.Text, payload, auth.AuthorizedAdmin);
                if (res.success)
                {
                    MessageBox.Show(res.message, "Traslado Enviado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(res.message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14) };
            pnlCenter.Controls.Add(dgvNew);

            dlg.Controls.Add(pnlCenter);
            dlg.Controls.Add(pnlBottom);
            dlg.Controls.Add(pnlForm);
            dlg.Controls.Add(pnlHdr);
            dlg.CancelButton = btnCancel;

            if (dlg.ShowDialog() == DialogResult.OK)
            {
                LoadTransfers();
            }
        }
    }
}
