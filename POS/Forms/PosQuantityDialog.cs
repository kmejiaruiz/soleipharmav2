using System;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaPOS.Forms
{
    public class PosQuantityDialog : Form
    {
        private readonly Product _product;
        private readonly int _maxAllowed;
        private NumericUpDown nudQty = null!;
        private Label lblLineTotal = null!;

        public int SelectedQuantity { get; private set; } = 1;

        public PosQuantityDialog(Product product, int maxAllowed)
        {
            _product = product;
            _maxAllowed = Math.Max(1, maxAllowed);
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            var cur = DbConfig.CurrencySymbol;

            Text = "Cantidad a Facturar";
            ClientSize = new Size(420, 268);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(18, 12, 18, 12)
            };

            pnlTop.Controls.Add(new Label
            {
                Text = _product.Name,
                Location = new Point(18, 12),
                Size = new Size(384, 24),
                AutoEllipsis = true,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.White
            });

            pnlTop.Controls.Add(new Label
            {
                Text = $"Precio: {cur} {_product.Price:N2}   •   Disponible para agregar: {_maxAllowed} uds.",
                Location = new Point(18, 42),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(148, 163, 184)
            });

            var lblQty = new Label
            {
                Text = "Cantidad a facturar:",
                Location = new Point(22, 96),
                AutoSize = true,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };

            nudQty = new NumericUpDown
            {
                Location = new Point(22, 122),
                Size = new Size(180, 36),
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                Minimum = 1,
                Maximum = _maxAllowed,
                Value = 1,
                TextAlign = HorizontalAlignment.Center
            };
            nudQty.ValueChanged += (_, _) => UpdateLineTotal();

            lblLineTotal = new Label
            {
                Text = $"Importe: {cur} {_product.Price:N2}",
                Location = new Point(216, 122),
                Size = new Size(182, 36),
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Color.FromArgb(240, 253, 244),
                ForeColor = Color.FromArgb(21, 128, 61),
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(0, 0, 10, 0),
                Font = new Font("Segoe UI", 11f, FontStyle.Bold)
            };

            var btnCancel = new Button
            {
                Text = "Cancelar (Esc)",
                Location = new Point(22, 194),
                Size = new Size(135, 44),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel,
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

            var btnAdd = new Button
            {
                Text = "✔ Agregar (Enter)",
                Location = new Point(168, 194),
                Size = new Size(230, 44),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnAdd.FlatAppearance.BorderSize = 0;
            btnAdd.Click += (_, _) => Confirm();

            Controls.AddRange(new Control[] { pnlTop, lblQty, nudQty, lblLineTotal, btnCancel, btnAdd });
            AcceptButton = btnAdd;
            CancelButton = btnCancel;
            Shown += (_, _) =>
            {
                nudQty.Focus();
                nudQty.Select(0, nudQty.Text.Length);
            };
        }

        private void UpdateLineTotal()
        {
            var cur = DbConfig.CurrencySymbol;
            var total = nudQty.Value * _product.Price;
            lblLineTotal.Text = $"Importe: {cur} {total:N2}";
        }

        private void Confirm()
        {
            int qty = (int)nudQty.Value;
            if (qty <= 0 || qty > _maxAllowed)
            {
                MessageBox.Show($"Ingrese una cantidad entre 1 y {_maxAllowed}.",
                    "Cantidad Inválida", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            SelectedQuantity = qty;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
