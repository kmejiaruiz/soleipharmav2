using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SoleipharmaPOS.Services;
using SoleipharmaWin.Database;

namespace SoleipharmaPOS.Forms
{
    public class PosReturnItemsDialog : Form
    {
        private readonly long _orderId;
        private readonly List<PosOrderItemDto> _items;
        private DataGridView dgv = null!;

        public List<PosCartItem> SelectedItemsToLoad { get; private set; } = new();

        public PosReturnItemsDialog(long orderId, List<PosOrderItemDto> items)
        {
            _orderId = orderId;
            _items = items.Where(x => x.RemainingQuantity > 0).ToList();
            InitializeComponent();
            LoadRows();
        }

        private void InitializeComponent()
        {
            Text = $"Seleccionar Artículos a Devolver — Factura #{_orderId}";
            ClientSize = new Size(740, 440);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 62,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(16, 10, 16, 10)
            };
            pnlTop.Controls.Add(new Label
            {
                Text = $"Comprobante de Devolución — Factura #{_orderId}",
                Location = new Point(16, 10),
                AutoSize = true,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.White
            });
            pnlTop.Controls.Add(new Label
            {
                Text = "Marque los artículos que desea devolver/anular para cargarlos al POS.",
                Location = new Point(16, 35),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(148, 163, 184)
            });

            dgv = new DataGridView
            {
                Location = new Point(16, 76),
                Size = new Size(708, 286),
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeight = 36,
                RowTemplate = { Height = 34 }
            };
            dgv.EnableHeadersVisualStyles = false;
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(30, 41, 59);
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);

            dgv.Columns.Add(new DataGridViewCheckBoxColumn
            {
                Name = "colCheck",
                HeaderText = "Devolver",
                FillWeight = 12
            });
            dgv.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colName",
                HeaderText = "Producto",
                ReadOnly = true,
                FillWeight = 42
            });
            dgv.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colOrig",
                HeaderText = "Facturado",
                ReadOnly = true,
                FillWeight = 13,
                DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter }
            });
            dgv.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colRem",
                HeaderText = "Pendiente",
                ReadOnly = true,
                FillWeight = 13,
                DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter }
            });
            dgv.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colRetQty",
                HeaderText = "Cant. Devolver",
                ReadOnly = false,
                FillWeight = 15,
                DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, BackColor = Color.FromArgb(254, 249, 195), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) }
            });
            dgv.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colPrice",
                HeaderText = "Precio Unit.",
                ReadOnly = true,
                FillWeight = 15,
                DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight }
            });

            dgv.CellEndEdit += Dgv_CellEndEdit;

            var btnCancel = new Button
            {
                Text = "Cancelar",
                Location = new Point(16, 378),
                Size = new Size(130, 42),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel
            };
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

            var btnLoad = new Button
            {
                Text = "✔ Cargar Artículos al POS",
                Location = new Point(484, 378),
                Size = new Size(240, 42),
                BackColor = Color.FromArgb(217, 119, 6),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnLoad.FlatAppearance.BorderSize = 0;
            btnLoad.Click += (_, _) => ConfirmSelection();

            Controls.AddRange(new Control[] { pnlTop, dgv, btnCancel, btnLoad });
            AcceptButton = btnLoad;
            CancelButton = btnCancel;
        }

        private void LoadRows()
        {
            var cur = DbConfig.CurrencySymbol;
            dgv.Rows.Clear();
            foreach (var it in _items)
            {
                dgv.Rows.Add(
                    it.SelectedForReturn,
                    it.ProductName,
                    it.Quantity,
                    it.RemainingQuantity,
                    it.ReturnQuantity,
                    $"{cur} {it.UnitPrice:N2}"
                );
            }
        }

        private void Dgv_CellEndEdit(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _items.Count) return;
            if (dgv.Columns[e.ColumnIndex].Name != "colRetQty") return;

            var it = _items[e.RowIndex];
            var raw = dgv.Rows[e.RowIndex].Cells["colRetQty"].Value?.ToString()?.Trim();
            if (!int.TryParse(raw, out int q) || q <= 0 || q > it.RemainingQuantity)
            {
                MessageBox.Show($"La cantidad a devolver debe estar entre 1 y {it.RemainingQuantity}.",
                    "Cantidad Inválida", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                dgv.Rows[e.RowIndex].Cells["colRetQty"].Value = it.ReturnQuantity;
                return;
            }
            it.ReturnQuantity = q;
        }

        private void ConfirmSelection()
        {
            dgv.EndEdit();
            SelectedItemsToLoad.Clear();

            for (int i = 0; i < _items.Count; i++)
            {
                bool chk = Convert.ToBoolean(dgv.Rows[i].Cells["colCheck"].Value ?? false);
                if (!chk) continue;

                var it = _items[i];
                if (!int.TryParse(dgv.Rows[i].Cells["colRetQty"].Value?.ToString(), out int qty) || qty <= 0 || qty > it.RemainingQuantity)
                {
                    MessageBox.Show($"Cantidad inválida para \"{it.ProductName}\".", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                SelectedItemsToLoad.Add(new PosCartItem
                {
                    ProductId = it.ProductId,
                    Barcode = it.Barcode,
                    ProductName = it.ProductName,
                    AvailableStock = it.RemainingQuantity,
                    Quantity = qty,
                    UnitPrice = it.UnitPrice,
                    TaxPercent = it.TaxPercent
                });
            }

            if (SelectedItemsToLoad.Count == 0)
            {
                MessageBox.Show("Seleccione al menos un artículo con el check para cargar la devolución.",
                    "Sin Selección", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
