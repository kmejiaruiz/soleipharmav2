using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace SoleipharmaWin.Services
{
    public static class CsvExporter
    {
        public static void ExportDataGridView(DataGridView grid, string defaultFileName)
        {
            if (grid.Rows.Count == 0)
            {
                MessageBox.Show("No hay datos para exportar.", "Exportar a Excel (CSV)", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var sfd = new SaveFileDialog
            {
                Filter = "Archivo CSV para Excel (*.csv)|*.csv",
                FileName = $"{defaultFileName}_{DateTime.Now:yyyyMMdd_HHmm}.csv",
                Title = "Exportar Reporte a Excel (CSV)"
            };

            if (sfd.ShowDialog() != DialogResult.OK) return;

            try
            {
                var sb = new StringBuilder();

                // Encabezados (solo columnas visibles que no sean botones)
                bool firstCol = true;
                foreach (DataGridViewColumn col in grid.Columns)
                {
                    if (!col.Visible || col is DataGridViewButtonColumn) continue;
                    if (!firstCol) sb.Append(',');
                    sb.Append(EscapeCsv(col.HeaderText));
                    firstCol = false;
                }
                sb.AppendLine();

                foreach (DataGridViewRow row in grid.Rows)
                {
                    if (row.IsNewRow) continue;
                    firstCol = true;
                    foreach (DataGridViewColumn col in grid.Columns)
                    {
                        if (!col.Visible || col is DataGridViewButtonColumn) continue;
                        if (!firstCol) sb.Append(',');
                        string val = row.Cells[col.Index].Value?.ToString() ?? "";
                        sb.Append(EscapeCsv(val));
                        firstCol = false;
                    }
                    sb.AppendLine();
                }

                // UTF-8 con BOM para que Excel reconozca acentos y ñ automáticamente
                File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(true));
                MessageBox.Show($"Archivo exportado correctamente:\n{sfd.FileName}", "Exportación Exitosa", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al exportar archivo: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string EscapeCsv(string value)
        {
            if (value.Contains('"'))
                value = value.Replace("\"", "\"\"");
            if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
                return $"\"{value}\"";
            return value;
        }
    }
}
