using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SoleipharmaPOS.Services;
using SoleipharmaWin.Database;
using SoleipharmaWin.Forms;
using SoleipharmaWin.Models;

namespace SoleipharmaPOS.Forms
{
    public class PosSalesHistoryDialog : Form
    {
        private readonly string _branch;
        private readonly PosService _posService = new();
        private List<PosOrderSummaryDto> _orders = new();

        private TextBox txtSearch = null!;
        private DateTimePicker dtpFrom = null!;
        private DateTimePicker dtpTo = null!;
        private DataGridView dgv = null!;
        private Button btnReprint = null!;
        private Button btnReturn = null!;

        public long SelectedReturnOrderId { get; private set; }
        public User? ReturnAuthorizedAdmin { get; private set; }
        public List<PosCartItem> ItemsLoadedForReturn { get; private set; } = new();

        public PosSalesHistoryDialog(string branch)
        {
            _branch = branch;
            InitializeComponent();
            LoadOrders();
        }

        private void InitializeComponent()
        {
            Text = $"Facturas y Reimpresión — Sucursal: {_branch}";
            ClientSize = new Size(920, 560);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 64,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(18, 12, 18, 12)
            };
            pnlTop.Controls.Add(new Label
            {
                Text = "Historial de Ventas POS — Reimpresión y Devoluciones",
                Location = new Point(18, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = Color.White
            });
            pnlTop.Controls.Add(new Label
            {
                Text = $"Sucursal: {_branch}",
                Location = new Point(18, 36),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(125, 211, 252)
            });

            var pnlFilter = new Panel
            {
                Location = new Point(16, 76),
                Size = new Size(888, 44)
            };

            txtSearch = new TextBox
            {
                Location = new Point(0, 8),
                Size = new Size(270, 28),
                PlaceholderText = "Buscar por # Factura o cajero..."
            };
            txtSearch.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; LoadOrders(); } };

            var lblF = new Label { Text = "Desde:", Location = new Point(284, 12), AutoSize = true };
            dtpFrom = new DateTimePicker { Location = new Point(332, 8), Width = 125, Format = DateTimePickerFormat.Short, Value = DateTime.Today.AddDays(-7) };

            var lblT = new Label { Text = "Hasta:", Location = new Point(470, 12), AutoSize = true };
            dtpTo = new DateTimePicker { Location = new Point(516, 8), Width = 125, Format = DateTimePickerFormat.Short, Value = DateTime.Today };

            var btnSearch = new Button
            {
                Text = "Buscar",
                Location = new Point(656, 6),
                Size = new Size(105, 32),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSearch.FlatAppearance.BorderSize = 0;
            btnSearch.Click += (_, _) => LoadOrders();

            pnlFilter.Controls.AddRange(new Control[] { txtSearch, lblF, dtpFrom, lblT, dtpTo, btnSearch });

            dgv = new DataGridView
            {
                Location = new Point(16, 128),
                Size = new Size(888, 354),
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeight = 36,
                RowTemplate = { Height = 32 }
            };
            dgv.EnableHeadersVisualStyles = false;
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(30, 41, 59);
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);

            dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colId", HeaderText = "# Factura", FillWeight = 11 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colDate", HeaderText = "Fecha y Hora", FillWeight = 19 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colCashier", HeaderText = "Cajero", FillWeight = 24 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colMethod", HeaderText = "Pago", FillWeight = 12 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colItems", HeaderText = "Líneas", FillWeight = 9, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colTotal", HeaderText = "Total", FillWeight = 14, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colStatus", HeaderText = "Estado", FillWeight = 15, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } });

            dgv.SelectionChanged += (_, _) => UpdateActionButtons();

            var btnClose = new Button
            {
                Text = "Cerrar",
                Location = new Point(16, 498),
                Size = new Size(125, 44),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel
            };
            btnClose.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

            btnReprint = new Button
            {
                Text = "🖨 Reimprimir Ticket",
                Location = new Point(458, 498),
                Size = new Size(190, 44),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnReprint.FlatAppearance.BorderSize = 0;
            btnReprint.Click += (_, _) => ReprintSelected();

            btnReturn = new Button
            {
                Text = "↩ Comprobante de Devolución / Anular",
                Location = new Point(660, 498),
                Size = new Size(244, 44),
                BackColor = Color.FromArgb(217, 119, 6),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnReturn.FlatAppearance.BorderSize = 0;
            btnReturn.Click += (_, _) => StartReturnFlow();

            Controls.AddRange(new Control[] { pnlTop, pnlFilter, dgv, btnClose, btnReprint, btnReturn });
            CancelButton = btnClose;
        }

        private void LoadOrders()
        {
            if (dtpTo.Value.Date < dtpFrom.Value.Date)
            {
                MessageBox.Show("La fecha 'Hasta' debe ser mayor o igual a 'Desde'.", "Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                _orders = _posService.GetBranchOrders(_branch, txtSearch.Text, dtpFrom.Value, dtpTo.Value);
                var cur = DbConfig.CurrencySymbol;
                dgv.Rows.Clear();
                foreach (var o in _orders)
                {
                    int idx = dgv.Rows.Add(
                        $"#{o.OrderId}",
                        o.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                        o.CashierName,
                        o.PaymentMethod.ToUpper(),
                        o.ItemsCount,
                        $"{cur} {o.Total:N2}",
                        o.Status.ToUpper()
                    );
                    var stCell = dgv.Rows[idx].Cells["colStatus"];
                    stCell.Style.Font = new Font("Segoe UI", 8.8f, FontStyle.Bold);
                    stCell.Style.ForeColor = o.Status.Equals("anulada", StringComparison.OrdinalIgnoreCase)
                        ? Color.FromArgb(220, 38, 38)
                        : (o.Status.Equals("devolucion_parcial", StringComparison.OrdinalIgnoreCase)
                            ? Color.FromArgb(217, 119, 6)
                            : Color.FromArgb(21, 128, 61));
                }
                UpdateActionButtons();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar historial de ventas: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private PosOrderSummaryDto? GetSelected()
        {
            if (dgv.SelectedRows.Count == 0) return null;
            int idx = dgv.SelectedRows[0].Index;
            if (idx < 0 || idx >= _orders.Count) return null;
            return _orders[idx];
        }

        private void UpdateActionButtons()
        {
            var sel = GetSelected();
            btnReprint.Enabled = sel != null;
            btnReturn.Enabled = sel != null && !sel.Status.Equals("anulada", StringComparison.OrdinalIgnoreCase);
        }

        private void ReprintSelected()
        {
            var sel = GetSelected();
            if (sel == null) return;
            var (order, items) = _posService.GetOrderDetails(sel.OrderId);
            if (order == null) return;
            PosPrintService.PreviewSaleTicket(order, items);
        }

        private void StartReturnFlow()
        {
            var sel = GetSelected();
            if (sel == null) return;

            using var auth = new AdminAuthorizationDialog(
                requireSuperAdmin: false,
                customTitle: "Comprobante de Devolución",
                customSubtitle: $"Factura #{sel.OrderId} — Ingrese credenciales para autorizar devolución/anulación.",
                customUserLabel: "Usuario o Correo:",
                customButtonText: "✔ Continuar");
            if (auth.ShowDialog(this) != DialogResult.OK || auth.AuthorizedAdmin == null)
                return;

            var (_, items) = _posService.GetOrderDetails(sel.OrderId);
            var availableItems = items.Where(x => x.RemainingQuantity > 0).ToList();
            if (availableItems.Count == 0)
            {
                MessageBox.Show("Esta factura no tiene artículos pendientes por devolver.",
                    "Sin Pendientes", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            List<PosCartItem> toLoad;
            if (availableItems.Count >= 2)
            {
                using var pickDlg = new PosReturnItemsDialog(sel.OrderId, availableItems);
                if (pickDlg.ShowDialog(this) != DialogResult.OK)
                    return;
                toLoad = pickDlg.SelectedItemsToLoad;
            }
            else
            {
                using var pickDlg = new PosReturnItemsDialog(sel.OrderId, availableItems);
                if (pickDlg.ShowDialog(this) != DialogResult.OK)
                    return;
                toLoad = pickDlg.SelectedItemsToLoad;
            }

            SelectedReturnOrderId = sel.OrderId;
            ReturnAuthorizedAdmin = auth.AuthorizedAdmin;
            ItemsLoadedForReturn = toLoad;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
