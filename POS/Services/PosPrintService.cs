using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SoleipharmaWin.Database;

namespace SoleipharmaPOS.Services
{
    public class PosReturnReceiptDto
    {
        public long ReturnId { get; set; }
        public long OrderId { get; set; }
        public string Branch { get; set; } = string.Empty;
        public string CashierName { get; set; } = string.Empty;
        public string AuthorizedByName { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public List<PosCartItem> Items { get; set; } = new();
        public decimal TotalReturned { get; set; }
    }

    public static class PosPrintService
    {
        public static void PreviewSaleTicket(PosOrderSummaryDto order, List<PosOrderItemDto> items)
        {
            var doc = new PrintDocument();
            doc.DocumentName = $"Ticket_Venta_{order.OrderId}";
            doc.DefaultPageSettings.PaperSize = new PaperSize("Ticket80mm", 315, 900);
            doc.DefaultPageSettings.Margins = new Margins(12, 12, 12, 12);

            doc.PrintPage += (_, e) =>
            {
                if (e.Graphics == null) return;
                var g = e.Graphics;
                float x = e.MarginBounds.Left;
                float y = e.MarginBounds.Top;
                float w = e.MarginBounds.Width;

                using var fBrand = new Font("Arial", 10.5f, FontStyle.Bold);
                using var fBold = new Font("Arial", 8.2f, FontStyle.Bold);
                using var fReg = new Font("Arial", 8f, FontStyle.Regular);
                using var fBig = new Font("Arial", 10f, FontStyle.Bold);
                using var penDash = new Pen(Color.Black, 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };

                var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
                var sfRight = new StringFormat { Alignment = StringAlignment.Far };
                var cur = DbConfig.CurrencySymbol;
                var biz = string.IsNullOrWhiteSpace(AppConfig.Current.BusinessName) ? "SOLEIPHARMA" : AppConfig.Current.BusinessName.Trim();

                g.DrawString(biz, fBrand, Brushes.Black, new RectangleF(x, y, w, 18), sfCenter);
                y += 18;
                if (!string.IsNullOrWhiteSpace(AppConfig.Current.BusinessRuc))
                {
                    g.DrawString($"RUC: {AppConfig.Current.BusinessRuc}", fReg, Brushes.Black, new RectangleF(x, y, w, 14), sfCenter);
                    y += 14;
                }
                if (!string.IsNullOrWhiteSpace(AppConfig.Current.BusinessPhone))
                {
                    g.DrawString($"Tel: {AppConfig.Current.BusinessPhone}", fReg, Brushes.Black, new RectangleF(x, y, w, 14), sfCenter);
                    y += 14;
                }
                g.DrawString($"Sucursal: {order.Branch}", fBold, Brushes.Black, new RectangleF(x, y, w, 15), sfCenter);
                y += 18;

                g.DrawLine(penDash, x, y, x + w, y);
                y += 6;

                g.DrawString($"FACTURA POS #{order.OrderId}", fBold, Brushes.Black, x, y);
                y += 14;
                g.DrawString($"Fecha: {order.CreatedAt:dd/MM/yyyy HH:mm}", fReg, Brushes.Black, x, y);
                y += 14;
                g.DrawString($"Cajero: {order.CashierName}", fReg, Brushes.Black, x, y);
                y += 14;
                g.DrawString($"Estado: {order.Status.ToUpper()}", fReg, Brushes.Black, x, y);
                y += 16;

                g.DrawLine(penDash, x, y, x + w, y);
                y += 6;

                g.DrawString("CANT  DESCRIPCION", fBold, Brushes.Black, x, y);
                g.DrawString("IMPORTE", fBold, Brushes.Black, new RectangleF(x, y, w, 14), sfRight);
                y += 15;

                decimal totalTax = 0m;
                foreach (var it in items)
                {
                    decimal lineTot = it.LineTotal;
                    decimal lineTax = it.TaxPercent > 0
                        ? Math.Round(lineTot - (lineTot / (1m + (it.TaxPercent / 100m))), 2)
                        : 0m;
                    totalTax += lineTax;

                    string name = it.ProductName.Length > 26 ? it.ProductName[..26] : it.ProductName;
                    g.DrawString($"{it.Quantity}x {name}", fReg, Brushes.Black, x, y);
                    g.DrawString($"{cur} {lineTot:N2}", fReg, Brushes.Black, new RectangleF(x, y, w, 14), sfRight);
                    y += 14;
                }

                y += 4;
                g.DrawLine(penDash, x, y, x + w, y);
                y += 6;

                decimal subtotal = order.Total - totalTax;
                DrawKeyVal(g, fReg, x, ref y, w, "Subtotal:", $"{cur} {subtotal:N2}", sfRight);
                if (order.DiscountAmount > 0)
                    DrawKeyVal(g, fReg, x, ref y, w, "Descuento aplicado:", $"-{cur} {order.DiscountAmount:N2}", sfRight);
                DrawKeyVal(g, fReg, x, ref y, w, "IVA:", $"{cur} {totalTax:N2}", sfRight);
                DrawKeyVal(g, fBig, x, ref y, w, "TOTAL FACTURADO:", $"{cur} {order.Total:N2}", sfRight);
                y += 4;
                DrawKeyVal(g, fReg, x, ref y, w, $"Pago ({order.PaymentMethod.ToUpper()}):", $"{cur} {order.AmountPaid:N2}", sfRight);
                DrawKeyVal(g, fBold, x, ref y, w, "Cambio / Vuelto:", $"{cur} {order.ChangeGiven:N2}", sfRight);

                y += 10;
                g.DrawLine(penDash, x, y, x + w, y);
                y += 8;
                g.DrawString("¡Gracias por su compra!", fBold, Brushes.Black, new RectangleF(x, y, w, 16), sfCenter);
                e.HasMorePages = false;
            };

            ShowPreview(doc, $"Ticket Factura #{order.OrderId}");
        }

        public static void PreviewReturnVouchers(PosReturnReceiptDto receipt)
        {
            var doc = new PrintDocument();
            doc.DocumentName = $"Devolucion_POS_{receipt.ReturnId}_Fac_{receipt.OrderId}";
            doc.DefaultPageSettings.PaperSize = new PaperSize("Ticket80mm", 315, 820);
            doc.DefaultPageSettings.Margins = new Margins(12, 12, 12, 12);

            string[] copyLabels =
            {
                "VOUCHER 1/3 — ORIGINAL CLIENTE",
                "VOUCHER 2/3 — COPIA CAJA / CONTABILIDAD",
                "VOUCHER 3/3 — COPIA ARCHIVO / INVENTARIO"
            };
            int pageIdx = 0;

            doc.PrintPage += (_, e) =>
            {
                if (e.Graphics == null) return;
                var g = e.Graphics;
                float x = e.MarginBounds.Left;
                float y = e.MarginBounds.Top;
                float w = e.MarginBounds.Width;

                using var fBrand = new Font("Arial", 10.5f, FontStyle.Bold);
                using var fTitle = new Font("Arial", 9.5f, FontStyle.Bold);
                using var fBold = new Font("Arial", 8.2f, FontStyle.Bold);
                using var fReg = new Font("Arial", 8f, FontStyle.Regular);
                using var fBig = new Font("Arial", 10f, FontStyle.Bold);
                using var penDash = new Pen(Color.Black, 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };

                var sfCenter = new StringFormat { Alignment = StringAlignment.Center };
                var sfRight = new StringFormat { Alignment = StringAlignment.Far };
                var cur = DbConfig.CurrencySymbol;
                var biz = string.IsNullOrWhiteSpace(AppConfig.Current.BusinessName) ? "SOLEIPHARMA" : AppConfig.Current.BusinessName.Trim();

                g.DrawString(biz, fBrand, Brushes.Black, new RectangleF(x, y, w, 18), sfCenter);
                y += 18;
                g.DrawString("COMPROBANTE DE DEVOLUCIÓN", fTitle, Brushes.Black, new RectangleF(x, y, w, 16), sfCenter);
                y += 16;
                g.DrawString(copyLabels[pageIdx], fBold, Brushes.Black, new RectangleF(x, y, w, 15), sfCenter);
                y += 18;

                g.DrawLine(penDash, x, y, x + w, y);
                y += 6;

                g.DrawString($"Devolución #{receipt.ReturnId}  |  Factura #{receipt.OrderId}", fBold, Brushes.Black, x, y);
                y += 14;
                g.DrawString($"Sucursal: {receipt.Branch}", fReg, Brushes.Black, x, y);
                y += 14;
                g.DrawString($"Fecha: {receipt.CreatedAt:dd/MM/yyyy HH:mm}", fReg, Brushes.Black, x, y);
                y += 14;
                g.DrawString($"Cajero: {receipt.CashierName}", fReg, Brushes.Black, x, y);
                y += 14;
                g.DrawString($"Autoriza: {receipt.AuthorizedByName}", fReg, Brushes.Black, x, y);
                y += 16;

                g.DrawLine(penDash, x, y, x + w, y);
                y += 6;

                g.DrawString("CANT  ARTÍCULO DEVUELTO", fBold, Brushes.Black, x, y);
                g.DrawString("MONTO", fBold, Brushes.Black, new RectangleF(x, y, w, 14), sfRight);
                y += 15;

                foreach (var it in receipt.Items)
                {
                    string name = it.ProductName.Length > 25 ? it.ProductName[..25] : it.ProductName;
                    g.DrawString($"{it.Quantity}x {name}", fReg, Brushes.Black, x, y);
                    g.DrawString($"{cur} {it.LineTotal:N2}", fReg, Brushes.Black, new RectangleF(x, y, w, 14), sfRight);
                    y += 14;
                }

                y += 4;
                g.DrawLine(penDash, x, y, x + w, y);
                y += 6;
                DrawKeyVal(g, fBig, x, ref y, w, "TOTAL DEVUELTO:", $"{cur} {receipt.TotalReturned:N2}", sfRight);

                y += 28;
                g.DrawLine(Pens.Black, x, y, x + 130, y);
                g.DrawLine(Pens.Black, x + w - 130, y, x + w, y);
                y += 4;
                g.DrawString("Firma Cajero", fReg, Brushes.Black, x + 28, y);
                g.DrawString("Firma Autoriza / Cliente", fReg, Brushes.Black, x + w - 122, y);

                pageIdx++;
                e.HasMorePages = pageIdx < copyLabels.Length;
            };

            ShowPreview(doc, $"Comprobante de Devolución #{receipt.ReturnId} (3 Vouchers)");
        }

        private static void DrawKeyVal(Graphics g, Font font, float x, ref float y, float w, string key, string val, StringFormat sfRight)
        {
            g.DrawString(key, font, Brushes.Black, x, y);
            g.DrawString(val, font, Brushes.Black, new RectangleF(x, y, w, 16), sfRight);
            y += font.Height + 3;
        }

        private static void ShowPreview(PrintDocument doc, string title)
        {
            using var preview = new PrintPreviewDialog
            {
                Document = doc,
                Text = $"Vista Previa — {title}",
                Width = 820,
                Height = 680,
                StartPosition = FormStartPosition.CenterScreen
            };
            preview.ShowDialog();
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        private class DOCINFOA
        {
            [MarshalAs(UnmanagedType.LPStr)] public string pDocName = "Apertura Gaveta POS";
            [MarshalAs(UnmanagedType.LPStr)] public string? pOutputFile = null;
            [MarshalAs(UnmanagedType.LPStr)] public string pDataType = "RAW";
        }

        [DllImport("winspool.Drv", EntryPoint = "OpenPrinterA", SetLastError = true, CharSet = CharSet.Ansi, ExactSpelling = true)]
        private static extern bool OpenPrinter([MarshalAs(UnmanagedType.LPStr)] string szPrinter, out IntPtr hPrinter, IntPtr pd);

        [DllImport("winspool.Drv", EntryPoint = "ClosePrinter", SetLastError = true, ExactSpelling = true)]
        private static extern bool ClosePrinter(IntPtr hPrinter);

        [DllImport("winspool.Drv", EntryPoint = "StartDocPrinterA", SetLastError = true, CharSet = CharSet.Ansi, ExactSpelling = true)]
        private static extern bool StartDocPrinter(IntPtr hPrinter, int level, [In, MarshalAs(UnmanagedType.LPStruct)] DOCINFOA di);

        [DllImport("winspool.Drv", EntryPoint = "EndDocPrinter", SetLastError = true, ExactSpelling = true)]
        private static extern bool EndDocPrinter(IntPtr hPrinter);

        [DllImport("winspool.Drv", EntryPoint = "StartPagePrinter", SetLastError = true, ExactSpelling = true)]
        private static extern bool StartPagePrinter(IntPtr hPrinter);

        [DllImport("winspool.Drv", EntryPoint = "EndPagePrinter", SetLastError = true, ExactSpelling = true)]
        private static extern bool EndPagePrinter(IntPtr hPrinter);

        [DllImport("winspool.Drv", EntryPoint = "WritePrinter", SetLastError = true, ExactSpelling = true)]
        private static extern bool WritePrinter(IntPtr hPrinter, IntPtr pBytes, int dwCount, out int dwWritten);

        public static bool OpenCashDrawer(string? printerName = null)
        {
            try
            {
                if (!AppConfig.Current.AutoOpenCashDrawer) return false;

                string target = !string.IsNullOrWhiteSpace(printerName)
                    ? printerName.Trim()
                    : (!string.IsNullOrWhiteSpace(AppConfig.Current.PosPrinterName)
                        ? AppConfig.Current.PosPrinterName.Trim()
                        : new PrinterSettings().PrinterName);

                if (string.IsNullOrWhiteSpace(target)) return false;

                // Comando estándar ESC/POS para pin 2 y pin 5 de gaveta RJ11
                byte[] cmd = { 0x1B, 0x70, 0x00, 0x19, 0xFA, 0x1B, 0x70, 0x01, 0x19, 0xFA };
                IntPtr pUnmanagedBytes = Marshal.AllocCoTaskMem(cmd.Length);
                try
                {
                    Marshal.Copy(cmd, 0, pUnmanagedBytes, cmd.Length);
                    if (!OpenPrinter(target, out IntPtr hPrinter, IntPtr.Zero))
                        return false;
                    try
                    {
                        var di = new DOCINFOA();
                        if (!StartDocPrinter(hPrinter, 1, di)) return false;
                        try
                        {
                            if (!StartPagePrinter(hPrinter)) return false;
                            try
                            {
                                return WritePrinter(hPrinter, pUnmanagedBytes, cmd.Length, out _);
                            }
                            finally
                            {
                                EndPagePrinter(hPrinter);
                            }
                        }
                        finally
                        {
                            EndDocPrinter(hPrinter);
                        }
                    }
                    finally
                    {
                        ClosePrinter(hPrinter);
                    }
                }
                finally
                {
                    Marshal.FreeCoTaskMem(pUnmanagedBytes);
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
