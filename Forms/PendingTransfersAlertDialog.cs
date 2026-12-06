using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Forms
{
    public class PendingTransfersAlertDialog : Form
    {
        public bool GoToTransfersRequested { get; private set; }

        public PendingTransfersAlertDialog(List<BranchTransferDto> pendingTransfers)
        {
            InitializeComponent(pendingTransfers);
        }

        private void InitializeComponent(List<BranchTransferDto> pendingTransfers)
        {
            this.Text = "Alerta de Traslados Pendientes";
            this.ClientSize = new Size(760, 410);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            var pnlHdr = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = Color.FromArgb(180, 83, 9)
            };
            pnlHdr.Controls.Add(new Label
            {
                Text = "Traslados Pendientes Detectados",
                Location = new Point(18, 12),
                AutoSize = true,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = Color.White
            });
            pnlHdr.Controls.Add(new Label
            {
                Text = $"Existen {pendingTransfers.Count} traslado(s) pendiente(s) de recepción. Revise sucursal emisora y destino:",
                Location = new Point(18, 39),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(254, 243, 199)
            });

            var pnlGrid = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14, 12, 14, 10)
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
                RowTemplate = { Height = 28 },
                Font = new Font("Segoe UI", 9f)
            };
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgv.EnableHeadersVisualStyles = false;

            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Traslado #", FillWeight = 13 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sucursal Emisora", FillWeight = 23, DefaultCellStyle = { Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sucursal Destino", FillWeight = 23, DefaultCellStyle = { Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = Color.FromArgb(37, 99, 235) } });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha Envío", FillWeight = 17 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Enviado por", FillWeight = 14 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Estado", FillWeight = 10 });

            foreach (var t in pendingTransfers)
            {
                dgv.Rows.Add(
                    $"#BT-{t.Id:D4}",
                    t.FromBranch,
                    t.ToBranch,
                    t.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                    t.CreatedByName,
                    "Pendiente"
                );
            }

            pnlGrid.Controls.Add(dgv);

            var pnlFoot = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                BackColor = Color.FromArgb(248, 250, 252)
            };

            var btnClose = new Button
            {
                Text = "Entendido",
                Location = new Point(496, 10),
                Size = new Size(115, 36),
                BackColor = Color.FromArgb(226, 232, 240),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += (s, e) => this.Close();

            var btnGo = new Button
            {
                Text = "Ir a Traslados",
                Location = new Point(620, 10),
                Size = new Size(126, 36),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnGo.FlatAppearance.BorderSize = 0;
            btnGo.Click += (s, e) =>
            {
                GoToTransfersRequested = true;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };

            pnlFoot.Controls.AddRange(new Control[] { btnClose, btnGo });

            this.Controls.Add(pnlGrid);
            this.Controls.Add(pnlFoot);
            this.Controls.Add(pnlHdr);
        }
    }
}
