using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Forms
{
    public class SelectAppliedOrderDialog : Form
    {
        private readonly ProductOrderService _orderService = new();
        private readonly string _branch;

        private DateTimePicker dtpFrom = null!;
        private DateTimePicker dtpTo = null!;
        private TextBox txtSearch = null!;
        private Button btnSearch = null!;
        private DataGridView dgvOrders = null!;
        private Button btnSelect = null!;
        private Button btnCancel = null!;

        private readonly List<ProductOrderDto> _orders = new();

        public ProductOrderDto? SelectedOrder { get; private set; }

        public SelectAppliedOrderDialog(string branch)
        {
            _branch = branch;
            this.KeyPreview = true;
            InitializeComponent();
            this.KeyDown += SelectAppliedOrderDialog_KeyDown;
            SearchOrders();
        }

        private void InitializeComponent()
        {
            this.Text = "Buscar y Seleccionar Pedido Aplicado";
            this.Size = new Size(880, 560);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f);

            // Panel Superior: Filtros de Fecha y Búsqueda
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 85,
                BackColor = Color.White,
                Padding = new Padding(15, 12, 15, 12)
            };

            var lblFrom = new Label { Text = "Desde:", Location = new Point(15, 12), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            dtpFrom = new DateTimePicker
            {
                Location = new Point(15, 35),
                Width = 135,
                Format = DateTimePickerFormat.Short,
                Value = DateTime.Today.AddDays(-30)
            };

            var lblTo = new Label { Text = "Hasta:", Location = new Point(165, 12), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            dtpTo = new DateTimePicker
            {
                Location = new Point(165, 35),
                Width = 135,
                Format = DateTimePickerFormat.Short,
                Value = DateTime.Today
            };
            dtpTo.ValueChanged += (s, e) =>
            {
                if (dtpTo.Value.Date < dtpFrom.Value.Date)
                    MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };

            var lblSearch = new Label { Text = "Buscar (Proveedor o Nº):", Location = new Point(315, 12), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtSearch = new TextBox
            {
                Location = new Point(315, 35),
                Width = 260,
                Font = new Font("Segoe UI", 9.5f),
                PlaceholderText = "Nombre de proveedor o Nº..."
            };
            txtSearch.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SearchOrders(); } };

            btnSearch = new Button
            {
                Text = "🔍 Buscar (F5)",
                Location = new Point(590, 33),
                Size = new Size(130, 32),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnSearch.FlatAppearance.BorderSize = 0;
            btnSearch.Click += (s, e) => SearchOrders();

            pnlTop.Controls.AddRange(new Control[] { lblFrom, dtpFrom, lblTo, dtpTo, lblSearch, txtSearch, btnSearch });

            // Panel Inferior: Botones de Acción
            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 65,
                BackColor = Color.White,
                Padding = new Padding(15, 12, 15, 12)
            };

            btnCancel = new Button
            {
                Text = "Cancelar (Esc)",
                Location = new Point(15, 15),
                Size = new Size(130, 36),
                BackColor = Color.FromArgb(241, 245, 249),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnCancel.Click += (s, e) => { this.DialogResult = DialogResult.Cancel; this.Close(); };

            btnSelect = new Button
            {
                Text = "✔ Seleccionar y Dar Entrada (F4 / Enter)",
                Location = new Point(515, 15),
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(310, 36),
                Padding = new Padding(14, 0, 14, 0),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnSelect.FlatAppearance.BorderSize = 0;
            btnSelect.Click += (s, e) => ChooseOrder();

            pnlBottom.Controls.AddRange(new Control[] { btnCancel, btnSelect });
            pnlBottom.Resize += (s, e) =>
            {
                btnSelect.Location = new Point(pnlBottom.ClientSize.Width - btnSelect.Width - 15, 15);
            };

            // DataGridView Central
            dgvOrders = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 34 }
            };

            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nº Pedido", Name = "colId", FillWeight = 12 });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Proveedor", Name = "colSupplier", FillWeight = 32 });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha Pedido", Name = "colDate", FillWeight = 20 });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha Aplicado", Name = "colAppliedDate", FillWeight = 20 });
            dgvOrders.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Aplicado Por", Name = "colAdmin", FillWeight = 20 });

            dgvOrders.DoubleClick += (s, e) => ChooseOrder();
            dgvOrders.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    ChooseOrder();
                }
            };

            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(15) };
            pnlCenter.Controls.Add(dgvOrders);

            this.Controls.Add(pnlCenter);
            this.Controls.Add(pnlBottom);
            this.Controls.Add(pnlTop);
        }

        private void SelectAppliedOrderDialog_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F5)
            {
                e.SuppressKeyPress = true;
                SearchOrders();
            }
            else if (e.KeyCode == Keys.F4)
            {
                e.SuppressKeyPress = true;
                ChooseOrder();
            }
            else if (e.KeyCode == Keys.Escape)
            {
                e.SuppressKeyPress = true;
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            }
        }

        private void SearchOrders()
        {
            if (dtpTo.Value.Date < dtpFrom.Value.Date)
            {
                MessageBox.Show("Hasta tiene que ser mayor que Desde.", "Validación de Fechas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                dtpTo.Focus();
                return;
            }

            try
            {
                var orders = _orderService.GetAppliedOrdersByDate(_branch, dtpFrom.Value, dtpTo.Value, txtSearch.Text.Trim());
                _orders.Clear();
                _orders.AddRange(orders);

                dgvOrders.Rows.Clear();
                foreach (var o in _orders)
                {
                    bool inTransit = string.Equals(o.Status, "in_transit", StringComparison.OrdinalIgnoreCase);
                    int idx = dgvOrders.Rows.Add(
                        $"#{o.Id}",
                        inTransit ? $"{o.SupplierName} [EN TRÁNSITO]" : o.SupplierName,
                        o.OrderDate.ToString("dd/MM/yyyy HH:mm"),
                        o.AppliedAt.HasValue ? o.AppliedAt.Value.ToString("dd/MM/yyyy HH:mm") : "Aplicado",
                        o.AppliedByName ?? o.AdminName ?? "Administrador"
                    );
                    if (inTransit)
                    {
                        dgvOrders.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(254, 243, 199);
                        dgvOrders.Rows[idx].Cells["colSupplier"].Style.ForeColor = Color.FromArgb(180, 83, 9);
                        dgvOrders.Rows[idx].Cells["colSupplier"].Style.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                    }
                }

                if (dgvOrders.Rows.Count > 0)
                {
                    dgvOrders.Rows[0].Selected = true;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(Database.DbConfig.FormatError(ex, "Error al buscar pedidos aplicados"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ChooseOrder()
        {
            if (dgvOrders.SelectedRows.Count == 0)
            {
                MessageBox.Show("Por favor seleccione un pedido de la lista.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int idx = dgvOrders.SelectedRows[0].Index;
            if (idx >= 0 && idx < _orders.Count)
            {
                SelectedOrder = _orders[idx];
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
        }
    }
}
