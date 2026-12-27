using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaPOS.Services;
using SoleipharmaWin.Database;

namespace SoleipharmaPOS.Forms
{
    public class PosSaleSummaryDialog : Form
    {
        private readonly PosOrderSummaryDto _order;
        private readonly List<PosOrderItemDto> _items;

        public PosSaleSummaryDialog(PosOrderSummaryDto order, List<PosOrderItemDto> items)
        {
            _order = order;
            _items = items;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            var cur = DbConfig.CurrencySymbol;

            Text = $"Venta Completada — Factura #{_order.OrderId}";
            ClientSize = new Size(440, 355);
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
                BackColor = Color.FromArgb(16, 185, 129),
                Padding = new Padding(20, 12, 20, 12)
            };
            pnlTop.Controls.Add(new Label
            {
                Text = "✔ VENTA COMPLETADA",
                Location = new Point(20, 12),
                AutoSize = true,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = Color.White
            });
            pnlTop.Controls.Add(new Label
            {
                Text = $"Factura POS #{_order.OrderId}   •   Pago: {_order.PaymentMethod.ToUpper()}",
                Location = new Point(20, 40),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
                ForeColor = Color.FromArgb(236, 253, 245)
            });

            var tlp = new TableLayoutPanel
            {
                Location = new Point(24, 96),
                Size = new Size(392, 162),
                ColumnCount = 2,
                RowCount = 3,
                BackColor = Color.FromArgb(248, 250, 252)
            };
            tlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            tlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            for (int i = 0; i < 3; i++)
                tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33f));
            tlp.Paint += (_, e) =>
            {
                using var pen = new Pen(Color.FromArgb(203, 213, 225));
                e.Graphics.DrawRectangle(pen, 0, 0, tlp.Width - 1, tlp.Height - 1);
            };

            AddRow(tlp, 0, "Monto Facturado:", $"{cur} {_order.Total:N2}", Color.FromArgb(15, 23, 42));
            AddRow(tlp, 1, "Monto Cobrado:", $"{cur} {_order.AmountPaid:N2}", Color.FromArgb(37, 99, 235));
            AddRow(tlp, 2, "Cambio / Vuelto:", $"{cur} {_order.ChangeGiven:N2}", Color.FromArgb(21, 128, 61));

            var btnReprint = new Button
            {
                Text = "🖨 Reimprimir Ticket",
                Location = new Point(24, 282),
                Size = new Size(184, 46),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnReprint.FlatAppearance.BorderSize = 0;
            btnReprint.Click += (_, _) => PosPrintService.PreviewSaleTicket(_order, _items);

            var btnOk = new Button
            {
                Text = "Aceptar (Enter)",
                Location = new Point(220, 282),
                Size = new Size(196, 46),
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                DialogResult = DialogResult.OK,
                Cursor = Cursors.Hand
            };
            btnOk.FlatAppearance.BorderSize = 0;

            Controls.AddRange(new Control[] { pnlTop, tlp, btnReprint, btnOk });
            AcceptButton = btnOk;
            CancelButton = btnOk;
        }

        private static void AddRow(TableLayoutPanel tlp, int row, string caption, string value, Color valColor)
        {
            tlp.Controls.Add(new Label
            {
                Text = caption,
                Dock = DockStyle.Fill,
                Padding = new Padding(14, 0, 0, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105)
            }, 0, row);

            tlp.Controls.Add(new Label
            {
                Text = value,
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 0, 14, 0),
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                ForeColor = valColor
            }, 1, row);
        }
    }
}
