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
    }
}
