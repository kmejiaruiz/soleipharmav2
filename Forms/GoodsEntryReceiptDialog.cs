using System;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Forms
{
    public class GoodsEntryReceiptDialog : Form
    {
        public GoodsEntryReceiptDialog(
            long entryId,
            long orderId,
            string invoiceNumber,
            string supplierName,
            string branch,
            DateTime date,
            string receivedByName,
            string authorizedAdminName,
            decimal subtotal,
            decimal tax,
            decimal total,
            long debitNoteId,
            string debitNoteType,
            decimal debitNoteAmount,
            System.Collections.Generic.List<GoodsEntryItemDto> items)
        {
            this.Text = $"Boleta de Entrada #{entryId} - Soleipharma";
            this.Size = new Size(820, 680);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            // Cabecera de la Boleta
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 160,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(25, 15, 25, 10),
                BorderStyle = BorderStyle.FixedSingle
            };

            var lblLogo = new Label
            {
                Text = "💊 SOLEIPHARMA - BOLETA DE ENTRADA DE MERCADERÍA",
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(20, 15),
                AutoSize = true
            };

            var lblNum = new Label
            {
                Text = $"Boleta Nº: #{entryId}   |   Pedido Ref.: #{orderId}",
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(37, 99, 235),
                Location = new Point(22, 45),
                AutoSize = true
            };

            var lblInfo1 = new Label
            {
                Text = $"Proveedor: {supplierName}   |   Factura Física: {invoiceNumber}   |   Sucursal: {branch}",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(22, 75),
                AutoSize = true
            };

            var lblInfo2 = new Label
            {
                Text = $"Fecha: {date:dd/MM/yyyy HH:mm}   |   Recibido Por: {receivedByName}   |   Autorizado Por: {authorizedAdminName}",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(22, 100),
                AutoSize = true
            };

            // Banner de Nota de Débito si existe
            if (debitNoteId > 0)
            {
                var lblDebitNotice = new Label
                {
                    Text = $"⚠️ NOTA DE DÉBITO GENERADA: #{debitNoteId} ({debitNoteType.ToUpper()}) - Total a Favor: C$ {debitNoteAmount:N2}",
                    Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(220, 38, 38),
                    Location = new Point(22, 128),
                    AutoSize = true
                };
                pnlTop.Controls.Add(lblDebitNotice);
            }

            pnlTop.Controls.AddRange(new Control[] { lblLogo, lblNum, lblInfo1, lblInfo2 });

            // Pie con Totales arriba y Botones abajo a la derecha
            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 110,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(20, 10, 20, 10),
                BorderStyle = BorderStyle.FixedSingle
            };

            var lblTotals = new Label
            {
                Text = $"Subtotal: C$ {subtotal:N2}   |   IVA (15%): C$ {tax:N2}   |   TOTAL: C$ {total:N2}",
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.FromArgb(16, 185, 129),
                Location = new Point(22, 14),
                AutoSize = true
            };

            var pnlButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 46,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            var btnClose = new Button
            {
                Text = "Cerrar",
                Size = new Size(115, 38),
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 0, 0)
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += (s, e) => this.Close();
            pnlButtons.Controls.Add(btnClose);

            if (debitNoteId > 0)
            {
                var btnViewDebitNote = new Button
                {
                    Text = "⚠️ Ver Nota Débito",
                    Size = new Size(165, 38),
                    BackColor = Color.FromArgb(220, 38, 38),
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand,
                    Margin = new Padding(8, 0, 0, 0)
                };
                btnViewDebitNote.FlatAppearance.BorderSize = 0;
                btnViewDebitNote.Click += (s, e) =>
                {
                    var svc = new Services.GoodsEntryService();
                    var dn = svc.LoadDebitNote(entryId);
                    if (dn.found)
                    {
                        using var dlg = new DebitNoteDialog(
                            dn.id, entryId, dn.orderId, dn.supplierName, dn.branch,
                            dn.invoiceTotal, dn.systemTotal, dn.type, dn.costDiff, dn.qtyExtra,
                            dn.totalAmount, dn.details, dn.createdBy, dn.date
                        );
                        dlg.ShowDialog();
                    }
                };
                pnlButtons.Controls.Add(btnViewDebitNote);
            }

            var btnPrint = new Button
            {
                Text = "🖨️ Imprimir",
                Size = new Size(135, 38),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 0, 0)
            };
            btnPrint.FlatAppearance.BorderSize = 0;
            btnPrint.Click += (s, e) =>
            {
                var svc = new Services.GoodsEntryService();
                var full = svc.LoadEntryById(entryId);
                decimal invTotal = full.found ? full.invoiceTotal : total;
                Services.ReportPrinter.PreviewGoodsEntry(
                    entryId, orderId, invoiceNumber, supplierName, branch,
                    date, authorizedAdminName, invTotal, total, items
                );
            };
            pnlButtons.Controls.Add(btnPrint);

            pnlBottom.Controls.Add(pnlButtons);
            pnlBottom.Controls.Add(lblTotals);

            // Grilla con Detalle de Productos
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
                RowTemplate = { Height = 32 }
            };

            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 20 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 36 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fact.", FillWeight = 10 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Recib.", FillWeight = 10 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Unit.", FillWeight = 12 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Subtotal", FillWeight = 14 });

            foreach (var item in items)
            {
                dgv.Rows.Add(
                    item.Barcode,
                    item.ProductName,
                    item.QuantityFactured,
                    item.QuantityReceived,
                    $"C$ {item.UnitCost:N2}",
                    $"C$ {item.Subtotal:N2}"
                );
            }

            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20) };
            pnlCenter.Controls.Add(dgv);

            this.Controls.Add(pnlCenter);
            this.Controls.Add(pnlBottom);
            this.Controls.Add(pnlTop);
        }
    }
}
