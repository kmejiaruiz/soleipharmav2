using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.Json;
using System.Windows.Forms;

namespace SoleipharmaWin.Forms
{
    public class DebitNoteDialog : Form
    {
        public DebitNoteDialog(
            long noteId,
            long entryId,
            long orderId,
            string supplierName,
            string branch,
            decimal invoiceTotal,
            decimal systemTotal,
            string type,
            decimal costDiff,
            decimal qtyExtra,
            decimal totalAmount,
            string detailsJson,
            string createdBy,
            DateTime date)
        {
            this.Text = $"Nota de Débito #ND-{noteId:D6} - Soleipharma";
            this.Size = new Size(760, 540);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            string typeDesc = type switch
            {
                "both" => "Costos y Cantidades (Ambos)",
                "quantities" => "Exceso en Cantidades",
                "costs" => "Diferencia de Costos",
                _ => type.ToUpper()
            };

            // 1. Cabecera Roja / Alerta
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 135,
                BackColor = Color.FromArgb(254, 242, 242),
                Padding = new Padding(20, 14, 20, 10),
                BorderStyle = BorderStyle.FixedSingle
            };

            var lblTitle = new Label
            {
                Text = $"⚠️ NOTA DE DÉBITO #{noteId}",
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                ForeColor = Color.FromArgb(185, 28, 28),
                Location = new Point(20, 12),
                AutoSize = true
            };

            var lblRef = new Label
            {
                Text = $"Boleta de Entrada Ref.: #{entryId}   |   Tipo: {typeDesc}",
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(22, 45),
                AutoSize = true
            };

            var lblMeta = new Label
            {
                Text = $"Fecha: {date:dd/MM/yyyy HH:mm}   |   Generada por: {createdBy}",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(22, 72),
                AutoSize = true
            };

            var lblBreakdown = new Label
            {
                Text = $"Dif. Costos: C$ {costDiff:N2}   |   Exceso Cantidades (c/IVA): C$ {qtyExtra:N2}",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(153, 27, 27),
                Location = new Point(22, 98),
                AutoSize = true
            };

            pnlTop.Controls.AddRange(new Control[] { lblTitle, lblRef, lblMeta, lblBreakdown });

            // 2. Pie con Total arriba y Botones abajo a la derecha
            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 105,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(20, 10, 20, 10),
                BorderStyle = BorderStyle.FixedSingle
            };

            var lblTotal = new Label
            {
                Text = $"TOTAL NOTA DE DÉBITO: C$ {totalAmount:N2}",
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = Color.FromArgb(220, 38, 38),
                Location = new Point(20, 12),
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

            var btnPrint = new Button
            {
                Text = "🖨️ Imprimir / Vista Previa",
                Size = new Size(215, 38),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 0, 0)
            };
            btnPrint.FlatAppearance.BorderSize = 0;
            btnPrint.Click += (s, e) => Services.ReportPrinter.PreviewDebitNote(
                noteId, orderId, supplierName, branch, date,
                invoiceTotal, systemTotal, costDiff, qtyExtra, totalAmount, detailsJson
            );
            pnlButtons.Controls.Add(btnPrint);

            pnlBottom.Controls.Add(pnlButtons);
            pnlBottom.Controls.Add(lblTotal);

            // 3. Centro: Detalle de excesos (si hay JSON) o mensaje de diferencia de costos
            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20) };

            if (!string.IsNullOrWhiteSpace(detailsJson))
            {
                var lblDetTitle = new Label
                {
                    Text = "Detalle de Productos con Exceso de Cantidad:",
                    Dock = DockStyle.Top,
                    Height = 25,
                    Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(30, 41, 59)
                };

                var dgv = new DataGridView
                {
                    Dock = DockStyle.Fill,
                    BackgroundColor = Color.White,
                    BorderStyle = BorderStyle.FixedSingle,
                    RowHeadersVisible = false,
                    AllowUserToAddRows = false,
                    ReadOnly = true,
                    SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                    AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                    RowTemplate = { Height = 30 }
                };

                dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 34 });
                dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Pedido", FillWeight = 12 });
                dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Recibido", FillWeight = 12 });
                dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Exceso", FillWeight = 12 });
                dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo Unit.", FillWeight = 15 });
                dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Extra c/IVA", FillWeight = 15 });

                try
                {
                    var rows = JsonSerializer.Deserialize<List<JsonElement>>(detailsJson);
                    if (rows != null)
                    {
                        foreach (var r in rows)
                        {
                            string pName = r.TryGetProperty("product_name", out var pn) ? pn.GetString() ?? "" : "";
                            int ord = r.TryGetProperty("ordered_qty", out var oq) ? oq.GetInt32() : 0;
                            int rec = r.TryGetProperty("received_qty", out var rq) ? rq.GetInt32() : 0;
                            int exc = r.TryGetProperty("excess_qty", out var eq) ? eq.GetInt32() : 0;
                            decimal uCost = r.TryGetProperty("unit_cost", out var uc) ? uc.GetDecimal() : 0;
                            decimal extIva = r.TryGetProperty("extra_cost_iva", out var ec) ? ec.GetDecimal() : 0;

                            dgv.Rows.Add(pName, ord, rec, $"+{exc}", $"C$ {uCost:N2}", $"C$ {extIva:N2}");
                        }
                    }
                }
                catch { }

                pnlCenter.Controls.Add(dgv);
                pnlCenter.Controls.Add(lblDetTitle);
            }
            else
            {
                var lblInfo = new Label
                {
                    Text = $"Esta Nota de Débito fue generada por diferencia de costos entre el total facturado por el proveedor y el cálculo del sistema.\n\nMonto de diferencia: C$ {costDiff:N2}",
                    Dock = DockStyle.Fill,
                    Font = new Font("Segoe UI", 10.5f),
                    ForeColor = Color.FromArgb(71, 85, 105),
                    TextAlign = ContentAlignment.MiddleCenter
                };
                pnlCenter.Controls.Add(lblInfo);
            }

            this.Controls.Add(pnlCenter);
            this.Controls.Add(pnlBottom);
            this.Controls.Add(pnlTop);
        }
    }
}
