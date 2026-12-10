using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Forms
{
    public class BonusEntryReceiptDialog : Form
    {
        public BonusEntryReceiptDialog(
            long bonusEntryId,
            string referenceNumber,
            string supplierName,
            string branch,
            DateTime date,
            string receivedByName,
            string authorizedAdminName,
            int totalUnits,
            string notes,
            List<GoodsEntryItemDto> items)
        {
            string brand = string.IsNullOrWhiteSpace(AppConfig.Current.BusinessName)
                ? "SOLEIPHARMA"
                : AppConfig.Current.BusinessName.Trim().ToUpperInvariant();

            this.Text = $"Boleta de Bonificación #{bonusEntryId} - {brand}";
            this.Size = new Size(800, 640);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 148,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(25, 15, 25, 10),
                BorderStyle = BorderStyle.FixedSingle
            };

            var lblLogo = new Label
            {
                Text = $"🎁 {brand} — BOLETA DE ENTRADA POR BONIFICACIÓN",
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(49, 46, 129),
                Location = new Point(20, 14),
                AutoSize = true
            };

            var lblNum = new Label
            {
                Text = $"Boleta Nº: #{bonusEntryId}   |   Referencia: {referenceNumber}",
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(79, 70, 229),
                Location = new Point(22, 44),
                AutoSize = true
            };

            var lblInfo1 = new Label
            {
                Text = $"Proveedor: {supplierName}   |   Sucursal: {branch}",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(22, 74),
                AutoSize = true
            };

            var lblInfo2 = new Label
            {
                Text = $"Fecha: {date:dd/MM/yyyy HH:mm}   |   Recibido Por: {receivedByName}   |   Autorizado Por: {authorizedAdminName}",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(22, 98),
                AutoSize = true
            };

            var lblInfo3 = new Label
            {
                Text = $"Notas: {(string.IsNullOrWhiteSpace(notes) ? "Sin observaciones" : notes)}",
                Font = new Font("Segoe UI", 9f, FontStyle.Italic),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(22, 120),
                AutoSize = true
            };

            pnlTop.Controls.AddRange(new Control[] { lblLogo, lblNum, lblInfo1, lblInfo2, lblInfo3 });

            var dgv = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 30 }
            };
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgv.EnableHeadersVisualStyles = false;

            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 18 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 38 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cant. Bonificada", FillWeight = 16 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Lote", FillWeight = 14 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Vence", FillWeight = 14 });

            foreach (var item in items)
            {
                dgv.Rows.Add(
                    item.Barcode,
                    item.ProductName,
                    item.QuantityBonus,
                    item.BatchNumber ?? "—",
                    item.ExpirationDate.HasValue ? item.ExpirationDate.Value.ToString("dd/MM/yyyy") : "—"
                );
            }

            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 104,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(20, 10, 20, 10),
                BorderStyle = BorderStyle.FixedSingle
            };

            var lblTotals = new Label
            {
                Text = $"TOTAL UNIDADES BONIFICADAS: {totalUnits} uds.   (MERCADERÍA SIN COSTO DE FACTURA)",
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Color.FromArgb(16, 185, 129),
                Location = new Point(22, 12),
                AutoSize = true
            };

            var pnlButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 44,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            var btnClose = new Button
            {
                Text = "Cerrar",
                Size = new Size(115, 36),
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 0, 0)
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += (s, e) => this.Close();

            var btnPrint = new Button
            {
                Text = "🖨️ Imprimir / PDF",
                Size = new Size(155, 36),
                BackColor = Color.FromArgb(79, 70, 229),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 0, 0)
            };
            btnPrint.FlatAppearance.BorderSize = 0;
            btnPrint.Click += (s, e) =>
            {
                PdfReportExporter.ShowPreview(
                    dgv,
                    $"Boleta de Bonificación #{bonusEntryId} (Ref: {referenceNumber})",
                    branch,
                    $"Proveedor: {supplierName} | Autorizó: {authorizedAdminName} | Total Bonificado: {totalUnits} uds.");
            };

            pnlButtons.Controls.Add(btnClose);
            pnlButtons.Controls.Add(btnPrint);

            pnlBottom.Controls.Add(pnlButtons);
            pnlBottom.Controls.Add(lblTotals);

            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20) };
            pnlCenter.Controls.Add(dgv);

            this.Controls.Add(pnlCenter);
            this.Controls.Add(pnlBottom);
            this.Controls.Add(pnlTop);
        }
    }
}
