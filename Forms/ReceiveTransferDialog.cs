using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Forms
{
    public class ReceiveTransferDialog : Form
    {
        private readonly BranchTransferDto _transfer;
        private readonly BranchTransferService _service = new();
        private readonly List<(long itemId, int qtySent, int qtyRec)> _working = new();

        private TextBox txtScan = null!;
        private DataGridView dgv = null!;
        private TextBox txtNotes = null!;
        private Label lblSummary = null!;
        private Button btnConfirm = null!;

        public bool ReceivedSuccessfully { get; private set; } = false;
        public bool HasShortage { get; private set; } = false;

        public ReceiveTransferDialog(BranchTransferDto transfer)
        {
            _transfer = transfer;
            foreach (var it in transfer.Items)
            {
                // Por defecto sugerimos la cantidad enviada para recepción ágil
                _working.Add((it.Id, it.QuantitySent, it.QuantitySent));
            }
            InitializeComponent();
            RefreshGrid();
        }

        private void InitializeComponent()
        {
            this.Text = $"Recibir Traslado #BT-{_transfer.Id:D4} - Soleipharma";
            this.Size = new Size(880, 640);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.FromArgb(248, 250, 252);
            this.Font = new Font("Segoe UI", 9.5f);

            // 1. Cabecera informativa
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 95,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(20, 14, 20, 12)
            };

            var lblTitle = new Label
            {
                Text = $"📥 RECEPCIÓN DE TRASLADO  #BT-{_transfer.Id:D4}",
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(20, 14),
                AutoSize = true
            };

            var lblRoute = new Label
            {
                Text = $"Origen: {_transfer.FromBranch}   ➔   Destino: {_transfer.ToBranch}   |   Enviado por: {_transfer.CreatedByName} ({_transfer.CreatedAt:dd/MM/yyyy HH:mm})",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(56, 189, 248),
                Location = new Point(20, 48),
                AutoSize = true
            };

            pnlTop.Controls.AddRange(new Control[] { lblTitle, lblRoute });

            // 2. Barra rápida: Escáner + Botones de ayuda (Recibir Todo / Poner en 0 para escanear)
            var pnlTools = new Panel
            {
                Dock = DockStyle.Top,
                Height = 52,
                BackColor = Color.White,
                Padding = new Padding(15, 10, 15, 10)
            };

            var lblScan = new Label { Text = "Escanear Código:", Location = new Point(15, 16), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtScan = new TextBox
            {
                Location = new Point(148, 12),
                Width = 240,
                Font = new Font("Segoe UI", 9.5f),
                PlaceholderText = "Escanear para sumar +1..."
            };
            txtScan.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    HandleScan();
                }
            };

            var btnAllOk = new Button
            {
                Text = "✅ Recibir Todo",
                Location = new Point(515, 10),
                Size = new Size(165, 32),
                BackColor = Color.FromArgb(236, 253, 245),
                ForeColor = Color.FromArgb(5, 150, 105),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnAllOk.Click += (s, e) =>
            {
                for (int i = 0; i < _working.Count; i++)
                    _working[i] = (_working[i].itemId, _working[i].qtySent, _working[i].qtySent);
                RefreshGrid();
            };

            var btnZeroAll = new Button
            {
                Text = "🔄 Poner en 0",
                Location = new Point(690, 10),
                Size = new Size(155, 32),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(71, 85, 105),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnZeroAll.Click += (s, e) =>
            {
                for (int i = 0; i < _working.Count; i++)
                    _working[i] = (_working[i].itemId, _working[i].qtySent, 0);
                RefreshGrid();
                txtScan.Focus();
            };

            pnlTools.Controls.AddRange(new Control[] { lblScan, txtScan, btnAllOk, btnZeroAll });

            // 3. Pie con Notas, Resumen y Botones abajo a la derecha sin solaparse
            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 160,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(15, 10, 15, 10)
            };

            var lblNotes = new Label { Text = "Observaciones de Recepción (opcional):", Location = new Point(15, 10), AutoSize = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold) };
            txtNotes = new TextBox { Location = new Point(15, 32), Width = 830, Font = new Font("Segoe UI", 9f), PlaceholderText = "Ej: Caja abierta, faltaron 2 unidades..." };

            lblSummary = new Label
            {
                Text = "Resumen...",
                Location = new Point(15, 68),
                AutoSize = true,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };

            var pnlBtns = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 46,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            var btnCancel = new Button
            {
                Text = "Cancelar",
                Size = new Size(120, 38),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(71, 85, 105),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 0, 0)
            };
            btnCancel.FlatAppearance.BorderSize = 0;
            btnCancel.Click += (s, e) => this.Close();

            btnConfirm = new Button
            {
                Text = "✅ Confirmar Recepción",
                Size = new Size(225, 38),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 0, 0)
            };
            btnConfirm.FlatAppearance.BorderSize = 0;
            btnConfirm.Click += BtnConfirm_Click;

            pnlBtns.Controls.Add(btnCancel);
            pnlBtns.Controls.Add(btnConfirm);

            pnlBottom.Controls.Add(pnlBtns);
            pnlBottom.Controls.Add(lblNotes);
            pnlBottom.Controls.Add(txtNotes);
            pnlBottom.Controls.Add(lblSummary);

            // 4. Grilla Central
            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };

            dgv = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.CellSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 32 },
                Font = new Font("Segoe UI", 9.5f)
            };
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgv.ColumnHeadersHeight = 34;
            dgv.EnableHeadersVisualStyles = false;

            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", Name = "colCode", FillWeight = 18, ReadOnly = true });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Producto", Name = "colName", FillWeight = 38, ReadOnly = true });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Enviado", Name = "colSent", FillWeight = 12, ReadOnly = true });

            var colRec = new DataGridViewTextBoxColumn { HeaderText = "Recibido ✏", Name = "colRec", FillWeight = 14 };
            colRec.DefaultCellStyle.BackColor = Color.FromArgb(240, 253, 244);
            colRec.DefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            dgv.Columns.Add(colRec);

            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Estado", Name = "colStatus", FillWeight = 18, ReadOnly = true });

            dgv.CellEndEdit += (s, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= _working.Count) return;
                if (e.ColumnIndex == dgv.Columns["colRec"]!.Index)
                {
                    if (int.TryParse(dgv.Rows[e.RowIndex].Cells["colRec"].Value?.ToString(), out int val) && val >= 0)
                    {
                        var cur = _working[e.RowIndex];
                        _working[e.RowIndex] = (cur.itemId, cur.qtySent, val);
                    }
                    RefreshGrid();
                }
            };

            pnlCenter.Controls.Add(dgv);

            this.Controls.Add(pnlCenter);
            this.Controls.Add(pnlBottom);
            this.Controls.Add(pnlTools);
            this.Controls.Add(pnlTop);
        }

        private void HandleScan()
        {
            string code = txtScan.Text.Trim();
            txtScan.Clear();
            if (string.IsNullOrEmpty(code)) return;

            for (int i = 0; i < _transfer.Items.Count; i++)
            {
                if (_transfer.Items[i].Barcode.Equals(code, StringComparison.OrdinalIgnoreCase))
                {
                    var cur = _working[i];
                    _working[i] = (cur.itemId, cur.qtySent, cur.qtyRec + 1);
                    RefreshGrid();
                    dgv.ClearSelection();
                    dgv.Rows[i].Selected = true;
                    return;
                }
            }
            MessageBox.Show($"El código '{code}' no pertenece a este traslado.", "No encontrado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void RefreshGrid()
        {
            dgv.Rows.Clear();
            int totalSent = 0, totalRec = 0, missingItems = 0;

            for (int i = 0; i < _transfer.Items.Count; i++)
            {
                var it = _transfer.Items[i];
                var w = _working[i];
                totalSent += w.qtySent;
                totalRec += w.qtyRec;

                string status;
                if (w.qtyRec == w.qtySent) status = "✓ Completo";
                else if (w.qtyRec < w.qtySent) { status = $"⚠ Faltan {w.qtySent - w.qtyRec}"; missingItems++; }
                else status = $"+{w.qtyRec - w.qtySent} Exceso";

                int rIdx = dgv.Rows.Add(it.Barcode, it.ProductName, w.qtySent, w.qtyRec, status);
                if (w.qtyRec < w.qtySent)
                {
                    dgv.Rows[rIdx].Cells["colRec"].Style.BackColor = Color.FromArgb(254, 226, 226);
                    dgv.Rows[rIdx].Cells["colStatus"].Style.ForeColor = Color.FromArgb(185, 28, 28);
                    dgv.Rows[rIdx].Cells["colStatus"].Style.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                }
                else
                {
                    dgv.Rows[rIdx].Cells["colStatus"].Style.ForeColor = Color.FromArgb(5, 150, 105);
                }
            }

            if (missingItems > 0)
            {
                lblSummary.Text = $"Enviado: {totalSent} uds  |  Recibido: {totalRec} uds  |  ⚠ Faltantes en {missingItems} producto(s) (se generará Acta de Faltantes)";
                lblSummary.ForeColor = Color.FromArgb(185, 28, 28);
            }
            else
            {
                lblSummary.Text = $"Enviado: {totalSent} uds  |  Recibido: {totalRec} uds  |  ✅ Recepción completa sin faltantes";
                lblSummary.ForeColor = Color.FromArgb(5, 150, 105);
            }
        }

        private void BtnConfirm_Click(object? sender, EventArgs e)
        {
            using var auth = new AdminAuthorizationDialog();
            if (auth.ShowDialog() != DialogResult.OK || auth.AuthorizedAdmin == null)
            {
                return;
            }

            var list = _working.Select(x => (x.itemId, x.qtyRec)).ToList();
            var res = _service.ReceiveTransfer(_transfer.Id, list, txtNotes.Text.Trim(), auth.AuthorizedAdmin);
            if (res.success)
            {
                ReceivedSuccessfully = true;
                HasShortage = res.hasShortage;
                MessageBox.Show(res.message, "Traslado Recibido", MessageBoxButtons.OK, MessageBoxIcon.Information);
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            else
            {
                MessageBox.Show(res.message, "Error al Recibir", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
