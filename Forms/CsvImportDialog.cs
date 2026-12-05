using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Forms
{
    public class CsvImportDialog : Form
    {
        private readonly string _branch;
        private readonly BranchService _branchService = new();
        private readonly CatalogService _catalogService = new();
        private readonly List<ImportRow> _rows = new();

        private DataGridView dgv = null!;
        private Label lblSummary = null!;
        private Button btnImport = null!;

        private class ImportRow
        {
            public string Barcode { get; set; } = "";
            public string Name { get; set; } = "";
            public string Description { get; set; } = "";
            public string Category { get; set; } = "";
            public string Brand { get; set; } = "";
            public string SupplierName { get; set; } = "";
            public long? SupplierId { get; set; }
            public decimal Cost { get; set; }
            public decimal Tax { get; set; }
            public decimal Utility { get; set; }
            public decimal Price { get; set; }
            public int MinStock { get; set; }
            public string PurchaseUnit { get; set; } = "Unidad";
            public int ConversionFactor { get; set; } = 1;
            public string Status { get; set; } = "Listo";
            public bool Valid { get; set; }
        }

        public CsvImportDialog(string branch)
        {
            _branch = branch;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Text = $"Importación Masiva de Productos (CSV / Excel) — {_branch}";
            this.Size = new Size(920, 560);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MinimizeBox = false;
            this.BackColor = Color.FromArgb(248, 250, 252);
            this.Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 52,
                BackColor = Color.White,
                Padding = new Padding(12, 10, 12, 8),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };

            var btnTemplate = new Button
            {
                Text = "Descargar Plantilla CSV",
                AutoSize = true,
                MinimumSize = new Size(165, 32),
                Padding = new Padding(10, 0, 10, 0),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 8, 0)
            };
            btnTemplate.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnTemplate.Click += (s, e) => SaveTemplate();

            var btnLoad = new Button
            {
                Text = "Seleccionar Archivo CSV...",
                AutoSize = true,
                MinimumSize = new Size(180, 32),
                Padding = new Padding(10, 0, 10, 0),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 8, 0)
            };
            btnLoad.FlatAppearance.BorderSize = 0;
            btnLoad.Click += (s, e) => LoadCsvFile();

            btnImport = new Button
            {
                Text = "Importar Válidos",
                AutoSize = true,
                MinimumSize = new Size(155, 32),
                Padding = new Padding(10, 0, 10, 0),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Enabled = false
            };
            btnImport.FlatAppearance.BorderSize = 0;
            btnImport.Click += (s, e) => ExecuteImport();

            pnlTop.Controls.AddRange(new Control[] { btnTemplate, btnLoad, btnImport });

            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };
            dgv = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                ReadOnly = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 26 },
                Font = new Font("Segoe UI", 8.8f)
            };
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgv.EnableHeadersVisualStyles = false;

            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", FillWeight = 12 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", FillWeight = 22 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Categoría / Marca", FillWeight = 16 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Proveedor", FillWeight = 14 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo", FillWeight = 9 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Util. %", FillWeight = 8 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Precio Venta", FillWeight = 9 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Estado", FillWeight = 16 });
            pnlCenter.Controls.Add(dgv);

            var pnlFoot = new Panel { Dock = DockStyle.Bottom, Height = 34, BackColor = Color.White, Padding = new Padding(12, 7, 12, 0) };
            lblSummary = new Label
            {
                Text = "Descargue la plantilla CSV, llénela en Excel y cárguela aquí para importar productos en lote.",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105)
            };
            pnlFoot.Controls.Add(lblSummary);

            this.Controls.Add(pnlCenter);
            this.Controls.Add(pnlFoot);
            this.Controls.Add(pnlTop);
        }

        private static void SaveTemplate()
        {
            using var sfd = new SaveFileDialog
            {
                Title = "Guardar plantilla CSV de productos",
                Filter = "Archivo CSV (*.csv)|*.csv",
                FileName = "Plantilla_Productos_Soleipharma.csv"
            };
            if (sfd.ShowDialog() != DialogResult.OK) return;

            var sb = new StringBuilder();
            sb.AppendLine("codigo,nombre,descripcion,categoria,marca,proveedor,costo,iva,utilidad,stock_minimo,unidad_compra,factor_conversion");
            sb.AppendLine("750100000001,Producto Ejemplo,Presentacion 500mg,General,MarcaX,CCN,100.00,15,25,5,Caja,12");
            File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(true));
            MessageBox.Show($"Plantilla guardada en:\n{sfd.FileName}", "Plantilla Lista", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void LoadCsvFile()
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Seleccionar archivo CSV de productos",
                Filter = "Archivos CSV (*.csv)|*.csv|Todos (*.*)|*.*"
            };
            if (ofd.ShowDialog() != DialogResult.OK) return;

            try
            {
                var lines = File.ReadAllLines(ofd.FileName, Encoding.UTF8);
                if (lines.Length < 2)
                {
                    MessageBox.Show("El archivo no contiene filas de datos.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                char sep = lines[0].Contains(';') && !lines[0].Contains(',') ? ';' : ',';
                var suppliers = _branchService.GetAllSuppliers();

                _rows.Clear();
                dgv.Rows.Clear();

                for (int i = 1; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var cols = SplitCsvLine(line, sep);
                    if (cols.Count < 7) continue;

                    string bc = cols.ElementAtOrDefault(0)?.Trim() ?? "";
                    string name = cols.ElementAtOrDefault(1)?.Trim() ?? "";
                    string desc = cols.ElementAtOrDefault(2)?.Trim() ?? "";
                    string cat = cols.ElementAtOrDefault(3)?.Trim() ?? "";
                    string brand = cols.ElementAtOrDefault(4)?.Trim() ?? "";
                    string supName = cols.ElementAtOrDefault(5)?.Trim() ?? "";

                    decimal.TryParse((cols.ElementAtOrDefault(6) ?? "0").Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal cost);
                    decimal.TryParse((cols.ElementAtOrDefault(7) ?? "15").Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal tax);
                    decimal.TryParse((cols.ElementAtOrDefault(8) ?? "0").Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal util);
                    int.TryParse(cols.ElementAtOrDefault(9) ?? "5", out int minStk);
                    string pUnit = string.IsNullOrWhiteSpace(cols.ElementAtOrDefault(10)) ? "Unidad" : cols[10].Trim();
                    int.TryParse(cols.ElementAtOrDefault(11) ?? "1", out int factor);
                    if (factor < 1) factor = 1;

                    decimal price = Math.Round(cost * (1m + util / 100m) * (1m + tax / 100m), 2);
                    var sup = suppliers.FirstOrDefault(s => s.Name.Equals(supName, StringComparison.OrdinalIgnoreCase));

                    string status = "Listo";
                    bool valid = true;
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        status = "Error: Nombre vacío";
                        valid = false;
                    }
                    else if (sup == null)
                    {
                        status = $"Error: Proveedor '{supName}' no existe";
                        valid = false;
                    }
                    else if (cost < 0)
                    {
                        status = "Error: Costo negativo";
                        valid = false;
                    }

                    var row = new ImportRow
                    {
                        Barcode = bc,
                        Name = name,
                        Description = desc,
                        Category = cat,
                        Brand = brand,
                        SupplierName = sup?.Name ?? supName,
                        SupplierId = sup?.Id,
                        Cost = cost,
                        Tax = tax,
                        Utility = util,
                        Price = price,
                        MinStock = Math.Max(0, minStk),
                        PurchaseUnit = pUnit,
                        ConversionFactor = factor,
                        Status = status,
                        Valid = valid
                    };
                    _rows.Add(row);

                    int idx = dgv.Rows.Add(
                        row.Barcode,
                        row.Name,
                        string.Join(" / ", new[] { row.Category, row.Brand }.Where(x => !string.IsNullOrWhiteSpace(x))),
                        row.SupplierName,
                        $"{row.Cost:N2}",
                        $"{row.Utility:N1}%",
                        $"{row.Price:N2}",
                        row.Status
                    );
                    dgv.Rows[idx].Cells[7].Style.ForeColor = valid ? Color.FromArgb(5, 150, 105) : Color.FromArgb(220, 38, 38);
                }

                int validCount = _rows.Count(r => r.Valid);
                btnImport.Enabled = validCount > 0;
                lblSummary.Text = $"Cargadas {_rows.Count} fila(s): {validCount} válida(s), {_rows.Count - validCount} con error.";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al leer CSV:\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ExecuteImport()
        {
            var validRows = _rows.Where(r => r.Valid).ToList();
            if (validRows.Count == 0) return;

            using var auth = new AdminAuthorizationDialog(requireSuperAdmin: false);
            if (auth.ShowDialog() != DialogResult.OK) return;

            int ok = 0;
            int fail = 0;
            foreach (var r in validRows)
            {
                var res = _catalogService.CreateProduct(
                    r.Name, r.Barcode, r.Description, r.Cost, r.Price, r.Tax,
                    r.MinStock, 0, _branch, r.SupplierId, r.Category, r.Brand,
                    r.PurchaseUnit, r.ConversionFactor);
                if (res.success) ok++;
                else fail++;
            }

            MessageBox.Show(
                $"Importación finalizada.\n\nCreados correctamente: {ok}\nOmitidos / Duplicados: {fail}",
                "Resultado de Importación",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);

            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private static List<string> SplitCsvLine(string line, char sep)
        {
            var res = new List<string>();
            var cur = new StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '"')
                {
                    inQuotes = !inQuotes;
                }
                else if (c == sep && !inQuotes)
                {
                    res.Add(cur.ToString());
                    cur.Clear();
                }
                else
                {
                    cur.Append(c);
                }
            }
            res.Add(cur.ToString());
            return res;
        }
    }
}
