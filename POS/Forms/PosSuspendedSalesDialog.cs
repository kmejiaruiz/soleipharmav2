using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SoleipharmaPOS.Services;
using SoleipharmaWin.Database;
using SoleipharmaWin.Forms;

namespace SoleipharmaPOS.Forms
{
    public class PosSuspendedSalesDialog : Form
    {
        private readonly string _branch;
        private readonly PosService _posService = new();
        private List<PosSuspendedSaleDto> _list = new();
        private DataGridView dgv = null!;
        private Button btnResume = null!;
        private Button btnDiscard = null!;

        public PosSuspendedSaleDto? ResumedSale { get; private set; }

        public PosSuspendedSalesDialog(string branch)
        {
            _branch = branch;
            InitializeComponent();
            LoadSuspended();
        }

        private void InitializeComponent()
        {
            Text = $"Ventas en Espera — {_branch}";
            ClientSize = new Size(760, 440);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 62,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(18, 10, 18, 10)
            };
            pnlTop.Controls.Add(new Label
            {
                Text = "Tickets Suspendidos / Ventas en Espera (F6)",
                Location = new Point(18, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.White
            });
            pnlTop.Controls.Add(new Label
            {
                Text = $"Seleccione una venta en espera para reanudarla en el carrito  •  Sucursal: {_branch}",
                Location = new Point(18, 36),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(148, 163, 184)
            });

            dgv = new DataGridView
            {
                Location = new Point(16, 76),
                Size = new Size(728, 290),
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeight = 34,
                RowTemplate = { Height = 32 }
            };
            dgv.EnableHeadersVisualStyles = false;
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(30, 41, 59);
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);

            dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colId", HeaderText = "# Espera", FillWeight = 11 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colDate", HeaderText = "Hora", FillWeight = 18 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colRef", HeaderText = "Referencia / Cliente", FillWeight = 29 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colCashier", HeaderText = "Cajero", FillWeight = 20 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colItems", HeaderText = "Líneas", FillWeight = 10, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colTotal", HeaderText = "Total", FillWeight = 14, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) } });

            dgv.SelectionChanged += (_, _) => UpdateButtons();
            dgv.CellDoubleClick += (_, _) => ResumeSelected();

            var btnClose = new Button
            {
                Text = "Cerrar (Esc)",
                Location = new Point(16, 382),
                Size = new Size(130, 42),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel
            };
            btnClose.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

            btnDiscard = new Button
            {
                Text = "Descartar",
                Location = new Point(392, 382),
                Size = new Size(135, 42),
                BackColor = Color.FromArgb(220, 38, 38),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnDiscard.FlatAppearance.BorderSize = 0;
            btnDiscard.Click += (_, _) => DiscardSelected();

            btnResume = new Button
            {
                Text = "▶ Reanudar Venta (Enter)",
                Location = new Point(538, 382),
                Size = new Size(206, 42),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnResume.FlatAppearance.BorderSize = 0;
            btnResume.Click += (_, _) => ResumeSelected();

            Controls.AddRange(new Control[] { pnlTop, dgv, btnClose, btnDiscard, btnResume });
            AcceptButton = btnResume;
            CancelButton = btnClose;
        }

        private void LoadSuspended()
        {
            _list = _posService.GetSuspendedSales(_branch);
            var cur = DbConfig.CurrencySymbol;
            dgv.Rows.Clear();
            foreach (var s in _list)
            {
                dgv.Rows.Add(
                    $"#{s.Id}",
                    s.CreatedAt.ToString("dd/MM HH:mm"),
                    s.ReferenceNote,
                    s.CashierName,
                    s.Items.Count,
                    $"{cur} {s.Total:N2}"
                );
            }
            UpdateButtons();
        }

        private PosSuspendedSaleDto? GetSelected()
        {
            if (dgv.SelectedRows.Count == 0) return null;
            int idx = dgv.SelectedRows[0].Index;
            if (idx < 0 || idx >= _list.Count) return null;
            return _list[idx];
        }

        private void UpdateButtons()
        {
            bool has = GetSelected() != null;
            btnResume.Enabled = has;
            btnDiscard.Enabled = has;
        }

        private void ResumeSelected()
        {
            var sel = GetSelected();
            if (sel == null) return;
            _posService.DeleteSuspendedSale(sel.Id);
            ResumedSale = sel;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void DiscardSelected()
        {
            var sel = GetSelected();
            if (sel == null) return;

            using var auth = new AdminAuthorizationDialog(
                requireSuperAdmin: false,
                customTitle: "Descartar Venta en Espera",
                customSubtitle: $"Ticket #{sel.Id} ({sel.ReferenceNote}) — Ingrese credenciales.",
                customUserLabel: "Usuario o Correo:",
                customButtonText: "✔ Descartar");
            if (auth.ShowDialog(this) != DialogResult.OK || auth.AuthorizedAdmin == null)
                return;

            _posService.DeleteSuspendedSale(sel.Id);
            LoadSuspended();
        }
    }
}
