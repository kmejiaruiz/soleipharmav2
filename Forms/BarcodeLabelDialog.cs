using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Forms
{
    public class BarcodeLabelDialog : Form
    {
        private readonly Product _product;
        private NumericUpDown nudCount = null!;
        private NumericUpDown nudColumns = null!;
        private CheckBox chkShowPrice = null!;
        private CheckBox chkShowBrand = null!;
        private Panel pnlPreview = null!;

        // Tabla de patrones Code 39 (9 barras/espacios: 1=ancho, 0=angosto)
        private static readonly Dictionary<char, string> Code39Map = new()
        {
            ['0'] = "000110100", ['1'] = "100100001", ['2'] = "001100001", ['3'] = "101100000",
            ['4'] = "000110001", ['5'] = "100110000", ['6'] = "001110000", ['7'] = "000100101",
            ['8'] = "100100100", ['9'] = "001100100", ['A'] = "100001001", ['B'] = "001001001",
            ['C'] = "101001000", ['D'] = "000011001", ['E'] = "100011000", ['F'] = "001011000",
            ['G'] = "000001101", ['H'] = "100001100", ['I'] = "001001100", ['J'] = "000011100",
            ['K'] = "100000011", ['L'] = "001000011", ['M'] = "101000010", ['N'] = "000010011",
            ['O'] = "100010010", ['P'] = "001010010", ['Q'] = "000000111", ['R'] = "100000110",
            ['S'] = "001000110", ['T'] = "000010110", ['U'] = "110000001", ['V'] = "011000001",
            ['W'] = "111000000", ['X'] = "010010001", ['Y'] = "110010000", ['Z'] = "011010000",
            ['-'] = "010000101", ['.'] = "110000100", [' '] = "011000100", ['$'] = "010101000",
            ['/'] = "010100010", ['+'] = "010001010", ['%'] = "000101010", ['*'] = "010010100"
        };

        public BarcodeLabelDialog(Product product)
        {
            _product = product;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Text = $"Imprimir Etiquetas — {_product.Name}";
            this.ClientSize = new Size(460, 390);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            var lblQty = new Label { Text = "Cantidad de etiquetas:", Location = new Point(22, 18), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            nudCount = new NumericUpDown { Location = new Point(22, 40), Width = 195, Minimum = 1, Maximum = 500, Value = 12 };

            var lblCols = new Label { Text = "Etiquetas por fila:", Location = new Point(240, 18), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            nudColumns = new NumericUpDown { Location = new Point(240, 40), Width = 195, Minimum = 1, Maximum = 5, Value = 3 };

            chkShowPrice = new CheckBox { Text = "Incluir Precio de Venta", Location = new Point(22, 80), AutoSize = true, Checked = true };
            chkShowBrand = new CheckBox { Text = "Incluir Nombre del Negocio", Location = new Point(240, 80), AutoSize = true, Checked = true };

            var lblPrev = new Label { Text = "Vista previa de etiqueta:", Location = new Point(22, 114), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            pnlPreview = new Panel
            {
                Location = new Point(22, 138),
                Size = new Size(416, 165),
                BackColor = Color.FromArgb(248, 250, 252),
                BorderStyle = BorderStyle.FixedSingle
            };
            pnlPreview.Paint += (s, e) =>
            {
                var box = new Rectangle(68, 18, 280, 128);
                DrawLabel(e.Graphics, box);
            };

            chkShowPrice.CheckedChanged += (s, e) => pnlPreview.Invalidate();
            chkShowBrand.CheckedChanged += (s, e) => pnlPreview.Invalidate();

            var btnPreviewPrint = new Button
            {
                Text = "Vista Previa",
                Location = new Point(22, 326),
                Size = new Size(195, 40),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnPreviewPrint.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnPreviewPrint.Click += (s, e) => RunPrint(previewOnly: true);

            var btnPrint = new Button
            {
                Text = "Imprimir Etiquetas",
                Location = new Point(240, 326),
                Size = new Size(198, 40),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnPrint.FlatAppearance.BorderSize = 0;
            btnPrint.Click += (s, e) => RunPrint(previewOnly: false);

            this.Controls.AddRange(new Control[] {
                lblQty, nudCount, lblCols, nudColumns,
                chkShowPrice, chkShowBrand, lblPrev, pnlPreview,
                btnPreviewPrint, btnPrint
            });
        }

        private string GetBarcodeValue()
        {
            string raw = string.IsNullOrWhiteSpace(_product.Barcode)
                ? $"PROD{_product.Id}"
                : _product.Barcode.Trim().ToUpperInvariant();
            return raw;
        }

        private void DrawLabel(Graphics g, Rectangle rect)
        {
            g.FillRectangle(Brushes.White, rect);
            g.DrawRectangle(Pens.LightGray, rect);

            int y = rect.Top + 6;
            string brand = string.IsNullOrWhiteSpace(AppConfig.Current.BusinessName)
                ? "SOLEIPHARMA"
                : AppConfig.Current.BusinessName.Trim().ToUpperInvariant();

            if (chkShowBrand.Checked)
            {
                using var fBrand = new Font("Segoe UI", 7.5f, FontStyle.Bold);
                g.DrawString(brand, fBrand, Brushes.DimGray, new RectangleF(rect.Left + 6, y, rect.Width - 12, 14),
                    new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter });
                y += 14;
            }

            using (var fName = new Font("Segoe UI", 8.5f, FontStyle.Bold))
            {
                g.DrawString(_product.Name, fName, Brushes.Black, new RectangleF(rect.Left + 6, y, rect.Width - 12, 18),
                    new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                y += 19;
            }

            string code = GetBarcodeValue();
            int barHeight = chkShowPrice.Checked ? 38 : 50;
            DrawCode39(g, code, new Rectangle(rect.Left + 14, y, rect.Width - 28, barHeight));
            y += barHeight + 3;

            using (var fCode = new Font("Consolas", 8f))
            {
                g.DrawString(code, fCode, Brushes.Black, new RectangleF(rect.Left + 6, y, rect.Width - 12, 14),
                    new StringFormat { Alignment = StringAlignment.Center });
                y += 15;
            }

            if (chkShowPrice.Checked)
            {
                using var fPrice = new Font("Segoe UI", 10.5f, FontStyle.Bold);
                g.DrawString($"{DbConfig.CurrencySymbol} {_product.Price:N2}", fPrice, Brushes.Black,
                    new RectangleF(rect.Left + 6, y, rect.Width - 12, 20),
                    new StringFormat { Alignment = StringAlignment.Center });
            }
        }

        private static void DrawCode39(Graphics g, string text, Rectangle area)
        {
            string encoded = $"*{text}*";
            var widths = new List<(bool isBar, int units)>();
            foreach (char ch in encoded)
            {
                if (!Code39Map.TryGetValue(ch, out string? pattern))
                    pattern = Code39Map['-'];
                for (int i = 0; i < pattern.Length; i++)
                {
                    bool isBar = (i % 2 == 0);
                    int units = pattern[i] == '1' ? 3 : 1;
                    widths.Add((isBar, units));
                }
                widths.Add((false, 1)); // espacio entre caracteres
            }

            int totalUnits = 0;
            foreach (var w in widths) totalUnits += w.units;
            if (totalUnits <= 0) return;

            float unitWidth = Math.Max(1f, (float)area.Width / totalUnits);
            float totalWidth = totalUnits * unitWidth;
            float x = area.Left + Math.Max(0, (area.Width - totalWidth) / 2f);

            foreach (var (isBar, units) in widths)
            {
                float w = units * unitWidth;
                if (isBar)
                    g.FillRectangle(Brushes.Black, x, area.Top, w, area.Height);
                x += w;
            }
        }

        private void RunPrint(bool previewOnly)
        {
            int total = (int)nudCount.Value;
            int cols = (int)nudColumns.Value;
            int printed = 0;

            using var doc = new PrintDocument { DocumentName = $"Etiquetas_{_product.Name}" };
            doc.PrintPage += (s, e) =>
            {
                var bounds = e.MarginBounds;
                int gap = 10;
                int labelW = Math.Max(140, (bounds.Width - gap * (cols - 1)) / cols);
                int labelH = 128;

                int col = 0;
                int x = bounds.Left;
                int y = bounds.Top;

                while (printed < total)
                {
                    if (y + labelH > bounds.Bottom)
                    {
                        e.HasMorePages = true;
                        return;
                    }

                    DrawLabel(e.Graphics!, new Rectangle(x, y, labelW, labelH));
                    printed++;
                    col++;
                    if (col >= cols)
                    {
                        col = 0;
                        x = bounds.Left;
                        y += labelH + gap;
                    }
                    else
                    {
                        x += labelW + gap;
                    }
                }
                e.HasMorePages = false;
            };

            if (previewOnly)
            {
                using var prev = new PrintPreviewDialog { Document = doc, Width = 900, Height = 680 };
                prev.ShowDialog();
            }
            else
            {
                using var pd = new PrintDialog { Document = doc };
                if (pd.ShowDialog() == DialogResult.OK)
                    doc.Print();
            }
        }
    }
}
