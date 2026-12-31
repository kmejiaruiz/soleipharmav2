using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Text.Json;
using System.Windows.Forms;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public static class ReportPrinter
    {
        public static void PreviewGoodsEntry(
            long entryId,
            long orderId,
            string invoiceNumber,
            string supplierName,
            string branch,
            DateTime entryDate,
            string authorizerName,
            decimal invoiceTotal,
            decimal systemTotal,
            List<GoodsEntryItemDto> items)
        {
            var doc = new PrintDocument();
            doc.DocumentName = $"Boleta_Recepcion_{orderId:D3}";
            doc.DefaultPageSettings.Landscape = true; // Carta Horizontal igual que la web
            doc.DefaultPageSettings.Margins = new Margins(45, 45, 40, 45);

            int itemIndex = 0;

            doc.PrintPage += (s, e) =>
            {
                if (e.Graphics == null) return;
                Graphics g = e.Graphics;
                Rectangle bounds = e.MarginBounds;
                float x = bounds.Left;
                float y = bounds.Top;
                float w = bounds.Width;

                using var fBrand = new Font("Arial", 13f, FontStyle.Bold);
                using var fTitle = new Font("Arial", 15f, FontStyle.Bold);
                using var fSub = new Font("Arial", 10f, FontStyle.Bold);
                using var fDate = new Font("Arial", 8.5f, FontStyle.Regular);
                using var fBold = new Font("Arial", 9f, FontStyle.Bold);
                using var fReg = new Font("Arial", 9f, FontStyle.Regular);
                using var fTblHdr = new Font("Arial", 8.5f, FontStyle.Bold);
                using var fTblRow = new Font("Arial", 8.5f, FontStyle.Regular);
                using var penBlack = new Pen(Color.Black, 1f);

                var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
                var sfRight = new StringFormat { Alignment = StringAlignment.Far };

                // ── Encabezado (FARMACIA SOLEI | BOLETA DE RECEPCIÓN | Fecha impresión) ──
                if (itemIndex == 0)
                {
                    g.DrawString("FARMACIA SOLEI", fBrand, Brushes.Black, x, y);
                    g.DrawString("BOLETA DE RECEPCIÓN", fTitle, Brushes.Black, new RectangleF(x, y, w, 25), sfCenter);
                    g.DrawString("Estado: RECIBIDO", fSub, Brushes.Black, new RectangleF(x, y + 23, w, 18), sfCenter);
                    g.DrawString($"Fecha impresión: {DateTime.Now:dd/MM/yyyy hh:mm:ss tt}", fDate, Brushes.Black, new RectangleF(x, y, w, 20), sfRight);
                    y += 55;

                    // Metadatos en 2 columnas
                    g.DrawString($"Sucursal:          {branch}", fReg, Brushes.Black, x, y);
                    g.DrawString($"Proveedor: {supplierName}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 18;

                    g.DrawString($"Boleta:              {orderId:D3}      Fecha Boleta: {entryDate:dd/MM/yyyy hh:mm:ss tt}", fReg, Brushes.Black, x, y);
                    g.DrawString($"Usuario Autoriza: {authorizerName}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 18;

                    g.DrawString($"Pedido Orig:      #{orderId:D3}", fReg, Brushes.Black, x, y);
                    if (!string.IsNullOrWhiteSpace(invoiceNumber))
                    {
                        g.DrawString($"Factura Ref: {invoiceNumber}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    }
                    y += 28;
                }

                // ── Encabezado de Tabla ──
                float[] colWidths = { w * 0.13f, w * 0.37f, w * 0.10f, w * 0.10f, w * 0.10f, w * 0.10f, w * 0.10f };
                string[] headers = { "Código", "Nombre del Producto", "C. Fact", "C. Scan", "C. Ent", "Costo Unit.", "Total Sistema" };

                g.DrawLine(penBlack, x, y, x + w, y);
                y += 5;

                float cx = x;
                for (int i = 0; i < headers.Length; i++)
                {
                    var rect = new RectangleF(cx, y, colWidths[i] - 4, 18);
                    g.DrawString(headers[i], fTblHdr, Brushes.Black, rect, i >= 2 ? sfRight : new StringFormat());
                    cx += colWidths[i];
                }
                y += 20;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 6;

                // ── Filas de Productos ──
                while (itemIndex < items.Count)
                {
                    if (y + 22 > bounds.Bottom - 110)
                    {
                        e.HasMorePages = true;
                        return;
                    }

                    var it = items[itemIndex];
                    decimal rowSysTotal = it.QuantityReceived * it.UnitCost;
                    string[] vals =
                    {
                        it.Barcode ?? "N/A",
                        it.ProductName ?? "Producto",
                        it.QuantityFactured.ToString("N3"),
                        it.QuantityReceived.ToString("N3"),
                        it.QuantityReceived.ToString("N3"),
                        it.UnitCost.ToString("N2"),
                        rowSysTotal.ToString("N2")
                    };

                    cx = x;
                    for (int i = 0; i < vals.Length; i++)
                    {
                        var rect = new RectangleF(cx, y, colWidths[i] - 4, 18);
                        g.DrawString(vals[i], fTblRow, Brushes.Black, rect, i >= 2 ? sfRight : new StringFormat { Trimming = StringTrimming.EllipsisCharacter });
                        cx += colWidths[i];
                    }

                    y += 20;
                    itemIndex++;
                }

                // Línea final de tabla
                y += 2;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 12;

                // ── Resumen Inferior ──
                g.DrawString($"Total de Líneas:   {items.Count}", fBold, Brushes.Black, x, y);
                g.DrawString($"Total Factura Física        {invoiceTotal:N2}", fBold, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                y += 18;
                g.DrawString($"Total Entrada (Sistema)     {systemTotal:N2}", fBold, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                y += 55;

                // ── Firma Usuario Autoriza ──
                g.DrawLine(penBlack, x, y, x + 260, y);
                y += 5;
                g.DrawString("Usuario Autoriza", fBold, Brushes.Black, x, y);
                y += 16;
                g.DrawString(authorizerName, fReg, Brushes.Black, x, y);

                e.HasMorePages = false;
            };

            ShowPreview(doc, $"Vista Previa - Boleta de Recepción #{orderId:D3}");
        }

        public static void PreviewDebitNote(
            long noteId,
            long orderId,
            string supplierName,
            string branch,
            DateTime noteDate,
            decimal invoiceTotal,
            decimal systemTotal,
            decimal costDiff,
            decimal qtyExtraCost,
            decimal totalAmount,
            string detailsJson)
        {
            var doc = new PrintDocument();
            doc.DocumentName = $"Nota_Debito_ND-{noteId:D6}";
            doc.DefaultPageSettings.Landscape = false; // Carta Vertical igual que la web
            doc.DefaultPageSettings.Margins = new Margins(50, 50, 45, 50);

            doc.PrintPage += (s, e) =>
            {
                if (e.Graphics == null) return;
                Graphics g = e.Graphics;
                Rectangle bounds = e.MarginBounds;
                float x = bounds.Left;
                float y = bounds.Top;
                float w = bounds.Width;

                using var fBrand = new Font("Arial", 14f, FontStyle.Bold);
                using var fTitle = new Font("Arial", 14f, FontStyle.Bold);
                using var fDate = new Font("Arial", 8.5f, FontStyle.Regular);
                using var fBold = new Font("Arial", 9f, FontStyle.Bold);
                using var fReg = new Font("Arial", 9f, FontStyle.Regular);
                using var penBlack = new Pen(Color.Black, 1f);

                var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
                var sfRight = new StringFormat { Alignment = StringAlignment.Far };

                // ── Encabezado ──
                g.DrawString("FARMACIA SOLEI", fBrand, Brushes.Black, x, y);
                g.DrawString("Nota de Débito", fTitle, Brushes.Black, new RectangleF(x, y, w, 25), sfCenter);
                g.DrawString($"Fecha impresión:\n{DateTime.Now:dd/MM/yyyy hh:mm:ss tt}", fDate, Brushes.Black, new RectangleF(x, y, w, 32), sfRight);
                y += 50;

                // ── Metadatos ──
                void DrawMeta(string label, string value, string? rightText = null)
                {
                    g.DrawString(label, fBold, Brushes.Black, x, y);
                    g.DrawString(value, fReg, Brushes.Black, x + 215, y);
                    if (!string.IsNullOrEmpty(rightText))
                        g.DrawString(rightText, fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 18;
                }

                DrawMeta("Autorización Fiscal Facturación:", "N/A");
                DrawMeta("Razón Social:", "Farmacia Solei");
                DrawMeta("RUC:", "N/A");
                DrawMeta("Número:", $"ND-{noteId:D6}", "Código Contable:  N/A");
                DrawMeta("Sucursal:", branch);
                DrawMeta("Proveedor:", supplierName);
                DrawMeta("Fecha de Nota de Débito:", noteDate.ToString("dd/MM/yyyy hh:mm:ss tt"));
                DrawMeta("Número de Pedido Orig:", $"#{orderId}");
                y += 14;

                // ── Tabla ──
                float[] colW = { w * 0.46f, w * 0.18f, w * 0.18f, w * 0.18f };
                string[] hdrs = { "Descripción", "Monto Factura", "Monto Sistema", "Monto N. Débito" };

                g.DrawLine(penBlack, x, y, x + w, y);
                y += 6;
                float cx = x;
                for (int i = 0; i < hdrs.Length; i++)
                {
                    g.DrawString(hdrs[i], fBold, Brushes.Black, new RectangleF(cx, y, colW[i] - 4, 18), i > 0 ? sfRight : new StringFormat());
                    cx += colW[i];
                }
                y += 20;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 8;

                // Costos
                if (costDiff > 0)
                {
                    g.DrawString("Diferencia por Costos (Factura superior a sistema)", fBold, Brushes.Black, x, y);
                    y += 18;
                    g.DrawString("  - Ajuste de costo factura física vs sistema", fReg, Brushes.Black, new RectangleF(x, y, colW[0] - 4, 18));
                    g.DrawString(invoiceTotal.ToString("N2"), fReg, Brushes.Black, new RectangleF(x + colW[0], y, colW[1] - 4, 18), sfRight);
                    g.DrawString(systemTotal.ToString("N2"), fReg, Brushes.Black, new RectangleF(x + colW[0] + colW[1], y, colW[2] - 4, 18), sfRight);
                    g.DrawString(costDiff.ToString("N2"), fReg, Brushes.Black, new RectangleF(x + colW[0] + colW[1] + colW[2], y, colW[3] - 4, 18), sfRight);
                    y += 22;
                }

                // Cantidades
                bool drewDetails = false;
                if (!string.IsNullOrWhiteSpace(detailsJson))
                {
                    try
                    {
                        var rows = JsonSerializer.Deserialize<List<JsonElement>>(detailsJson);
                        if (rows != null && rows.Count > 0)
                        {
                            drewDetails = true;
                            g.DrawString("Diferencia por Cantidades (Excesos recibidos)", fBold, Brushes.Black, x, y);
                            y += 18;
                            foreach (var r in rows)
                            {
                                string pName = r.TryGetProperty("product_name", out var pn) ? pn.GetString() ?? "Producto" : "Producto";
                                int exc = r.TryGetProperty("excess_qty", out var eq) ? eq.GetInt32() : 1;
                                decimal ext = r.TryGetProperty("extra_cost_iva", out var ec) ? ec.GetDecimal() : 0;

                                g.DrawString($"  - {pName} (Exc: {exc})", fReg, Brushes.Black, new RectangleF(x, y, colW[0] - 4, 18));
                                g.DrawString("-", fReg, Brushes.Black, new RectangleF(x + colW[0], y, colW[1] - 4, 18), sfRight);
                                g.DrawString("-", fReg, Brushes.Black, new RectangleF(x + colW[0] + colW[1], y, colW[2] - 4, 18), sfRight);
                                g.DrawString(ext.ToString("N2"), fReg, Brushes.Black, new RectangleF(x + colW[0] + colW[1] + colW[2], y, colW[3] - 4, 18), sfRight);
                                y += 18;
                            }
                            y += 6;
                        }
                    }
                    catch { }
                }

                if (!drewDetails && qtyExtraCost > 0)
                {
                    g.DrawString("Diferencia por Cantidades (Excesos recibidos)", fBold, Brushes.Black, x, y);
                    y += 18;
                    g.DrawString("  - Exceso de unidades recibidas sobre el pedido", fReg, Brushes.Black, new RectangleF(x, y, colW[0] - 4, 18));
                    g.DrawString("-", fReg, Brushes.Black, new RectangleF(x + colW[0], y, colW[1] - 4, 18), sfRight);
                    g.DrawString("-", fReg, Brushes.Black, new RectangleF(x + colW[0] + colW[1], y, colW[2] - 4, 18), sfRight);
                    g.DrawString(qtyExtraCost.ToString("N2"), fReg, Brushes.Black, new RectangleF(x + colW[0] + colW[1] + colW[2], y, colW[3] - 4, 18), sfRight);
                    y += 22;
                }

                // ── Total con doble línea inferior ──
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 6;
                g.DrawString("Total:", fBold, Brushes.Black, new RectangleF(x, y, colW[0] + colW[1] + colW[2] - 12, 18), sfRight);
                g.DrawString(totalAmount.ToString("N2"), fBold, Brushes.Black, new RectangleF(x + colW[0] + colW[1] + colW[2], y, colW[3] - 4, 18), sfRight);
                y += 20;
                g.DrawLine(penBlack, x, y, x + w, y);
                g.DrawLine(penBlack, x, y + 3, x + w, y + 3);
                y += 70;

                // ── Dos Firmas ──
                float sigW = w * 0.42f;
                g.DrawLine(penBlack, x, y, x + sigW, y);
                g.DrawLine(penBlack, x + w - sigW, y, x + w, y);
                y += 6;
                g.DrawString("Firma y sello del responsable de la tienda", fBold, Brushes.Black, new RectangleF(x, y, sigW, 20), sfCenter);
                g.DrawString("Firma y sello del proveedor", fBold, Brushes.Black, new RectangleF(x + w - sigW, y, sigW, 20), sfCenter);

                e.HasMorePages = false;
            };

            ShowPreview(doc, $"Vista Previa - Nota de Débito ND-{noteId:D6}");
        }

        private static void ShowPreview(PrintDocument doc, string title)
        {
            using var preview = new PrintPreviewDialog
            {
                Document = doc,
                Text = title,
                Width = 1050,
                Height = 760,
                StartPosition = FormStartPosition.CenterParent,
                ShowIcon = false
            };
            preview.PrintPreviewControl.Zoom = 0.85;
            preview.ShowDialog();
        }

        // ═══════════════════════════════════════════════════════════════════════
        // REPORTES DE TRASLADOS ENTRE SUCURSALES (ESTILO CRYSTAL REPORTS WEB)
        // ═══════════════════════════════════════════════════════════════════════

        public static void PreviewBranchTransfer(BranchTransferDto transfer)
        {
            var doc = new PrintDocument();
            doc.DocumentName = $"Boleta_Traslado_BT-{transfer.Id:D4}";
            doc.DefaultPageSettings.Landscape = true; // Carta Horizontal
            doc.DefaultPageSettings.Margins = new Margins(40, 40, 38, 40);

            int itemIndex = 0;
            bool isReceived = transfer.Status.Equals("recibido", StringComparison.OrdinalIgnoreCase);

            doc.PrintPage += (s, e) =>
            {
                if (e.Graphics == null) return;
                Graphics g = e.Graphics;
                Rectangle bounds = e.MarginBounds;
                float x = bounds.Left;
                float y = bounds.Top;
                float w = bounds.Width;

                using var fBrand = new Font("Arial", 13f, FontStyle.Bold);
                using var fSubBrand = new Font("Arial", 8.5f, FontStyle.Regular);
                using var fTitle = new Font("Arial", 14.5f, FontStyle.Bold);
                using var fSubTitle = new Font("Arial", 10f, FontStyle.Bold);
                using var fSmall = new Font("Arial", 8.5f, FontStyle.Regular);
                using var fBold = new Font("Arial", 9f, FontStyle.Bold);
                using var fReg = new Font("Arial", 9f, FontStyle.Regular);
                using var fTbl = new Font("Arial", 8.2f, FontStyle.Regular);
                using var fTblB = new Font("Arial", 8.2f, FontStyle.Bold);
                using var penBlack = new Pen(Color.Black, 1f);
                using var brushGray = new SolidBrush(Color.FromArgb(245, 247, 250));
                using var brushRed = new SolidBrush(Color.FromArgb(192, 0, 0));
                using var brushGreen = new SolidBrush(Color.FromArgb(0, 117, 0));

                var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
                var sfRight = new StringFormat { Alignment = StringAlignment.Far };
                var sfLeft = new StringFormat { Alignment = StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter };

                if (itemIndex == 0)
                {
                    // Encabezado Crystal Reports
                    g.DrawString("FARMACIA SOLEI", fBrand, Brushes.Black, x, y);
                    g.DrawString("Sistema de Inventarios — Traslado entre Sucursales", fSubBrand, Brushes.DimGray, x, y + 21);

                    g.DrawString("BOLETA DE TRASLADO DE INVENTARIO", fTitle, Brushes.Black, new RectangleF(x, y, w, 24), sfCenter);
                    g.DrawString($"N° BT-{transfer.Id:D4}   ·   Estado: {transfer.Status.ToUpper()}", fSubTitle, Brushes.Black, new RectangleF(x, y + 24, w, 18), sfCenter);

                    g.DrawString("Hora de Impresión:", fTblB, Brushes.Black, new RectangleF(x, y, w, 15), sfRight);
                    g.DrawString(DateTime.Now.ToString("dd/MM/yyyy hh:mm:ss tt"), fTblB, brushRed, new RectangleF(x, y + 15, w, 16), sfRight);
                    y += 52;

                    // Metadatos
                    g.DrawString($"Sucursal Origen:   {transfer.FromBranch}", fReg, Brushes.Black, x, y);
                    g.DrawString($"Sucursal Destino:  {transfer.ToBranch}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 18;

                    g.DrawString($"Fecha Emisión:     {transfer.CreatedAt:dd/MM/yyyy hh:mm:ss tt}", fReg, Brushes.Black, x, y);
                    g.DrawString($"Emitido por:  {transfer.CreatedByName}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 18;

                    if (isReceived)
                    {
                        string recDate = transfer.ReceivedAt.HasValue ? transfer.ReceivedAt.Value.ToString("dd/MM/yyyy hh:mm:ss tt") : "—";
                        g.DrawString($"Fecha Recepción:  {recDate}", fReg, Brushes.Black, x, y);
                        g.DrawString($"Recibido por:  {transfer.ReceivedByName ?? "—"}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                        y += 18;
                    }

                    if (!string.IsNullOrWhiteSpace(transfer.Notes))
                    {
                        g.DrawString($"Observaciones:     {transfer.Notes}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfLeft);
                        y += 18;
                    }
                    y += 10;
                }

                // Columnas dinámicas según estado
                float[] colW = isReceived
                    ? new[] { w * 0.04f, w * 0.13f, w * 0.27f, w * 0.09f, w * 0.08f, w * 0.10f, w * 0.08f, w * 0.10f, w * 0.06f, w * 0.05f }
                    : new[] { w * 0.05f, w * 0.17f, w * 0.44f, w * 0.11f, w * 0.11f, w * 0.12f };

                string[] hdrs = isReceived
                    ? new[] { "#", "SKU / Código", "Descripción del Producto", "Costo Unit.", "Uds. Env.", "Val. Env.", "Uds. Rec.", "Val. Rec.", "Dif. C$", "Dif." }
                    : new[] { "#", "SKU / Código", "Descripción del Producto", "Costo Unit.", "Uds. Env.", "Val. Enviado" };

                g.DrawLine(penBlack, x, y, x + w, y);
                y += 5;
                float cx = x;
                for (int i = 0; i < hdrs.Length; i++)
                {
                    var fmt = (i == 0 || i == 4 || i == 6 || i == 9) ? sfCenter : (i >= 3 ? sfRight : sfLeft);
                    g.DrawString(hdrs[i], fTblB, Brushes.Black, new RectangleF(cx, y, colW[i] - 3, 18), fmt);
                    cx += colW[i];
                }
                y += 19;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 4;

                int totalSentQty = 0, totalRecvQty = 0;
                decimal totalSentVal = 0, totalRecvVal = 0;

                while (itemIndex < transfer.Items.Count)
                {
                    if (y + 20 > bounds.Bottom - 135)
                    {
                        e.HasMorePages = true;
                        return;
                    }

                    var it = transfer.Items[itemIndex];
                    int sent = it.QuantitySent;
                    int recv = isReceived ? (it.QuantityReceived ?? sent) : 0;
                    decimal sentVal = it.UnitCost * sent;
                    decimal recvVal = isReceived ? (it.UnitCost * recv) : 0;
                    int diffQty = isReceived ? (recv - sent) : 0;
                    decimal diffVal = isReceived ? (diffQty * it.UnitCost) : 0;

                    totalSentQty += sent;
                    totalSentVal += sentVal;
                    if (isReceived)
                    {
                        totalRecvQty += recv;
                        totalRecvVal += recvVal;
                    }

                    if (itemIndex % 2 == 1)
                        g.FillRectangle(brushGray, x, y - 1, w, 19);

                    cx = x;
                    g.DrawString((itemIndex + 1).ToString(), fTbl, Brushes.Black, new RectangleF(cx, y, colW[0] - 2, 17), sfCenter); cx += colW[0];
                    g.DrawString(string.IsNullOrEmpty(it.Barcode) ? "—" : it.Barcode, fTbl, Brushes.Black, new RectangleF(cx, y, colW[1] - 3, 17), sfLeft); cx += colW[1];
                    g.DrawString(it.ProductName, fTblB, Brushes.Black, new RectangleF(cx, y, colW[2] - 3, 17), sfLeft); cx += colW[2];
                    g.DrawString(it.UnitCost > 0 ? it.UnitCost.ToString("N2") : "—", fTbl, Brushes.Black, new RectangleF(cx, y, colW[3] - 3, 17), sfRight); cx += colW[3];
                    g.DrawString(sent.ToString("N0"), fTblB, Brushes.Black, new RectangleF(cx, y, colW[4] - 2, 17), sfCenter); cx += colW[4];
                    g.DrawString(it.UnitCost > 0 ? sentVal.ToString("N2") : "—", fTbl, Brushes.Black, new RectangleF(cx, y, colW[5] - 3, 17), sfRight); cx += colW[5];

                    if (isReceived)
                    {
                        g.DrawString(recv.ToString("N0"), fTblB, Brushes.Black, new RectangleF(cx, y, colW[6] - 2, 17), sfCenter); cx += colW[6];
                        g.DrawString(it.UnitCost > 0 ? recvVal.ToString("N2") : "—", fTbl, Brushes.Black, new RectangleF(cx, y, colW[7] - 3, 17), sfRight); cx += colW[7];
                        var diffBrush = diffQty < 0 ? brushRed : (diffQty == 0 ? brushGreen : Brushes.Black);
                        string diffValStr = it.UnitCost > 0 ? (diffVal < 0 ? $"-{Math.Abs(diffVal):N2}" : diffVal.ToString("N2")) : "—";
                        g.DrawString(diffValStr, fTblB, diffBrush, new RectangleF(cx, y, colW[8] - 3, 17), sfRight); cx += colW[8];
                        string diffStr = diffQty == 0 ? "✓" : (diffQty > 0 ? $"+{diffQty}" : diffQty.ToString());
                        g.DrawString(diffStr, fTblB, diffBrush, new RectangleF(cx, y, colW[9] - 2, 17), sfCenter);
                    }

                    y += 19;
                    itemIndex++;
                }

                // Fila TOTALES
                y += 3;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 5;

                cx = x + colW[0] + colW[1];
                g.DrawString("TOTALES:", fTblB, Brushes.Black, new RectangleF(cx, y, colW[2] + colW[3] - 4, 18), sfRight);
                cx = x + colW[0] + colW[1] + colW[2] + colW[3];
                g.DrawString(totalSentQty.ToString("N0"), fTblB, Brushes.Black, new RectangleF(cx, y, colW[4] - 2, 18), sfCenter); cx += colW[4];
                g.DrawString($"C$ {totalSentVal:N2}", fTblB, Brushes.Black, new RectangleF(cx, y, colW[5] - 3, 18), sfRight); cx += colW[5];

                if (isReceived)
                {
                    g.DrawString(totalRecvQty.ToString("N0"), fTblB, Brushes.Black, new RectangleF(cx, y, colW[6] - 2, 18), sfCenter); cx += colW[6];
                    g.DrawString($"C$ {totalRecvVal:N2}", fTblB, Brushes.Black, new RectangleF(cx, y, colW[7] - 3, 18), sfRight); cx += colW[7];
                    decimal netValDiff = totalRecvVal - totalSentVal;
                    int netQtyDiff = totalRecvQty - totalSentQty;
                    var netBrush = netQtyDiff < 0 ? brushRed : brushGreen;
                    g.DrawString(netValDiff < 0 ? $"-C$ {Math.Abs(netValDiff):N2}" : $"C$ {netValDiff:N2}", fTblB, netBrush, new RectangleF(cx, y, colW[8] - 3, 18), sfRight); cx += colW[8];
                    g.DrawString(netQtyDiff == 0 ? "✓" : netQtyDiff.ToString(), fTblB, netBrush, new RectangleF(cx, y, colW[9] - 2, 18), sfCenter);
                }

                y += 28;

                // Resumen inferior
                g.DrawString($"Total de Líneas:  {transfer.Items.Count}", fBold, Brushes.Black, x, y);
                g.DrawString($"Valor Total Enviado:   C$ {totalSentVal:N2}", fBold, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                y += 17;
                g.DrawString($"Total Unidades Enviadas:  {totalSentQty:N0}", fBold, Brushes.Black, x, y);
                if (isReceived)
                {
                    g.DrawString($"Valor Total Recibido:  C$ {totalRecvVal:N2}", fBold, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 17;
                    g.DrawString($"Total Unidades Recibidas: {totalRecvQty:N0}", fBold, Brushes.Black, x, y);
                    if (totalSentQty - totalRecvQty > 0)
                    {
                        g.DrawString($"Diferencia de Costo (Faltante):  -C$ {Math.Abs(totalSentVal - totalRecvVal):N2}", fBold, brushRed, new RectangleF(x, y, w, 18), sfRight);
                    }
                    else
                    {
                        g.DrawString("Entrega Completa (Sin Faltantes):  C$ 0.00", fBold, brushGreen, new RectangleF(x, y, w, 18), sfRight);
                    }
                }

                y += 50;

                // Dos Firmas
                float sigW = w * 0.36f;
                float leftSigX = x + 30;
                float rightSigX = x + w - sigW - 30;
                g.DrawLine(penBlack, leftSigX, y, leftSigX + sigW, y);
                g.DrawLine(penBlack, rightSigX, y, rightSigX + sigW, y);
                y += 5;

                g.DrawString($"Entregado Por (Origen)\n{transfer.CreatedByName}\n{transfer.FromBranch}", fSmall, Brushes.Black, new RectangleF(leftSigX, y, sigW, 45), sfCenter);
                g.DrawString($"Recibido Por (Destino)\n{transfer.ReceivedByName ?? "Firma y Sello de Recepción"}\n{transfer.ToBranch}", fSmall, Brushes.Black, new RectangleF(rightSigX, y, sigW, 45), sfCenter);

                e.HasMorePages = false;
            };

            ShowPreview(doc, $"Vista Previa - Boleta de Traslado #BT-{transfer.Id:D4}");
        }

        public static void PreviewBranchTransferShortage(BranchTransferDto transfer)
        {
            var shortageItems = transfer.Items.FindAll(i => i.QuantityReceived.HasValue && i.QuantityReceived.Value < i.QuantitySent);
            if (shortageItems.Count == 0)
            {
                MessageBox.Show("Este traslado no tiene faltantes registrados.", "Sin Faltantes", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var doc = new PrintDocument();
            doc.DocumentName = $"Acta_Faltantes_AF-{transfer.Id:D4}";
            doc.DefaultPageSettings.Landscape = false; // Carta Vertical
            doc.DefaultPageSettings.Margins = new Margins(45, 45, 40, 45);

            doc.PrintPage += (s, e) =>
            {
                if (e.Graphics == null) return;
                Graphics g = e.Graphics;
                Rectangle bounds = e.MarginBounds;
                float x = bounds.Left;
                float y = bounds.Top;
                float w = bounds.Width;

                using var fBrand = new Font("Arial", 13.5f, FontStyle.Bold);
                using var fSubBrand = new Font("Arial", 8.5f, FontStyle.Regular);
                using var fTitle = new Font("Arial", 13f, FontStyle.Bold);
                using var fSub = new Font("Arial", 9.5f, FontStyle.Bold);
                using var fBold = new Font("Arial", 8.8f, FontStyle.Bold);
                using var fReg = new Font("Arial", 8.8f, FontStyle.Regular);
                using var fSmall = new Font("Arial", 8f, FontStyle.Italic);
                using var penBlack = new Pen(Color.Black, 1.2f);
                using var penRed = new Pen(Color.FromArgb(192, 0, 0), 1.5f);
                using var brushRed = new SolidBrush(Color.FromArgb(192, 0, 0));
                using var brushBgRed = new SolidBrush(Color.FromArgb(255, 242, 242));
                using var brushHdr = new SolidBrush(Color.FromArgb(240, 240, 240));

                var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
                var sfRight = new StringFormat { Alignment = StringAlignment.Far };
                var sfLeft = new StringFormat { Alignment = StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter };

                // Encabezado
                g.DrawString("FARMACIA SOLEI", fBrand, Brushes.Black, x, y);
                g.DrawString("Auditoría y Control de Inventarios", fSubBrand, Brushes.DimGray, x, y + 21);

                g.DrawString("ACTA DE FALTANTES EN TRASLADO", fTitle, brushRed, new RectangleF(x, y, w, 22), sfCenter);
                g.DrawString($"COMPROBANTE N° AF-{transfer.Id:D4}", fSub, Brushes.Black, new RectangleF(x, y + 22, w, 18), sfCenter);

                g.DrawString($"Fecha de Emisión:\n{DateTime.Now:dd/MM/yyyy hh:mm:ss tt}", fSubBrand, Brushes.DimGray, new RectangleF(x, y, w, 30), sfRight);
                y += 50;

                // Caja de Alerta
                var alertRect = new RectangleF(x, y, w, 38);
                g.FillRectangle(brushBgRed, alertRect);
                g.DrawRectangle(penRed, x, y, w, 38);
                g.DrawString("AVISO OFICIAL DE DISCREPANCIA: Este documento certifica formalmente los artículos y unidades físicas que no fueron entregados o hicieron falta al recibir el traslado entre sucursales.",
                    fReg, brushRed, new RectangleF(x + 8, y + 5, w - 16, 30));
                y += 48;

                // Metadatos
                g.DrawString($"Sucursal Origen: {transfer.FromBranch}", fReg, Brushes.Black, x, y);
                g.DrawString($"Sucursal Destino: {transfer.ToBranch}", fReg, Brushes.Black, x + w * 0.5f, y);
                y += 17;
                g.DrawString($"N° Boleta: #BT-{transfer.Id:D4}", fReg, Brushes.Black, x, y);
                g.DrawString($"Fecha Recepción: {(transfer.ReceivedAt.HasValue ? transfer.ReceivedAt.Value.ToString("dd/MM/yyyy hh:mm tt") : "—")}", fReg, Brushes.Black, x + w * 0.5f, y);
                y += 17;
                g.DrawString($"Despachado por: {transfer.CreatedByName}", fReg, Brushes.Black, x, y);
                g.DrawString($"Recibido por: {transfer.ReceivedByName ?? "—"}", fReg, Brushes.Black, x + w * 0.5f, y);
                y += 26;

                // Tabla de faltantes
                float[] colW = { w * 0.05f, w * 0.15f, w * 0.30f, w * 0.11f, w * 0.09f, w * 0.09f, w * 0.10f, w * 0.11f };
                string[] hdrs = { "#", "SKU / Código", "Descripción", "Costo Unit.", "Env.", "Rec.", "Faltante", "Pérdida" };

                g.FillRectangle(brushHdr, x, y, w, 24);
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 5;
                float cx = x;
                for (int i = 0; i < hdrs.Length; i++)
                {
                    var fmt = (i == 0 || i == 4 || i == 5 || i == 6) ? sfCenter : (i == 3 || i == 7 ? sfRight : sfLeft);
                    g.DrawString(hdrs[i], fBold, i >= 6 ? brushRed : Brushes.Black, new RectangleF(cx, y, colW[i] - 3, 18), fmt);
                    cx += colW[i];
                }
                y += 19;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 5;

                int totalMissingQty = 0;
                decimal totalMissingVal = 0;
                for (int i = 0; i < shortageItems.Count; i++)
                {
                    var it = shortageItems[i];
                    int recv = it.QuantityReceived ?? 0;
                    int diff = it.QuantitySent - recv;
                    decimal loss = diff * it.UnitCost;
                    totalMissingQty += diff;
                    totalMissingVal += loss;

                    cx = x;
                    g.DrawString((i + 1).ToString(), fReg, Brushes.Black, new RectangleF(cx, y, colW[0] - 2, 18), sfCenter); cx += colW[0];
                    g.DrawString(string.IsNullOrEmpty(it.Barcode) ? "—" : it.Barcode, fReg, Brushes.Black, new RectangleF(cx, y, colW[1] - 3, 18), sfLeft); cx += colW[1];
                    g.DrawString(it.ProductName, fBold, Brushes.Black, new RectangleF(cx, y, colW[2] - 3, 18), sfLeft); cx += colW[2];
                    g.DrawString(it.UnitCost > 0 ? $"C$ {it.UnitCost:N2}" : "—", fReg, Brushes.Black, new RectangleF(cx, y, colW[3] - 3, 18), sfRight); cx += colW[3];
                    g.DrawString(it.QuantitySent.ToString(), fReg, Brushes.Black, new RectangleF(cx, y, colW[4] - 2, 18), sfCenter); cx += colW[4];
                    g.DrawString(recv.ToString(), fReg, Brushes.Black, new RectangleF(cx, y, colW[5] - 2, 18), sfCenter); cx += colW[5];
                    g.DrawString($"-{diff}", fBold, brushRed, new RectangleF(cx, y, colW[6] - 2, 18), sfCenter); cx += colW[6];
                    g.DrawString($"-C$ {loss:N2}", fBold, brushRed, new RectangleF(cx, y, colW[7] - 3, 18), sfRight);
                    y += 20;
                }

                g.DrawLine(penBlack, x, y, x + w, y);
                y += 14;

                // Caja resumen financiero
                g.DrawRectangle(penBlack, x, y, w, 46);
                g.DrawString($"Artículos con Discrepancia: {shortageItems.Count} producto(s)\nTotal Unidades Faltantes: {totalMissingQty} unidades",
                    fBold, Brushes.Black, x + 10, y + 7);
                g.DrawString($"VALOR TOTAL DEL FALTANTE:\n-C$ {totalMissingVal:N2}",
                    fTitle, brushRed, new RectangleF(x, y + 4, w - 10, 40), sfRight);
                y += 62;

                // Declaración legal
                g.DrawString($"Hacemos constar que al momento de la apertura y verificación física del paquete correspondiente al traslado #BT-{transfer.Id:D4}, se constató la ausencia de las unidades especificadas. Estas unidades NO ingresaron al inventario de la sucursal receptora.",
                    fSmall, Brushes.DimGray, new RectangleF(x, y, w, 42));
                y += 80;

                // Firma
                g.DrawLine(penBlack, x, y, x + 220, y);
                y += 5;
                g.DrawString($"Usuario Recibe\n{transfer.ReceivedByName ?? "—"}", fBold, Brushes.Black, new RectangleF(x, y, 220, 36), sfCenter);

                e.HasMorePages = false;
            };

            ShowPreview(doc, $"Vista Previa - Acta de Faltantes #AF-{transfer.Id:D4}");
        }

        public static void PreviewThermalCorteX(CashSessionDto session, string requestedBy)
        {
            var doc = new PrintDocument();
            doc.DocumentName = $"Corte_X_CS-{session.Id:D4}";
            doc.DefaultPageSettings.PaperSize = new PaperSize("Rollo Termico 80mm", 315, 580);
            doc.DefaultPageSettings.Margins = new Margins(10, 10, 12, 12);

            doc.PrintPage += (s, e) =>
            {
                if (e.Graphics == null) return;
                Graphics g = e.Graphics;
                float x = e.MarginBounds.Left;
                float y = e.MarginBounds.Top;
                float w = e.MarginBounds.Width;

                using var fTitle = new Font("Courier New", 11f, FontStyle.Bold);
                using var fSub = new Font("Courier New", 8f, FontStyle.Bold);
                using var fBold = new Font("Courier New", 8f, FontStyle.Bold);
                using var fReg = new Font("Courier New", 8f, FontStyle.Regular);
                using var fSmall = new Font("Courier New", 7f, FontStyle.Regular);
                using var fBig = new Font("Courier New", 9.5f, FontStyle.Bold);
                using var penDash = new Pen(Color.Black, 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
                using var penSolid = new Pen(Color.Black, 1.5f);

                var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
                var sfRight = new StringFormat { Alignment = StringAlignment.Far };
                var sfLeft = new StringFormat { Alignment = StringAlignment.Near };

                void DrawRow(string left, string right, Font? font = null, Brush? brush = null)
                {
                    var f = font ?? fReg;
                    var b = brush ?? Brushes.Black;
                    g.DrawString(left, f, b, new RectangleF(x, y, w * 0.56f, 16), sfLeft);
                    g.DrawString(right, f, b, new RectangleF(x + w * 0.54f, y, w * 0.46f, 16), sfRight);
                    y += 15;
                }

                void DrawDash()
                {
                    y += 3;
                    g.DrawLine(penDash, x, y, x + w, y);
                    y += 5;
                }

                var biz = string.IsNullOrWhiteSpace(SoleipharmaWin.Database.AppConfig.Current.BusinessName)
                    ? "SOLEIPHARMA"
                    : SoleipharmaWin.Database.AppConfig.Current.BusinessName.Trim().ToUpper();
                g.DrawString(biz, fTitle, Brushes.Black, new RectangleF(x, y, w, 18), sfCenter);
                y += 18;
                g.DrawString("CORTE X — PARCIAL EN VIVO", fSub, Brushes.Black, new RectangleF(x, y, w, 14), sfCenter);
                y += 14;
                if (!string.IsNullOrWhiteSpace(session.Branch))
                {
                    g.DrawString(session.Branch.ToUpper(), fBold, Brushes.Black, new RectangleF(x, y, w, 14), sfCenter);
                    y += 14;
                }

                DrawDash();
                DrawRow("Sesión #:", $"#CS-{session.Id:D4}", fBold);
                DrawRow("Estado Caja:", session.Status.Equals("por_cerrar", StringComparison.OrdinalIgnoreCase) ? "POR CERRAR" : "ABIERTA", fBold);
                DrawRow("Apertura:", session.OpenedAt.ToString("dd/MM/yyyy HH:mm"));
                DrawRow("Consulta:", DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
                DrawRow("Cajero:", string.IsNullOrWhiteSpace(session.OpenedByUsername) ? "—" : session.OpenedByUsername, fBold);
                DrawRow("Consultado Por:", string.IsNullOrWhiteSpace(requestedBy) ? "—" : requestedBy);

                DrawDash();
                g.DrawString("--- MOVIMIENTOS AL MOMENTO ---", fBold, Brushes.Black, new RectangleF(x, y, w, 15), sfCenter);
                y += 16;

                DrawRow("Facturas Emitidas:", session.OrdersCount.ToString(), fBold);
                DrawRow("Monto Inicial (+):", $"C$ {session.OpeningAmount:N2}");
                DrawRow("Ventas Efectivo (+):", $"C$ {session.CashSales:N2}");
                DrawRow("Ventas Tarjeta:", $"C$ {session.CardSales:N2}");
                DrawRow("Ventas Transf.:", $"C$ {session.TransferSales:N2}");
                DrawRow("Total Bruto Ventas:", $"C$ {session.GrossSales:N2}", fBold);
                if (session.TotalReturns > 0)
                    DrawRow("Devoluciones (-):", $"-C$ {session.TotalReturns:N2}", fBold, Brushes.DarkRed);
                if (session.TotalWithdrawals > 0)
                    DrawRow("Retiros Previos (-):", $"-C$ {session.TotalWithdrawals:N2}");

                y += 3;
                g.DrawLine(penSolid, x, y, x + w, y);
                y += 6;
                DrawRow("EFECTIVO ESPERADO:", $"C$ {session.ExpectedCash:N2}", fBig, Brushes.DarkBlue);
                y += 4;
                g.DrawLine(penSolid, x, y, x + w, y);
                y += 14;

                g.DrawString("* Documento informativo. La caja continúa abierta.", fSmall, Brushes.DimGray, new RectangleF(x, y, w, 16), sfCenter);
                e.HasMorePages = false;
            };

            ShowPreview(doc, $"Corte X (En Vivo) - #CS-{session.Id:D4}");
        }

        public static void PreviewCashClosingThermal(
            CashSessionDto session,
            decimal withdrawnNow,
            Dictionary<int, int> denominations)
        {
            int denomRows = 0;
            foreach (var kv in denominations)
            {
                if (kv.Value > 0) denomRows++;
            }

            int paperHeight = Math.Max(640, 500 + (denomRows * 16));
            var doc = new PrintDocument();
            doc.DocumentName = $"Ticket_Cierre_Caja_CS-{session.Id:D4}";
            doc.DefaultPageSettings.PaperSize = new PaperSize("Rollo Termico 80mm", 315, paperHeight);
            doc.DefaultPageSettings.Margins = new Margins(10, 10, 12, 12);

            doc.PrintPage += (s, e) =>
            {
                if (e.Graphics == null) return;
                Graphics g = e.Graphics;
                float x = e.MarginBounds.Left;
                float y = e.MarginBounds.Top;
                float w = e.MarginBounds.Width;

                using var fTitle = new Font("Courier New", 11f, FontStyle.Bold);
                using var fSub = new Font("Courier New", 8f, FontStyle.Bold);
                using var fBold = new Font("Courier New", 8f, FontStyle.Bold);
                using var fReg = new Font("Courier New", 8f, FontStyle.Regular);
                using var fSmall = new Font("Courier New", 7f, FontStyle.Regular);
                using var fBig = new Font("Courier New", 9.5f, FontStyle.Bold);
                using var penDash = new Pen(Color.Black, 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
                using var penSolid = new Pen(Color.Black, 1.5f);

                var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
                var sfRight = new StringFormat { Alignment = StringAlignment.Far };
                var sfLeft = new StringFormat { Alignment = StringAlignment.Near };

                void DrawRow(string left, string right, Font? font = null, Brush? brush = null)
                {
                    var f = font ?? fReg;
                    var b = brush ?? Brushes.Black;
                    g.DrawString(left, f, b, new RectangleF(x, y, w * 0.56f, 16), sfLeft);
                    g.DrawString(right, f, b, new RectangleF(x + w * 0.54f, y, w * 0.46f, 16), sfRight);
                    y += 15;
                }

                void DrawDash()
                {
                    y += 3;
                    g.DrawLine(penDash, x, y, x + w, y);
                    y += 5;
                }

                // Encabezado
                g.DrawString("FARMACIA SOLEI", fTitle, Brushes.Black, new RectangleF(x, y, w, 18), sfCenter);
                y += 18;
                g.DrawString("CIERRE Y RETIRO DE CAJA", fSub, Brushes.Black, new RectangleF(x, y, w, 14), sfCenter);
                y += 14;
                if (!string.IsNullOrWhiteSpace(session.Branch))
                {
                    g.DrawString(session.Branch.ToUpper(), fBold, Brushes.Black, new RectangleF(x, y, w, 14), sfCenter);
                    y += 14;
                }

                DrawDash();

                DrawRow("Sesión #:", $"#CS-{session.Id:D4}", fBold);
                DrawRow("Apertura:", session.OpenedAt.ToString("dd/MM/yyyy HH:mm"));
                DrawRow("Cierre:", (session.ClosedAt ?? DateTime.Now).ToString("dd/MM/yyyy HH:mm"));
                DrawRow("Cajero Cerrado:", string.IsNullOrWhiteSpace(session.OpenedByUsername) ? "—" : session.OpenedByUsername, fBold);
                DrawRow("Cerrado Por:", string.IsNullOrWhiteSpace(session.ClosedByUsername) ? "—" : session.ClosedByUsername, fBold);

                DrawDash();
                g.DrawString("--- TOTAL DE LA CAJA ---", fBold, Brushes.Black, new RectangleF(x, y, w, 15), sfCenter);
                y += 16;

                DrawRow("Monto Inicial (+):", $"C$ {session.OpeningAmount:N2}");
                DrawRow("Ventas Efectivo (+):", $"C$ {session.CashSales:N2}");
                DrawRow("Ventas Tarjeta:", $"C$ {session.CardSales:N2}");
                DrawRow("Ventas Transf.:", $"C$ {session.TransferSales:N2}");
                DrawRow("Total Bruto Ventas:", $"C$ {session.GrossSales:N2}", fBold);

                decimal totalCajaEsperado = Math.Round(session.OpeningAmount + session.CashSales - session.TotalReturns, 2);
                if (session.TotalReturns > 0)
                    DrawRow("Devoluciones (-):", $"-C$ {session.TotalReturns:N2}", fBold, Brushes.DarkRed);
                decimal retirosPrevios = Math.Max(0, session.TotalWithdrawals - withdrawnNow);
                if (retirosPrevios > 0)
                    DrawRow("Retiros Previos (-):", $"-C$ {retirosPrevios:N2}");

                decimal esperadoAntesDeCierre = Math.Round(totalCajaEsperado - retirosPrevios, 2);
                DrawRow("Total Neto Caja:", $"C$ {esperadoAntesDeCierre:N2}", fBold);

                DrawDash();
                g.DrawString("--- RETIRO DE CAJA ---", fBold, Brushes.Black, new RectangleF(x, y, w, 15), sfCenter);
                y += 16;

                DrawRow("Retirado Cierre:", $"C$ {withdrawnNow:N2}", fBig);
                DrawRow("Total Retirado:", $"C$ {session.TotalWithdrawals:N2}", fBold);

                if (denomRows > 0)
                {
                    DrawDash();
                    g.DrawString("--- DENOMINACIONES ---", fBold, Brushes.Black, new RectangleF(x, y, w, 15), sfCenter);
                    y += 16;

                    foreach (int d in CashService.Denominations)
                    {
                        if (denominations.TryGetValue(d, out int qty) && qty > 0)
                        {
                            decimal sub = d * qty;
                            DrawRow($"C$ {d,4:N0} x {qty}", $"C$ {sub:N2}");
                        }
                    }
                }

                y += 3;
                g.DrawLine(penSolid, x, y, x + w, y);
                y += 6;

                decimal diff = session.ClosingDifference ?? (withdrawnNow - esperadoAntesDeCierre);
                string diffTitle = diff < 0 ? "FALTANTE:" : (diff > 0 ? "SOBRANTE:" : "CUADRE EXACTO:");
                string diffVal = diff == 0
                    ? "C$ 0.00"
                    : $"{(diff < 0 ? "-" : "+")}C$ {Math.Abs(diff):N2}";
                Brush diffBrush = diff < 0 ? Brushes.DarkRed : (diff > 0 ? Brushes.DarkGreen : Brushes.Black);

                DrawRow(diffTitle, diffVal, fBig, diffBrush);

                y += 4;
                g.DrawLine(penSolid, x, y, x + w, y);
                y += 34;

                // Firmas
                float sigW = (w - 16) / 2f;
                g.DrawLine(penDash, x, y, x + sigW, y);
                g.DrawLine(penDash, x + sigW + 16, y, x + w, y);
                y += 4;
                g.DrawString($"Cajero\n{session.OpenedByUsername}", fSmall, Brushes.Black, new RectangleF(x, y, sigW, 24), sfCenter);
                g.DrawString($"Cerrado Por\n{session.ClosedByUsername}", fSmall, Brushes.Black, new RectangleF(x + sigW + 16, y, sigW, 24), sfCenter);
                y += 30;

                g.DrawString($"Impreso: {DateTime.Now:dd/MM/yyyy HH:mm:ss}", fSmall, Brushes.DimGray, new RectangleF(x, y, w, 14), sfCenter);

                e.HasMorePages = false;
            };

            ShowPreview(doc, $"Rollo Térmico - Cierre de Caja #CS-{session.Id:D4}");
        }

        public static void PreviewSubdepositThermal(
            List<SubdepositItemDto> items,
            User appliedBy,
            string branch)
        {
            if (items == null || items.Count == 0) return;

            int paperHeight = Math.Max(560, 340 + (items.Count * 78));
            var doc = new PrintDocument();
            doc.DocumentName = $"Voucher_Subdeposito_{DateTime.Now:yyyyMMdd_HHmmss}";
            doc.DefaultPageSettings.PaperSize = new PaperSize("Rollo Termico 80mm", 315, paperHeight);
            doc.DefaultPageSettings.Margins = new Margins(10, 10, 12, 12);

            decimal totalAmount = 0m;
            foreach (var it in items) totalAmount += it.Amount;

            DateTime printedAt = DateTime.Now;

            doc.PrintPage += (s, e) =>
            {
                if (e.Graphics == null) return;
                Graphics g = e.Graphics;
                float x = e.MarginBounds.Left;
                float y = e.MarginBounds.Top;
                float w = e.MarginBounds.Width;

                using var fTitle = new Font("Courier New", 11f, FontStyle.Bold);
                using var fSub = new Font("Courier New", 8f, FontStyle.Bold);
                using var fBold = new Font("Courier New", 8f, FontStyle.Bold);
                using var fReg = new Font("Courier New", 8f, FontStyle.Regular);
                using var fSmall = new Font("Courier New", 7f, FontStyle.Regular);
                using var fBig = new Font("Courier New", 9.5f, FontStyle.Bold);
                using var penDash = new Pen(Color.Black, 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
                using var penSolid = new Pen(Color.Black, 1.5f);

                var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
                var sfRight = new StringFormat { Alignment = StringAlignment.Far };
                var sfLeft = new StringFormat { Alignment = StringAlignment.Near };

                void DrawRow(string left, string right, Font? font = null, Brush? brush = null)
                {
                    var f = font ?? fReg;
                    var b = brush ?? Brushes.Black;
                    g.DrawString(left, f, b, new RectangleF(x, y, w * 0.58f, 16), sfLeft);
                    g.DrawString(right, f, b, new RectangleF(x + w * 0.56f, y, w * 0.44f, 16), sfRight);
                    y += 15;
                }

                void DrawDash()
                {
                    y += 3;
                    g.DrawLine(penDash, x, y, x + w, y);
                    y += 5;
                }

                // Encabezado
                g.DrawString("FARMACIA SOLEI", fTitle, Brushes.Black, new RectangleF(x, y, w, 18), sfCenter);
                y += 18;
                g.DrawString("VOUCHER DE SUBDEPÓSITO", fSub, Brushes.Black, new RectangleF(x, y, w, 14), sfCenter);
                y += 14;
                if (!string.IsNullOrWhiteSpace(branch))
                {
                    g.DrawString(branch.ToUpper(), fBold, Brushes.Black, new RectangleF(x, y, w, 14), sfCenter);
                    y += 14;
                }

                DrawDash();

                DrawRow("Fecha Aplic.:", printedAt.ToString("dd/MM/yyyy HH:mm"));
                DrawRow("Aplicado Por:", string.IsNullOrWhiteSpace(appliedBy.Username) ? "—" : appliedBy.Username, fBold);
                DrawRow("Documentos:", items.Count.ToString());

                DrawDash();
                g.DrawString("--- DETALLE DE SUBDEPÓSITO ---", fBold, Brushes.Black, new RectangleF(x, y, w, 15), sfCenter);
                y += 17;

                foreach (var it in items)
                {
                    string sesStr = it.SessionId.HasValue ? $"#CS-{it.SessionId.Value:D4}" : "N/A";
                    DrawRow(it.DocumentLabel, $"C$ {it.Amount:N2}", fBold);
                    DrawRow($"Sesión: {sesStr}", $"Caj: {it.CashierUsername}", fSmall);
                    g.DrawString($"Fecha: {it.EventDate:dd/MM/yyyy HH:mm} | Suc: {it.Branch}", fSmall, Brushes.Black, new RectangleF(x, y, w, 13), sfLeft);
                    y += 13;

                    if (!string.IsNullOrWhiteSpace(it.Description))
                    {
                        var descSize = g.MeasureString(it.Description, fSmall, (int)w);
                        float descH = Math.Max(13f, descSize.Height + 2f);
                        g.DrawString(it.Description, fSmall, Brushes.DimGray, new RectangleF(x, y, w, descH), sfLeft);
                        y += descH + 2;
                    }
                    y += 4;
                }

                y += 2;
                g.DrawLine(penSolid, x, y, x + w, y);
                y += 6;

                DrawRow("TOTAL SUBDEPÓSITO:", $"C$ {totalAmount:N2}", fBig);

                y += 4;
                g.DrawLine(penSolid, x, y, x + w, y);
                y += 36;

                // Firmas
                float sigW = (w - 16) / 2f;
                g.DrawLine(penDash, x, y, x + sigW, y);
                g.DrawLine(penDash, x + sigW + 16, y, x + w, y);
                y += 4;
                g.DrawString("Entregado Por", fSmall, Brushes.Black, new RectangleF(x, y, sigW, 24), sfCenter);
                g.DrawString($"Recibido / Aplicado\n{appliedBy.Username}", fSmall, Brushes.Black, new RectangleF(x + sigW + 16, y, sigW, 24), sfCenter);
                y += 30;

                g.DrawString($"Impreso: {printedAt:dd/MM/yyyy HH:mm:ss}", fSmall, Brushes.DimGray, new RectangleF(x, y, w, 14), sfCenter);

                e.HasMorePages = false;
            };

            ShowPreview(doc, "Rollo Térmico - Voucher de Subdepósito");
        }

        public static void PreviewCashierSalesReport(
            CashierSalesSummaryDto summary,
            DateTime dateFrom,
            DateTime dateTo,
            List<CashierOrderDetailDto> orders,
            List<PosReturnReportDto>? returns = null)
        {
            var doc = new PrintDocument();
            doc.DocumentName = $"Reporte_Cierre_Cajero_{summary.Username}_{dateFrom:yyyyMMdd}";
            doc.DefaultPageSettings.Landscape = false; // Carta Vertical estilo Crystal Reports
            doc.DefaultPageSettings.Margins = new Margins(45, 45, 42, 45);

            int itemIndex = 0;

            doc.PrintPage += (s, e) =>
            {
                if (e.Graphics == null) return;
                Graphics g = e.Graphics;
                Rectangle bounds = e.MarginBounds;
                float x = bounds.Left;
                float y = bounds.Top;
                float w = bounds.Width;

                using var fBrand = new Font("Arial", 12f, FontStyle.Bold);
                using var fTitle = new Font("Arial", 13.5f, FontStyle.Bold);
                using var fSub = new Font("Arial", 9.5f, FontStyle.Bold);
                using var fDate = new Font("Arial", 8f, FontStyle.Regular);
                using var fBold = new Font("Arial", 8.5f, FontStyle.Bold);
                using var fReg = new Font("Arial", 8.5f, FontStyle.Regular);
                using var fBig = new Font("Arial", 10f, FontStyle.Bold);
                using var penBlack = new Pen(Color.Black, 1f);
                using var penGray = new Pen(Color.LightGray, 0.75f);
                using var brushHeaderBg = new SolidBrush(Color.FromArgb(241, 245, 249));
                using var brushBlue = new SolidBrush(Color.FromArgb(30, 64, 175));

                var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
                var sfRight = new StringFormat { Alignment = StringAlignment.Far };
                var sfLeft = new StringFormat { Alignment = StringAlignment.Near };

                if (itemIndex == 0)
                {
                    // Encabezado Crystal Reports
                    g.DrawString("FARMACIA SOLEI", fBrand, Brushes.Black, x, y);
                    g.DrawString("REPORTE TOTALIZADO DE CIERRE POR CAJERO", fTitle, Brushes.Black, new RectangleF(x, y + 18, w, 24), sfCenter);
                    g.DrawString($"Impreso: {DateTime.Now:dd/MM/yyyy hh:mm tt}", fDate, Brushes.DimGray, new RectangleF(x, y, w, 18), sfRight);
                    y += 48;

                    g.DrawLine(penBlack, x, y, x + w, y);
                    y += 8;

                    g.DrawString($"Cajero: {summary.FullName} ({summary.Username})", fBold, Brushes.Black, x, y);
                    g.DrawString($"Sucursal: {summary.Branch}", fReg, Brushes.Black, new RectangleF(x, y, w, 16), sfRight);
                    y += 17;

                    g.DrawString($"Período: {dateFrom:dd/MM/yyyy} al {dateTo:dd/MM/yyyy}", fReg, Brushes.Black, x, y);
                    string stLabel = summary.SessionStatus == "open" ? "ABIERTA" : (summary.SessionStatus == "closed" ? "CERRADA" : "SIN CAJA");
                    g.DrawString($"Última Caja: {stLabel}  |  Ventas: {summary.OrdersCount}", fReg, Brushes.Black, new RectangleF(x, y, w, 16), sfRight);
                    y += 24;

                    // Cuadro de Totales de Caja
                    g.FillRectangle(brushHeaderBg, x, y, w, 22);
                    g.DrawRectangle(penBlack, x, y, w, 144);
                    g.DrawString("RESUMEN TOTALIZADO DE CAJA Y VENTAS", fBold, Brushes.Black, x + 8, y + 4);
                    y += 26;

                    float colMid = x + (w / 2f);
                    void DrawKpiLine(float lx, float lw, string label, string val, Font? font = null, Brush? valBrush = null)
                    {
                        g.DrawString(label, fReg, Brushes.Black, lx, y);
                        g.DrawString(val, font ?? fBold, valBrush ?? Brushes.Black, new RectangleF(lx, y, lw, 16), sfRight);
                    }

                    DrawKpiLine(x + 10, (w / 2f) - 22, "Monto Apertura (+):", $"C$ {summary.OpeningAmount:N2}");
                    DrawKpiLine(colMid + 10, (w / 2f) - 20, "Ventas con Tarjeta:", $"C$ {summary.CardSales:N2}");
                    y += 18;

                    DrawKpiLine(x + 10, (w / 2f) - 22, "Ventas en Efectivo (+):", $"C$ {summary.CashSales:N2}");
                    DrawKpiLine(colMid + 10, (w / 2f) - 20, "Ventas Transferencia:", $"C$ {summary.TransferSales:N2}");
                    y += 18;

                    DrawKpiLine(x + 10, (w / 2f) - 22, "Retiros Totaliz. Turno (-):", $"-C$ {summary.TotalWithdrawals:N2}");
                    DrawKpiLine(colMid + 10, (w / 2f) - 20, "TOTAL BRUTO VENTAS:", $"C$ {summary.GrossTotal:N2}", fBold, brushBlue);
                    y += 18;

                    DrawKpiLine(x + 10, (w / 2f) - 22, "Devoluciones POS (-):", $"-C$ {summary.TotalReturns:N2}", fBold, Brushes.DarkRed);
                    y += 22;

                    g.DrawLine(penGray, x + 8, y, x + w - 8, y);
                    y += 7;
                    g.DrawString("TOTAL NETO EN CAJA (Apertura + Efectivo - Retiros - Devoluc.):", fBig, Brushes.Black, x + 10, y);
                    g.DrawString($"C$ {summary.NetCashBox:N2}", fBig, summary.NetCashBox < 0 ? Brushes.DarkRed : brushBlue, new RectangleF(x, y, w - 10, 20), sfRight);
                    y += 38;
                }

                // Encabezado Tabla de Ventas
                float[] colW = { w * 0.12f, w * 0.21f, w * 0.27f, w * 0.16f, w * 0.09f, w * 0.15f };
                string[] hdrs = { "N° Venta", "Fecha y Hora", "Cliente", "Método Pago", "Ítems", "Total" };

                g.FillRectangle(brushHeaderBg, x, y, w, 20);
                g.DrawLine(penBlack, x, y, x + w, y);
                float cx = x;
                for (int i = 0; i < hdrs.Length; i++)
                {
                    var fmt = i >= 4 ? sfRight : sfLeft;
                    g.DrawString(hdrs[i], fBold, Brushes.Black, new RectangleF(cx + 3, y + 3, colW[i] - 6, 16), fmt);
                    cx += colW[i];
                }
                y += 20;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 4;

                if (orders.Count == 0 && itemIndex == 0)
                {
                    g.DrawString("No se registraron ventas completadas para este cajero en el período seleccionado.", fReg, Brushes.DimGray, new RectangleF(x, y + 8, w, 20), sfCenter);
                    y += 34;
                }

                while (itemIndex < orders.Count)
                {
                    if (y + 20 > bounds.Bottom - 80)
                    {
                        e.HasMorePages = true;
                        return;
                    }

                    var o = orders[itemIndex];
                    cx = x;
                    g.DrawString($"#{o.OrderId:D5}", fReg, Brushes.Black, new RectangleF(cx + 3, y, colW[0] - 6, 16), sfLeft); cx += colW[0];
                    g.DrawString(o.CreatedAt.ToString("dd/MM/yyyy HH:mm"), fReg, Brushes.Black, new RectangleF(cx + 3, y, colW[1] - 6, 16), sfLeft); cx += colW[1];
                    g.DrawString(o.ClientName, fReg, Brushes.Black, new RectangleF(cx + 3, y, colW[2] - 6, 16), sfLeft); cx += colW[2];
                    g.DrawString(o.PaymentMethod.ToUpper(), fReg, Brushes.Black, new RectangleF(cx + 3, y, colW[3] - 6, 16), sfLeft); cx += colW[3];
                    g.DrawString(o.ItemsCount.ToString(), fReg, Brushes.Black, new RectangleF(cx + 3, y, colW[4] - 6, 16), sfRight); cx += colW[4];
                    g.DrawString($"C$ {o.Total:N2}", fBold, Brushes.Black, new RectangleF(cx + 3, y, colW[5] - 6, 16), sfRight);

                    y += 18;
                    g.DrawLine(penGray, x, y, x + w, y);
                    y += 2;
                    itemIndex++;
                }

                // Totales finales + devoluciones + firmas
                y += 8;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 6;
                g.DrawString($"TOTAL VENTAS ({summary.OrdersCount}):", fBig, Brushes.Black, x + 4, y);
                g.DrawString($"C$ {summary.GrossTotal:N2}", fBig, brushBlue, new RectangleF(x, y, w - 4, 20), sfRight);
                y += 24;

                if (returns != null && returns.Count > 0)
                {
                    g.DrawString("DEVOLUCIONES POS REGISTRADAS EN ESTA CAJA (DESCUENTAN EFECTIVO):", fBold, Brushes.DarkRed, x + 4, y);
                    y += 16;
                    foreach (var ret in returns)
                    {
                        string origTag = ret.IsFromPreviousSession && ret.OriginalSessionId.HasValue
                            ? $" (Factura de Caja Ant. #CS-{ret.OriginalSessionId.Value:D4})"
                            : string.Empty;
                        g.DrawString($"#DEV-{ret.ReturnId:D4} | Fact. #{ret.OrderId}{origTag} | {ret.ItemsSummary}", fReg, Brushes.Black, new RectangleF(x + 4, y, w - 110, 16), sfLeft);
                        g.DrawString($"-C$ {ret.TotalReturned:N2}", fBold, Brushes.DarkRed, new RectangleF(x, y, w - 4, 16), sfRight);
                        y += 16;
                    }
                    y += 10;
                }

                y += 45;

                float sigW = 200f;
                g.DrawLine(penBlack, x + 25, y, x + 25 + sigW, y);
                g.DrawLine(penBlack, x + w - 25 - sigW, y, x + w - 25, y);
                y += 5;
                g.DrawString($"Cajero Responsable\n{summary.FullName}", fBold, Brushes.Black, new RectangleF(x + 25, y, sigW, 32), sfCenter);
                g.DrawString("Revisado / Administración", fBold, Brushes.Black, new RectangleF(x + w - 25 - sigW, y, sigW, 32), sfCenter);

                e.HasMorePages = false;
            };

            ShowPreview(doc, $"Reporte Totalizado - {summary.Username}");
        }

        public static void PreviewSupplierReturn(SupplierReturnDto ret)
        {
            var doc = new PrintDocument();
            doc.DocumentName = $"Devolucion_Proveedor_{ret.ReturnNumber}";
            doc.DefaultPageSettings.Landscape = false;
            doc.DefaultPageSettings.Margins = new Margins(45, 45, 40, 45);

            int itemIndex = 0;

            doc.PrintPage += (s, e) =>
            {
                if (e.Graphics == null) return;
                Graphics g = e.Graphics;
                Rectangle bounds = e.MarginBounds;
                float x = bounds.Left;
                float y = bounds.Top;
                float w = bounds.Width;

                using var fBrand = new Font("Arial", 13f, FontStyle.Bold);
                using var fTitle = new Font("Arial", 14f, FontStyle.Bold);
                using var fSub = new Font("Arial", 9.5f, FontStyle.Bold);
                using var fDate = new Font("Arial", 8.5f, FontStyle.Regular);
                using var fBold = new Font("Arial", 9f, FontStyle.Bold);
                using var fReg = new Font("Arial", 9f, FontStyle.Regular);
                using var fBig = new Font("Arial", 10.5f, FontStyle.Bold);
                using var penBlack = new Pen(Color.Black, 1f);
                using var brushHdr = new SolidBrush(Color.FromArgb(241, 245, 249));

                var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
                var sfRight = new StringFormat { Alignment = StringAlignment.Far };
                var sfLeft = new StringFormat { Alignment = StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter };

                if (itemIndex == 0)
                {
                    g.DrawString("FARMACIA SOLEI", fBrand, Brushes.Black, x, y);
                    g.DrawString("COMPROBANTE DE DEVOLUCIÓN A PROVEEDOR", fTitle, Brushes.Black, new RectangleF(x, y + 18, w, 24), sfCenter);
                    g.DrawString($"N° {ret.ReturnNumber}", fSub, Brushes.Black, new RectangleF(x, y + 42, w, 18), sfCenter);
                    g.DrawString($"Impreso: {DateTime.Now:dd/MM/yyyy hh:mm tt}", fDate, Brushes.DimGray, new RectangleF(x, y, w, 18), sfRight);
                    y += 66;

                    g.DrawLine(penBlack, x, y, x + w, y);
                    y += 8;

                    g.DrawString($"Sucursal: {ret.Branch}", fReg, Brushes.Black, x, y);
                    g.DrawString($"Fecha: {ret.CreatedAt:dd/MM/yyyy HH:mm}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 18;

                    g.DrawString($"Proveedor: {ret.SupplierName}", fBold, Brushes.Black, x, y);
                    g.DrawString($"Realizado por: {ret.CreatedByName}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 18;

                    g.DrawString($"Motivo: {ret.Reason}", fReg, Brushes.Black, x, y);
                    g.DrawString($"Autorizado por: {ret.AuthorizedByName ?? "—"}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 18;

                    if (!string.IsNullOrWhiteSpace(ret.Notes))
                    {
                        g.DrawString($"Notas: {ret.Notes}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfLeft);
                        y += 18;
                    }
                    y += 10;
                }

                float[] colW = { w * 0.17f, w * 0.43f, w * 0.12f, w * 0.14f, w * 0.14f };
                string[] hdrs = { "Código", "Producto", "Cant.", "Costo Unit.", "Subtotal" };

                g.FillRectangle(brushHdr, x, y, w, 22);
                g.DrawLine(penBlack, x, y, x + w, y);
                float cx = x;
                for (int i = 0; i < hdrs.Length; i++)
                {
                    g.DrawString(hdrs[i], fBold, Brushes.Black, new RectangleF(cx + 3, y + 3, colW[i] - 6, 16), i >= 2 ? sfRight : sfLeft);
                    cx += colW[i];
                }
                y += 22;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 5;

                while (itemIndex < ret.Items.Count)
                {
                    if (y + 22 > bounds.Bottom - 95)
                    {
                        e.HasMorePages = true;
                        return;
                    }

                    var it = ret.Items[itemIndex];
                    cx = x;
                    g.DrawString(string.IsNullOrEmpty(it.Barcode) ? "—" : it.Barcode, fReg, Brushes.Black, new RectangleF(cx + 3, y, colW[0] - 6, 17), sfLeft); cx += colW[0];
                    g.DrawString(it.ProductName, fBold, Brushes.Black, new RectangleF(cx + 3, y, colW[1] - 6, 17), sfLeft); cx += colW[1];
                    g.DrawString(it.Quantity.ToString("N0"), fReg, Brushes.Black, new RectangleF(cx + 3, y, colW[2] - 6, 17), sfRight); cx += colW[2];
                    g.DrawString($"C$ {it.UnitCost:N2}", fReg, Brushes.Black, new RectangleF(cx + 3, y, colW[3] - 6, 17), sfRight); cx += colW[3];
                    g.DrawString($"C$ {it.Subtotal:N2}", fBold, Brushes.Black, new RectangleF(cx + 3, y, colW[4] - 6, 17), sfRight);
                    y += 19;
                    itemIndex++;
                }

                y += 4;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 8;
                g.DrawString($"TOTAL DEVUELTO ({ret.Items.Count} producto(s)):", fBig, Brushes.Black, x + 4, y);
                g.DrawString($"C$ {ret.TotalCost:N2}", fBig, Brushes.Black, new RectangleF(x, y, w - 4, 20), sfRight);
                y += 70;

                float sigW = w * 0.38f;
                g.DrawLine(penBlack, x + 20, y, x + 20 + sigW, y);
                g.DrawLine(penBlack, x + w - 20 - sigW, y, x + w - 20, y);
                y += 5;
                g.DrawString($"Entregado Por (Farmacia)\n{ret.CreatedByName}", fBold, Brushes.Black, new RectangleF(x + 20, y, sigW, 34), sfCenter);
                g.DrawString($"Recibido Por (Proveedor)\n{ret.SupplierName}", fBold, Brushes.Black, new RectangleF(x + w - 20 - sigW, y, sigW, 34), sfCenter);

                e.HasMorePages = false;
            };

            ShowPreview(doc, $"Vista Previa - Devolución {ret.ReturnNumber}");
        }

        public static void PreviewInventoryDiscard(InventoryDiscardDto disc)
        {
            var doc = new PrintDocument();
            doc.DocumentName = $"Descarte_Inventario_{disc.DiscardNumber}";
            doc.DefaultPageSettings.Landscape = false;
            doc.DefaultPageSettings.Margins = new Margins(45, 45, 40, 45);

            int itemIndex = 0;

            doc.PrintPage += (s, e) =>
            {
                if (e.Graphics == null) return;
                Graphics g = e.Graphics;
                Rectangle bounds = e.MarginBounds;
                float x = bounds.Left;
                float y = bounds.Top;
                float w = bounds.Width;

                using var fBrand = new Font("Arial", 13f, FontStyle.Bold);
                using var fTitle = new Font("Arial", 14f, FontStyle.Bold);
                using var fSub = new Font("Arial", 9.5f, FontStyle.Bold);
                using var fDate = new Font("Arial", 8.5f, FontStyle.Regular);
                using var fBold = new Font("Arial", 8.5f, FontStyle.Bold);
                using var fReg = new Font("Arial", 8.5f, FontStyle.Regular);
                using var fBig = new Font("Arial", 10.5f, FontStyle.Bold);
                using var penBlack = new Pen(Color.Black, 1f);
                using var brushHdr = new SolidBrush(Color.FromArgb(241, 245, 249));

                var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
                var sfRight = new StringFormat { Alignment = StringAlignment.Far };
                var sfLeft = new StringFormat { Alignment = StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter };

                string cur = Database.DbConfig.CurrencySymbol;

                if (itemIndex == 0)
                {
                    g.DrawString("FARMACIA SOLEI", fBrand, Brushes.Black, x, y);
                    g.DrawString("COMPROBANTE DE DESCARTE DE INVENTARIO", fTitle, Brushes.Black, new RectangleF(x, y + 18, w, 24), sfCenter);
                    g.DrawString($"N° {disc.DiscardNumber} ({disc.Status.ToUpper()})", fSub, Brushes.Black, new RectangleF(x, y + 42, w, 18), sfCenter);
                    g.DrawString($"Impreso: {DateTime.Now:dd/MM/yyyy hh:mm tt}", fDate, Brushes.DimGray, new RectangleF(x, y, w, 18), sfRight);
                    y += 66;

                    g.DrawLine(penBlack, x, y, x + w, y);
                    y += 8;

                    g.DrawString($"Sucursal: {disc.Branch}", fReg, Brushes.Black, x, y);
                    g.DrawString($"Fecha: {disc.CreatedAt:dd/MM/yyyy HH:mm}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 18;

                    g.DrawString($"Realizado por: {disc.CreatedByName}", fReg, Brushes.Black, x, y);
                    g.DrawString($"Autorizado (Superadmin): {disc.AuthorizedByName ?? "—"}", fBold, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 18;

                    if (!string.IsNullOrWhiteSpace(disc.Notes))
                    {
                        g.DrawString($"Notas: {disc.Notes}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfLeft);
                        y += 18;
                    }
                    y += 10;
                }

                float[] colW = { w * 0.14f, w * 0.28f, w * 0.24f, w * 0.08f, w * 0.13f, w * 0.13f };
                string[] hdrs = { "Código", "Producto", "Motivo", "Cant.", "Costo Unit.", "Subtotal" };

                g.FillRectangle(brushHdr, x, y, w, 22);
                g.DrawLine(penBlack, x, y, x + w, y);
                float cx = x;
                for (int i = 0; i < hdrs.Length; i++)
                {
                    g.DrawString(hdrs[i], fBold, Brushes.Black, new RectangleF(cx + 3, y + 3, colW[i] - 6, 16), i >= 3 ? sfRight : sfLeft);
                    cx += colW[i];
                }
                y += 22;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 5;

                while (itemIndex < disc.Items.Count)
                {
                    if (y + 22 > bounds.Bottom - 95)
                    {
                        e.HasMorePages = true;
                        return;
                    }

                    var it = disc.Items[itemIndex];
                    cx = x;
                    g.DrawString(string.IsNullOrEmpty(it.Barcode) ? "—" : it.Barcode, fReg, Brushes.Black, new RectangleF(cx + 3, y, colW[0] - 6, 17), sfLeft); cx += colW[0];
                    g.DrawString(it.ProductName, fBold, Brushes.Black, new RectangleF(cx + 3, y, colW[1] - 6, 17), sfLeft); cx += colW[1];
                    g.DrawString(it.ItemReason, fReg, Brushes.Black, new RectangleF(cx + 3, y, colW[2] - 6, 17), sfLeft); cx += colW[2];
                    g.DrawString(it.Quantity.ToString("N0"), fReg, Brushes.Black, new RectangleF(cx + 3, y, colW[3] - 6, 17), sfRight); cx += colW[3];
                    g.DrawString($"{cur} {it.UnitCost:N2}", fReg, Brushes.Black, new RectangleF(cx + 3, y, colW[4] - 6, 17), sfRight); cx += colW[4];
                    g.DrawString($"{cur} {it.Subtotal:N2}", fBold, Brushes.Black, new RectangleF(cx + 3, y, colW[5] - 6, 17), sfRight);
                    y += 19;
                    itemIndex++;
                }

                y += 4;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 8;
                g.DrawString($"COSTO TOTAL DESCARTADO ({disc.Items.Count} producto(s)):", fBig, Brushes.Black, x + 4, y);
                g.DrawString($"{cur} {disc.TotalCost:N2}", fBig, Brushes.Black, new RectangleF(x, y, w - 4, 20), sfRight);
                y += 70;

                float sigW = w * 0.38f;
                g.DrawLine(penBlack, x + 20, y, x + 20 + sigW, y);
                g.DrawLine(penBlack, x + w - 20 - sigW, y, x + w - 20, y);
                y += 5;
                g.DrawString($"Elaborado Por\n{disc.CreatedByName}", fBold, Brushes.Black, new RectangleF(x + 20, y, sigW, 34), sfCenter);
                g.DrawString($"Autorizado (Superadmin)\n{disc.AuthorizedByName ?? "—"}", fBold, Brushes.Black, new RectangleF(x + w - 20 - sigW, y, sigW, 34), sfCenter);

                e.HasMorePages = false;
            };

            ShowPreview(doc, $"Vista Previa - Descarte {disc.DiscardNumber}");
        }

        public static void PreviewGoodsEntriesTotalReport(
            string branch,
            DateTime dateFrom,
            DateTime dateTo,
            List<GoodsEntrySummaryDto> entries)
        {
            var doc = new PrintDocument();
            doc.DocumentName = $"Reporte_Entradas_{branch}_{dateFrom:yyyyMMdd}_{dateTo:yyyyMMdd}";
            doc.DefaultPageSettings.Landscape = false;
            doc.DefaultPageSettings.Margins = new Margins(42, 42, 40, 42);

            int itemIndex = 0;
            decimal grandSub = 0m, grandTax = 0m, grandTotal = 0m;
            foreach (var it in entries)
            {
                grandSub += it.SystemSubtotal;
                grandTax += it.SystemTax;
                grandTotal += it.SystemTotal;
            }

            doc.PrintPage += (s, e) =>
            {
                if (e.Graphics == null) return;
                Graphics g = e.Graphics;
                Rectangle bounds = e.MarginBounds;
                float x = bounds.Left;
                float y = bounds.Top;
                float w = bounds.Width;

                using var fBrand = new Font("Arial", 13f, FontStyle.Bold);
                using var fTitle = new Font("Arial", 13.5f, FontStyle.Bold);
                using var fSub = new Font("Arial", 9.5f, FontStyle.Bold);
                using var fDate = new Font("Arial", 8.5f, FontStyle.Regular);
                using var fBold = new Font("Arial", 8.5f, FontStyle.Bold);
                using var fReg = new Font("Arial", 8.5f, FontStyle.Regular);
                using var fBig = new Font("Arial", 10f, FontStyle.Bold);
                using var penBlack = new Pen(Color.Black, 1f);
                using var brushHdr = new SolidBrush(Color.FromArgb(241, 245, 249));

                var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
                var sfRight = new StringFormat { Alignment = StringAlignment.Far };
                var sfLeft = new StringFormat { Alignment = StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter };

                string cur = Database.DbConfig.CurrencySymbol;

                if (itemIndex == 0)
                {
                    g.DrawString("FARMACIA SOLEI", fBrand, Brushes.Black, x, y);
                    g.DrawString("REPORTE TOTALIZADO DE ENTRADAS DE MERCADERÍA", fTitle, Brushes.Black, new RectangleF(x, y + 18, w, 24), sfCenter);
                    g.DrawString($"Sucursal: {branch}   |   Del {dateFrom:dd/MM/yyyy} al {dateTo:dd/MM/yyyy}", fSub, Brushes.Black, new RectangleF(x, y + 42, w, 18), sfCenter);
                    g.DrawString($"Impreso: {DateTime.Now:dd/MM/yyyy hh:mm tt}", fDate, Brushes.DimGray, new RectangleF(x, y, w, 18), sfRight);
                    y += 66;
                    g.DrawLine(penBlack, x, y, x + w, y);
                    y += 8;
                }

                float[] colW = { w * 0.09f, w * 0.14f, w * 0.12f, w * 0.26f, w * 0.13f, w * 0.12f, w * 0.14f };
                string[] hdrs = { "Boleta", "Fecha", "Factura", "Proveedor", "Costo Sist.", "IVA Sist.", "Total Sist." };

                g.FillRectangle(brushHdr, x, y, w, 22);
                g.DrawLine(penBlack, x, y, x + w, y);
                float cx = x;
                for (int i = 0; i < hdrs.Length; i++)
                {
                    g.DrawString(hdrs[i], fBold, Brushes.Black, new RectangleF(cx + 3, y + 3, colW[i] - 6, 16), i >= 4 ? sfRight : sfLeft);
                    cx += colW[i];
                }
                y += 22;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 5;

                while (itemIndex < entries.Count)
                {
                    if (y + 22 > bounds.Bottom - 95)
                    {
                        e.HasMorePages = true;
                        return;
                    }

                    var it = entries[itemIndex];
                    cx = x;
                    g.DrawString($"#{it.EntryId}", fBold, Brushes.Black, new RectangleF(cx + 3, y, colW[0] - 6, 17), sfLeft); cx += colW[0];
                    g.DrawString(it.CreatedAt.ToString("dd/MM/yy HH:mm"), fReg, Brushes.Black, new RectangleF(cx + 3, y, colW[1] - 6, 17), sfLeft); cx += colW[1];
                    g.DrawString(it.InvoiceNumber, fReg, Brushes.Black, new RectangleF(cx + 3, y, colW[2] - 6, 17), sfLeft); cx += colW[2];
                    g.DrawString(it.SupplierName, fBold, Brushes.Black, new RectangleF(cx + 3, y, colW[3] - 6, 17), sfLeft); cx += colW[3];
                    g.DrawString($"{cur} {it.SystemSubtotal:N2}", fReg, Brushes.Black, new RectangleF(cx + 3, y, colW[4] - 6, 17), sfRight); cx += colW[4];
                    g.DrawString($"{cur} {it.SystemTax:N2}", fReg, Brushes.Black, new RectangleF(cx + 3, y, colW[5] - 6, 17), sfRight); cx += colW[5];
                    g.DrawString($"{cur} {it.SystemTotal:N2}", fBold, Brushes.Black, new RectangleF(cx + 3, y, colW[6] - 6, 17), sfRight);
                    y += 19;
                    itemIndex++;
                }

                y += 6;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 8;

                g.DrawString($"Total Boletas: {entries.Count}", fBold, Brushes.Black, x + 4, y);
                g.DrawString($"Subtotal Costo: {cur} {grandSub:N2}", fBold, Brushes.Black, new RectangleF(x, y, w - 4, 18), sfRight);
                y += 18;
                g.DrawString($"Total IVA Sistema: {cur} {grandTax:N2}", fBold, Brushes.Black, new RectangleF(x, y, w - 4, 18), sfRight);
                y += 20;
                g.DrawString($"TOTAL GENERAL ENTRADAS: {cur} {grandTotal:N2}", fBig, Brushes.Black, new RectangleF(x, y, w - 4, 22), sfRight);

                e.HasMorePages = false;
            };

            ShowPreview(doc, $"Reporte Totalizado de Entradas ({dateFrom:dd/MM/yyyy} - {dateTo:dd/MM/yyyy})");
        }

        public static void PreviewBonusEntry(
            long bonusEntryId,
            string referenceNumber,
            string supplierName,
            string branch,
            DateTime entryDate,
            string receivedByName,
            string authorizerName,
            int totalUnits,
            string notes,
            List<GoodsEntryItemDto> items)
        {
            var doc = new PrintDocument();
            doc.DocumentName = $"Boleta_Bonificacion_{bonusEntryId:D3}";
            doc.DefaultPageSettings.Landscape = true;
            doc.DefaultPageSettings.Margins = new Margins(45, 45, 40, 45);

            int itemIndex = 0;

            doc.PrintPage += (s, e) =>
            {
                if (e.Graphics == null) return;
                Graphics g = e.Graphics;
                Rectangle bounds = e.MarginBounds;
                float x = bounds.Left;
                float y = bounds.Top;
                float w = bounds.Width;

                string brand = string.IsNullOrWhiteSpace(Database.AppConfig.Current.BusinessName)
                    ? "FARMACIA SOLEI"
                    : Database.AppConfig.Current.BusinessName.Trim().ToUpperInvariant();

                using var fBrand = new Font("Arial", 13f, FontStyle.Bold);
                using var fTitle = new Font("Arial", 15f, FontStyle.Bold);
                using var fSub = new Font("Arial", 10f, FontStyle.Bold);
                using var fDate = new Font("Arial", 8.5f, FontStyle.Regular);
                using var fBold = new Font("Arial", 9f, FontStyle.Bold);
                using var fReg = new Font("Arial", 9f, FontStyle.Regular);
                using var fTblHdr = new Font("Arial", 8.5f, FontStyle.Bold);
                using var fTblRow = new Font("Arial", 8.5f, FontStyle.Regular);
                using var penBlack = new Pen(Color.Black, 1f);

                var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
                var sfRight = new StringFormat { Alignment = StringAlignment.Far };
                var sfLeft = new StringFormat { Alignment = StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter };

                if (itemIndex == 0)
                {
                    g.DrawString(brand, fBrand, Brushes.Black, x, y);
                    g.DrawString("BOLETA DE ENTRADA POR BONIFICACIÓN", fTitle, Brushes.Black, new RectangleF(x, y, w, 25), sfCenter);
                    g.DrawString("Estado: RECIBIDO (SIN COSTO)", fSub, Brushes.Black, new RectangleF(x, y + 23, w, 18), sfCenter);
                    g.DrawString($"Fecha impresión: {DateTime.Now:dd/MM/yyyy hh:mm:ss tt}", fDate, Brushes.Black, new RectangleF(x, y, w, 20), sfRight);
                    y += 55;

                    g.DrawString($"Sucursal:          {branch}", fReg, Brushes.Black, x, y);
                    g.DrawString($"Proveedor: {supplierName}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 18;

                    g.DrawString($"Boleta:              #{bonusEntryId:D3}      Fecha Boleta: {entryDate:dd/MM/yyyy hh:mm:ss tt}", fReg, Brushes.Black, x, y);
                    g.DrawString($"Usuario Autoriza: {authorizerName}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 18;

                    g.DrawString($"Referencia:       {referenceNumber}", fReg, Brushes.Black, x, y);
                    g.DrawString($"Recibido Por: {receivedByName}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 18;

                    if (!string.IsNullOrWhiteSpace(notes))
                    {
                        g.DrawString($"Notas:              {notes}", fReg, Brushes.Black, x, y);
                        y += 18;
                    }
                    y += 10;
                }

                float[] colWidths = { w * 0.16f, w * 0.42f, w * 0.14f, w * 0.14f, w * 0.14f };
                string[] headers = { "Código", "Nombre del Producto", "Cant. Bonificada", "Lote", "Vence" };

                g.DrawLine(penBlack, x, y, x + w, y);
                y += 5;

                float cx = x;
                for (int i = 0; i < headers.Length; i++)
                {
                    var rect = new RectangleF(cx, y, colWidths[i] - 4, 18);
                    g.DrawString(headers[i], fTblHdr, Brushes.Black, rect, i == 2 ? sfRight : sfLeft);
                    cx += colWidths[i];
                }
                y += 20;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 6;

                while (itemIndex < items.Count)
                {
                    if (y + 22 > bounds.Bottom - 110)
                    {
                        e.HasMorePages = true;
                        return;
                    }

                    var it = items[itemIndex];
                    string[] vals =
                    {
                        string.IsNullOrWhiteSpace(it.Barcode) ? "N/A" : it.Barcode,
                        it.ProductName ?? "Producto",
                        it.QuantityBonus.ToString("N0"),
                        string.IsNullOrWhiteSpace(it.BatchNumber) ? "—" : it.BatchNumber,
                        it.ExpirationDate.HasValue ? it.ExpirationDate.Value.ToString("dd/MM/yyyy") : "—"
                    };

                    cx = x;
                    for (int i = 0; i < vals.Length; i++)
                    {
                        var rect = new RectangleF(cx, y, colWidths[i] - 4, 18);
                        g.DrawString(vals[i], fTblRow, Brushes.Black, rect, i == 2 ? sfRight : sfLeft);
                        cx += colWidths[i];
                    }
                    y += 20;
                    itemIndex++;
                }

                y += 6;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 10;

                g.DrawString($"Total Líneas: {items.Count}", fBold, Brushes.Black, x, y);
                g.DrawString($"TOTAL UNIDADES BONIFICADAS: {totalUnits:N0} uds. (SIN COSTO DE FACTURA)", fBold, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                y += 55;

                float sigW = 220f;
                g.DrawLine(penBlack, x + 30, y, x + 30 + sigW, y);
                g.DrawLine(penBlack, x + w - sigW - 30, y, x + w - 30, y);
                y += 5;
                g.DrawString("Recibido Por", fDate, Brushes.Black, new RectangleF(x + 30, y, sigW, 16), sfCenter);
                g.DrawString("Autorizado Por", fDate, Brushes.Black, new RectangleF(x + w - sigW - 30, y, sigW, 16), sfCenter);

                e.HasMorePages = false;
            };

            ShowPreview(doc, $"Boleta de Entrada por Bonificación #{bonusEntryId}");
        }

        public static void PreviewPayableLiquidation(SupplierPayableDto payable, List<SupplierPaymentDto> payments)
        {
            var doc = new PrintDocument();
            string inv = string.IsNullOrWhiteSpace(payable.InvoiceNumber) ? $"ENT-{payable.EntryId}" : payable.InvoiceNumber;
            doc.DocumentName = $"Comprobante_Pago_{inv}";
            doc.DefaultPageSettings.Landscape = true;
            doc.DefaultPageSettings.Margins = new Margins(45, 45, 40, 45);

            int payIndex = 0;
            bool isLiquidated = payable.Balance <= 0.01m;
            string mainTitle = isLiquidated
                ? "COMPROBANTE DE LIQUIDACIÓN DE CUENTA"
                : "ESTADO DE CUENTA / COMPROBANTE DE ABONOS";

            doc.PrintPage += (s, e) =>
            {
                if (e.Graphics == null) return;
                Graphics g = e.Graphics;
                Rectangle bounds = e.MarginBounds;
                float x = bounds.Left;
                float y = bounds.Top;
                float w = bounds.Width;

                string cur = Database.DbConfig.CurrencySymbol;
                string brand = string.IsNullOrWhiteSpace(Database.AppConfig.Current.BusinessName)
                    ? "FARMACIA SOLEI"
                    : Database.AppConfig.Current.BusinessName.Trim().ToUpperInvariant();

                using var fBrand = new Font("Arial", 13f, FontStyle.Bold);
                using var fTitle = new Font("Arial", 15f, FontStyle.Bold);
                using var fSub = new Font("Arial", 10f, FontStyle.Bold);
                using var fDate = new Font("Arial", 8.5f, FontStyle.Regular);
                using var fBold = new Font("Arial", 9f, FontStyle.Bold);
                using var fReg = new Font("Arial", 9f, FontStyle.Regular);
                using var fTblHdr = new Font("Arial", 8.5f, FontStyle.Bold);
                using var fTblRow = new Font("Arial", 8.5f, FontStyle.Regular);
                using var penBlack = new Pen(Color.Black, 1f);

                var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
                var sfRight = new StringFormat { Alignment = StringAlignment.Far };
                var sfLeft = new StringFormat { Alignment = StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter };

                if (payIndex == 0)
                {
                    string statusLbl = payable.IsOverdue ? "VENCIDA" : payable.DisplayStatus.ToUpperInvariant();
                    g.DrawString(brand, fBrand, Brushes.Black, x, y);
                    g.DrawString(mainTitle, fTitle, Brushes.Black, new RectangleF(x, y, w, 25), sfCenter);
                    g.DrawString($"Estado: {statusLbl}", fSub, Brushes.Black, new RectangleF(x, y + 23, w, 18), sfCenter);
                    g.DrawString($"Fecha impresión: {DateTime.Now:dd/MM/yyyy hh:mm:ss tt}", fDate, Brushes.Black, new RectangleF(x, y, w, 20), sfRight);
                    y += 55;

                    g.DrawString($"Sucursal:          {payable.Branch}", fReg, Brushes.Black, x, y);
                    g.DrawString($"Proveedor: {payable.SupplierName}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 18;

                    g.DrawString($"Entrada:            #{payable.EntryId:D3}      Fecha Entrada: {payable.EntryDate:dd/MM/yyyy hh:mm:ss tt}", fReg, Brushes.Black, x, y);
                    g.DrawString($"Autorizó Entrada: {payable.AuthorizedByName}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 18;

                    g.DrawString($"Factura Nº:       {inv}      Pedido #: {payable.OrderId}", fReg, Brushes.Black, x, y);
                    g.DrawString($"Vencimiento: {(payable.DueDate.HasValue ? payable.DueDate.Value.ToString("dd/MM/yyyy") : "—")} ({payable.CreditDays} días)", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 28;
                }

                float[] colW = { w * 0.21f, w * 0.16f, w * 0.16f, w * 0.16f, w * 0.17f, w * 0.14f };
                string[] hdrs = { "Fecha y Hora", "Método", "Referencia", "Autorizó", "Notas", "Monto" };

                g.DrawLine(penBlack, x, y, x + w, y);
                y += 5;

                float cx = x;
                for (int i = 0; i < hdrs.Length; i++)
                {
                    var fmt = i == 5 ? sfRight : sfLeft;
                    g.DrawString(hdrs[i], fTblHdr, Brushes.Black, new RectangleF(cx, y, colW[i] - 4, 18), fmt);
                    cx += colW[i];
                }
                y += 20;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 6;

                if (payments.Count == 0)
                {
                    g.DrawString("No hay abonos registrados hasta la fecha.", fReg, Brushes.Gray, x + 4, y + 4);
                    y += 24;
                }
                else
                {
                    while (payIndex < payments.Count)
                    {
                        if (y + 22 > bounds.Bottom - 120)
                        {
                            e.HasMorePages = true;
                            return;
                        }

                        var p = payments[payIndex];
                        cx = x;
                        g.DrawString(p.PaymentDate.ToString("dd/MM/yyyy hh:mm:ss tt"), fTblRow, Brushes.Black, new RectangleF(cx, y, colW[0] - 4, 18), sfLeft); cx += colW[0];
                        g.DrawString(p.PaymentMethod, fTblRow, Brushes.Black, new RectangleF(cx, y, colW[1] - 4, 18), sfLeft); cx += colW[1];
                        g.DrawString(string.IsNullOrWhiteSpace(p.Reference) ? "—" : p.Reference, fTblRow, Brushes.Black, new RectangleF(cx, y, colW[2] - 4, 18), sfLeft); cx += colW[2];
                        g.DrawString(p.PaidByName, fTblRow, Brushes.Black, new RectangleF(cx, y, colW[3] - 4, 18), sfLeft); cx += colW[3];
                        g.DrawString(string.IsNullOrWhiteSpace(p.Notes) ? "—" : p.Notes, fTblRow, Brushes.Black, new RectangleF(cx, y, colW[4] - 4, 18), sfLeft); cx += colW[4];
                        g.DrawString($"{cur} {p.Amount:N2}", fBold, Brushes.Black, new RectangleF(cx, y, colW[5] - 4, 18), sfRight);
                        y += 20;
                        payIndex++;
                    }
                }

                y += 6;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 8;

                g.DrawString($"Movimientos registrados: {payments.Count}", fBold, Brushes.Black, x, y);
                g.DrawString($"Total Factura: {cur} {payable.TotalAmount:N2}", fBold, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                y += 18;
                g.DrawString($"Total Abonado: {cur} {payable.PaidAmount:N2}", fBold, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                y += 18;
                g.DrawString($"SALDO PENDIENTE: {cur} {payable.Balance:N2}", fSub, Brushes.Black, new RectangleF(x, y, w, 20), sfRight);
                y += 50;

                float sigW = 220f;
                g.DrawLine(penBlack, x + 30, y, x + 30 + sigW, y);
                g.DrawLine(penBlack, x + w - sigW - 30, y, x + w - 30, y);
                y += 5;
                g.DrawString("Recibido / Proveedor", fDate, Brushes.Black, new RectangleF(x + 30, y, sigW, 16), sfCenter);
                g.DrawString("Autorizado / Administración", fDate, Brushes.Black, new RectangleF(x + w - sigW - 30, y, sigW, 16), sfCenter);

                e.HasMorePages = false;
            };

            ShowPreview(doc, $"{mainTitle} — {inv}");
        }

        public static void PreviewSupplierStatement(
            string supplierName,
            string branch,
            string statusFilter,
            List<SupplierPayableDto> rows)
        {
            var doc = new PrintDocument();
            doc.DocumentName = $"Estado_Cuenta_{supplierName}_{branch}";
            doc.DefaultPageSettings.Landscape = true;
            doc.DefaultPageSettings.Margins = new Margins(45, 45, 40, 45);

            int rowIdx = 0;

            doc.PrintPage += (s, e) =>
            {
                if (e.Graphics == null) return;
                Graphics g = e.Graphics;
                Rectangle bounds = e.MarginBounds;
                float x = bounds.Left;
                float y = bounds.Top;
                float w = bounds.Width;

                string cur = Database.DbConfig.CurrencySymbol;
                string brand = string.IsNullOrWhiteSpace(Database.AppConfig.Current.BusinessName)
                    ? "FARMACIA SOLEI"
                    : Database.AppConfig.Current.BusinessName.Trim().ToUpperInvariant();

                using var fBrand = new Font("Arial", 13f, FontStyle.Bold);
                using var fTitle = new Font("Arial", 15f, FontStyle.Bold);
                using var fSub = new Font("Arial", 10f, FontStyle.Bold);
                using var fDate = new Font("Arial", 8.5f, FontStyle.Regular);
                using var fBold = new Font("Arial", 9f, FontStyle.Bold);
                using var fReg = new Font("Arial", 9f, FontStyle.Regular);
                using var fTblHdr = new Font("Arial", 8.2f, FontStyle.Bold);
                using var fTblRow = new Font("Arial", 8.2f, FontStyle.Regular);
                using var penBlack = new Pen(Color.Black, 1f);

                var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
                var sfRight = new StringFormat { Alignment = StringAlignment.Far };
                var sfLeft = new StringFormat { Alignment = StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter };

                if (rowIdx == 0)
                {
                    g.DrawString(brand, fBrand, Brushes.Black, x, y);
                    g.DrawString("ESTADO DE CUENTA DE PROVEEDORES", fTitle, Brushes.Black, new RectangleF(x, y, w, 25), sfCenter);
                    g.DrawString($"Filtro: {statusFilter.ToUpperInvariant()}", fSub, Brushes.Black, new RectangleF(x, y + 23, w, 18), sfCenter);
                    g.DrawString($"Fecha impresión: {DateTime.Now:dd/MM/yyyy hh:mm:ss tt}", fDate, Brushes.Black, new RectangleF(x, y, w, 20), sfRight);
                    y += 55;

                    g.DrawString($"Sucursal:          {branch}", fReg, Brushes.Black, x, y);
                    g.DrawString($"Proveedor: {supplierName}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 18;

                    g.DrawString($"Facturas en reporte: {rows.Count}", fReg, Brushes.Black, x, y);
                    g.DrawString($"Usuario: {AuthService.CurrentUser?.DisplayName ?? "Sistema"}", fReg, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                    y += 28;
                }

                float[] colW = { w * 0.08f, w * 0.12f, w * 0.22f, w * 0.11f, w * 0.10f, w * 0.10f, w * 0.09f, w * 0.09f, w * 0.09f };
                string[] hdrs = { "Entrada", "Factura", "Proveedor", "Emisión", "Vence", "Estado", "Total", "Abonado", "Saldo" };

                g.DrawLine(penBlack, x, y, x + w, y);
                y += 5;

                float cx = x;
                for (int i = 0; i < hdrs.Length; i++)
                {
                    var rect = new RectangleF(cx, y, colW[i] - 4, 18);
                    g.DrawString(hdrs[i], fTblHdr, Brushes.Black, rect, i >= 6 ? sfRight : sfLeft);
                    cx += colW[i];
                }
                y += 20;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 6;

                while (rowIdx < rows.Count)
                {
                    if (y + 22 > bounds.Bottom - 120)
                    {
                        e.HasMorePages = true;
                        return;
                    }

                    var r = rows[rowIdx];
                    string st = r.IsOverdue ? "Vencida" : r.DisplayStatus;
                    string inv = string.IsNullOrWhiteSpace(r.InvoiceNumber) ? "—" : r.InvoiceNumber;

                    cx = x;
                    g.DrawString($"#{r.EntryId}", fTblRow, Brushes.Black, new RectangleF(cx, y, colW[0] - 4, 18), sfLeft); cx += colW[0];
                    g.DrawString(inv, fTblRow, Brushes.Black, new RectangleF(cx, y, colW[1] - 4, 18), sfLeft); cx += colW[1];
                    g.DrawString(r.SupplierName, fTblRow, Brushes.Black, new RectangleF(cx, y, colW[2] - 4, 18), sfLeft); cx += colW[2];
                    g.DrawString(r.EntryDate.ToString("dd/MM/yyyy"), fTblRow, Brushes.Black, new RectangleF(cx, y, colW[3] - 4, 18), sfLeft); cx += colW[3];
                    g.DrawString(r.DueDate?.ToString("dd/MM/yyyy") ?? "—", fTblRow, Brushes.Black, new RectangleF(cx, y, colW[4] - 4, 18), sfLeft); cx += colW[4];
                    g.DrawString(st, fTblRow, Brushes.Black, new RectangleF(cx, y, colW[5] - 4, 18), sfLeft); cx += colW[5];
                    g.DrawString($"{cur} {r.TotalAmount:N2}", fTblRow, Brushes.Black, new RectangleF(cx, y, colW[6] - 4, 18), sfRight); cx += colW[6];
                    g.DrawString($"{cur} {r.PaidAmount:N2}", fTblRow, Brushes.Black, new RectangleF(cx, y, colW[7] - 4, 18), sfRight); cx += colW[7];
                    g.DrawString($"{cur} {r.Balance:N2}", fBold, Brushes.Black, new RectangleF(cx, y, colW[8] - 4, 18), sfRight);
                    y += 19;
                    rowIdx++;
                }

                decimal sumTotal = 0m, sumPaid = 0m, sumBal = 0m, sumOverdue = 0m;
                foreach (var r in rows)
                {
                    sumTotal += r.TotalAmount;
                    sumPaid += r.PaidAmount;
                    sumBal += r.Balance;
                    if (r.IsOverdue) sumOverdue += r.Balance;
                }

                y += 6;
                g.DrawLine(penBlack, x, y, x + w, y);
                y += 8;

                g.DrawString($"Saldo Vencido: {cur} {sumOverdue:N2}", fBold, Brushes.Black, x, y);
                g.DrawString($"Total Facturado: {cur} {sumTotal:N2}", fBold, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                y += 18;
                g.DrawString($"Total Abonado: {cur} {sumPaid:N2}", fBold, Brushes.Black, new RectangleF(x, y, w, 18), sfRight);
                y += 18;
                g.DrawString($"SALDO PENDIENTE TOTAL: {cur} {sumBal:N2}", fSub, Brushes.Black, new RectangleF(x, y, w, 20), sfRight);
                y += 50;

                float sigW = 220f;
                g.DrawLine(penBlack, x + 30, y, x + 30 + sigW, y);
                g.DrawLine(penBlack, x + w - sigW - 30, y, x + w - 30, y);
                y += 5;
                g.DrawString("Elaborado Por", fDate, Brushes.Black, new RectangleF(x + 30, y, sigW, 16), sfCenter);
                g.DrawString("Autorizado Por", fDate, Brushes.Black, new RectangleF(x + w - sigW - 30, y, sigW, 16), sfCenter);

                e.HasMorePages = false;
            };

            ShowPreview(doc, $"Estado de Cuenta — {supplierName}");
        }
    }
}
