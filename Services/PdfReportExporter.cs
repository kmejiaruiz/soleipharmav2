using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Windows.Forms;
using SoleipharmaWin.Database;

namespace SoleipharmaWin.Services
{
    public static class PdfReportExporter
    {
        public static void ShowPreview(DataGridView dgv, string title, string branch, string? summaryLine = null)
        {
            if (dgv.Rows.Count == 0)
            {
                MessageBox.Show("No hay datos para generar el reporte.", "Sin Datos", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var doc = BuildDocument(dgv, title, branch, summaryLine);
            using var prev = new PrintPreviewDialog
            {
                Document = doc,
                Width = 980,
                Height = 720,
                Text = $"Vista Previa — {title}"
            };
            prev.ShowDialog();
        }

        public static void ExportPdf(DataGridView dgv, string title, string branch, string defaultFileName, string? summaryLine = null)
        {
            if (dgv.Rows.Count == 0)
            {
                MessageBox.Show("No hay datos para exportar a PDF.", "Sin Datos", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string? pdfPrinter = PrinterSettings.InstalledPrinters
                .Cast<string>()
                .FirstOrDefault(p => p.Contains("PDF", StringComparison.OrdinalIgnoreCase));

            using var doc = BuildDocument(dgv, title, branch, summaryLine);

            if (!string.IsNullOrEmpty(pdfPrinter))
            {
                using var sfd = new SaveFileDialog
                {
                    Title = "Guardar reporte en PDF",
                    Filter = "Documento PDF (*.pdf)|*.pdf",
                    FileName = $"{defaultFileName}_{DateTime.Now:yyyyMMdd_HHmm}.pdf"
                };
                if (sfd.ShowDialog() != DialogResult.OK) return;

                doc.PrinterSettings.PrinterName = pdfPrinter;
                doc.PrinterSettings.PrintToFile = true;
                doc.PrinterSettings.PrintFileName = sfd.FileName;
                doc.Print();

                MessageBox.Show($"Reporte PDF guardado en:\n{sfd.FileName}", "PDF Generado", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                using var pd = new PrintDialog { Document = doc };
                if (pd.ShowDialog() == DialogResult.OK)
                    doc.Print();
            }
        }

        private static PrintDocument BuildDocument(DataGridView dgv, string title, string branch, string? summaryLine)
        {
            var visibleCols = dgv.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).ToList();
            int rowIndex = 0;
            int pageNum = 0;

            var doc = new PrintDocument
            {
                DocumentName = title,
                DefaultPageSettings = { Landscape = visibleCols.Count > 6 }
            };

            doc.PrintPage += (s, e) =>
            {
                pageNum++;
                var g = e.Graphics!;
                var bounds = e.MarginBounds;
                int y = bounds.Top;

                string brand = string.IsNullOrWhiteSpace(AppConfig.Current.BusinessName)
                    ? "SOLEIPHARMA"
                    : AppConfig.Current.BusinessName.Trim().ToUpperInvariant();

                using var fBrand = new Font("Segoe UI", 13f, FontStyle.Bold);
                using var fTitle = new Font("Segoe UI", 11f, FontStyle.Bold);
                using var fMeta = new Font("Segoe UI", 8.5f);
                using var fHeader = new Font("Segoe UI", 8f, FontStyle.Bold);
                using var fCell = new Font("Segoe UI", 8f);
                using var brHeaderBg = new SolidBrush(Color.FromArgb(241, 245, 249));
                using var penGrid = new Pen(Color.FromArgb(203, 213, 225));

                g.DrawString(brand, fBrand, Brushes.Black, bounds.Left, y);

                if (!string.IsNullOrWhiteSpace(AppConfig.Current.BusinessLogoPath) && System.IO.File.Exists(AppConfig.Current.BusinessLogoPath))
                {
                    try
                    {
                        using var logoImg = Image.FromFile(AppConfig.Current.BusinessLogoPath);
                        int maxH = 52;
                        int logoW = Math.Max(20, (int)Math.Round(logoImg.Width * (maxH / (double)Math.Max(1, logoImg.Height))));
                        logoW = Math.Min(logoW, 130);
                        g.DrawImage(logoImg, bounds.Right - logoW, bounds.Top, logoW, maxH);
                    }
                    catch { }
                }

                y += 22;

                g.DrawString($"{title}  —  Sucursal: {branch}", fTitle, Brushes.DimGray, bounds.Left, y);
                y += 20;

                string meta = $"Generado: {DateTime.Now:dd/MM/yyyy HH:mm}";
                if (!string.IsNullOrWhiteSpace(AppConfig.Current.BusinessRuc))
                    meta += $"  |  RUC: {AppConfig.Current.BusinessRuc}";
                if (!string.IsNullOrWhiteSpace(AppConfig.Current.BusinessAsfc))
                    meta += $"  |  ASFC: {AppConfig.Current.BusinessAsfc}";
                g.DrawString(meta, fMeta, Brushes.Gray, bounds.Left, y);
                y += 18;

                g.DrawLine(Pens.DarkGray, bounds.Left, y, bounds.Right, y);
                y += 6;

                float totalWeight = Math.Max(1f, visibleCols.Sum(c => Math.Max(10f, c.FillWeight)));
                var colWidths = visibleCols.Select(c => (Math.Max(10f, c.FillWeight) / totalWeight) * bounds.Width).ToArray();

                // Encabezado de tabla
                int headerH = 24;
                g.FillRectangle(brHeaderBg, bounds.Left, y, bounds.Width, headerH);
                g.DrawRectangle(penGrid, bounds.Left, y, bounds.Width, headerH);

                float x = bounds.Left;
                for (int i = 0; i < visibleCols.Count; i++)
                {
                    g.DrawString(visibleCols[i].HeaderText, fHeader, Brushes.Black,
                        new RectangleF(x + 3, y + 4, colWidths[i] - 6, headerH - 6),
                        new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                    x += colWidths[i];
                }
                y += headerH;

                int rowH = 20;
                while (rowIndex < dgv.Rows.Count)
                {
                    if (y + rowH > bounds.Bottom - 36)
                    {
                        DrawFooter(g, bounds, pageNum, null, fMeta);
                        e.HasMorePages = true;
                        return;
                    }

                    var row = dgv.Rows[rowIndex];
                    if (rowIndex % 2 == 1)
                    {
                        using var altBg = new SolidBrush(Color.FromArgb(248, 250, 252));
                        g.FillRectangle(altBg, bounds.Left, y, bounds.Width, rowH);
                    }
                    g.DrawRectangle(penGrid, bounds.Left, y, bounds.Width, rowH);

                    x = bounds.Left;
                    for (int i = 0; i < visibleCols.Count; i++)
                    {
                        string val = row.Cells[visibleCols[i].Index].Value?.ToString() ?? "";
                        g.DrawString(val, fCell, Brushes.Black,
                            new RectangleF(x + 3, y + 3, colWidths[i] - 6, rowH - 4),
                            new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                        x += colWidths[i];
                    }

                    y += rowH;
                    rowIndex++;
                }

                DrawFooter(g, bounds, pageNum, summaryLine, fMeta);
                e.HasMorePages = false;
            };

            return doc;
        }

        private static void DrawFooter(Graphics g, Rectangle bounds, int pageNum, string? summaryLine, Font fMeta)
        {
            if (!string.IsNullOrWhiteSpace(summaryLine))
                g.DrawString(summaryLine, new Font("Segoe UI", 8.5f, FontStyle.Bold), Brushes.Black, bounds.Left, bounds.Bottom - 26);

            g.DrawString($"Página {pageNum}", fMeta, Brushes.Gray,
                new RectangleF(bounds.Left, bounds.Bottom - 12, bounds.Width, 16),
                new StringFormat { Alignment = StringAlignment.Far });
        }
    }
}
