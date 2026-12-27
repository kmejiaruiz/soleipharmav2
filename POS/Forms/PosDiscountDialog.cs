using System;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Database;

namespace SoleipharmaPOS.Forms
{
    public class PosDiscountDialog : Form
    {
        private readonly string? _selectedItemName;
        private readonly decimal _selectedItemGross;
        private readonly decimal _cartGrossTotal;

        private RadioButton rbItem = null!;
        private RadioButton rbGlobal = null!;
        private NumericUpDown nudPercent = null!;
        private Label lblPreview = null!;

        public bool ApplyToAllItems { get; private set; }
        public decimal DiscountPercent { get; private set; }

        public PosDiscountDialog(string? selectedItemName, decimal selectedItemGross, decimal cartGrossTotal)
        {
            _selectedItemName = selectedItemName;
            _selectedItemGross = selectedItemGross;
            _cartGrossTotal = cartGrossTotal;
            InitializeComponent();
            UpdatePreview();
        }

        private void InitializeComponent()
        {
            Text = "Aplicar Descuento — POS";
            ClientSize = new Size(440, 320);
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
                Padding = new Padding(18, 10, 18, 10)
            };
            pnlTop.Controls.Add(new Label
            {
                Text = "Descuento Controlado",
                Location = new Point(18, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.White
            });
            pnlTop.Controls.Add(new Label
            {
                Text = "Requiere autorización de Administrador al confirmar.",
                Location = new Point(18, 36),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(148, 163, 184)
            });

            var lblScope = new Label
            {
                Text = "Aplicar descuento a:",
                Location = new Point(22, 80),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };

            bool hasSelected = !string.IsNullOrWhiteSpace(_selectedItemName);
            rbItem = new RadioButton
            {
                Text = hasSelected ? $"Artículo: {_selectedItemName}" : "Artículo seleccionado (ninguno)",
                Location = new Point(22, 106),
                Size = new Size(396, 24),
                Enabled = hasSelected,
                Checked = hasSelected
            };
            rbGlobal = new RadioButton
            {
                Text = "Toda la venta actual (Descuento global)",
                Location = new Point(22, 134),
                Size = new Size(396, 24),
                Checked = !hasSelected
            };
            rbItem.CheckedChanged += (_, _) => UpdatePreview();
            rbGlobal.CheckedChanged += (_, _) => UpdatePreview();

            var lblPct = new Label
            {
                Text = "Porcentaje de descuento (%):",
                Location = new Point(22, 170),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };

            nudPercent = new NumericUpDown
            {
                Location = new Point(22, 194),
                Size = new Size(150, 32),
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                DecimalPlaces = 2,
                Minimum = 0,
                Maximum = 100,
                Value = 5
            };
            nudPercent.ValueChanged += (_, _) => UpdatePreview();

            lblPreview = new Label
            {
                Location = new Point(186, 194),
                Size = new Size(232, 34),
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Color.FromArgb(240, 253, 244),
                ForeColor = Color.FromArgb(21, 128, 61),
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(0, 0, 10, 0),
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold)
            };

            var btnCancel = new Button
            {
                Text = "Cancelar",
                Location = new Point(22, 254),
                Size = new Size(135, 42),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel
            };
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

            var btnApply = new Button
            {
                Text = "✔ Aplicar Descuento",
                Location = new Point(168, 254),
                Size = new Size(250, 42),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnApply.FlatAppearance.BorderSize = 0;
            btnApply.Click += (_, _) => Confirm();

            Controls.AddRange(new Control[]
            {
                pnlTop, lblScope, rbItem, rbGlobal, lblPct, nudPercent, lblPreview, btnCancel, btnApply
            });
            AcceptButton = btnApply;
            CancelButton = btnCancel;
            Shown += (_, _) =>
            {
                nudPercent.Focus();
                nudPercent.Select(0, nudPercent.Text.Length);
            };
        }

        private void UpdatePreview()
        {
            var cur = DbConfig.CurrencySymbol;
            decimal baseAmt = rbGlobal.Checked ? _cartGrossTotal : _selectedItemGross;
            decimal discAmt = Math.Round(baseAmt * (nudPercent.Value / 100m), 2);
            lblPreview.Text = $"Descuento: -{cur} {discAmt:N2}";
        }

        private void Confirm()
        {
            ApplyToAllItems = rbGlobal.Checked;
            DiscountPercent = nudPercent.Value;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
