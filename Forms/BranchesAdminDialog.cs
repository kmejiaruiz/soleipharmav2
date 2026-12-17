using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Forms
{
    public class BranchesAdminDialog : Form
    {
        private readonly BranchService _branchService = new();
        private readonly CatalogService _catalogService = new();
        private DataGridView dgv = null!;
        private TextBox txtName = null!;
        private TextBox txtPhone = null!;
        private TextBox txtAddress = null!;
        private Button btnSave = null!;
        private Button btnNew = null!;
        private List<Branch> _branches = new();
        private long _editingId = 0;

        public bool Changed { get; private set; } = false;

        public BranchesAdminDialog()
        {
            InitializeComponent();
            LoadBranches();
        }

        private void InitializeComponent()
        {
            this.Text = "Administración de Sucursales (Superadmin)";
            this.ClientSize = new Size(720, 480);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f);

            var pnlForm = new Panel
            {
                Dock = DockStyle.Top,
                Height = 148,
                BackColor = Color.White,
                Padding = new Padding(16, 12, 16, 12)
            };

            var lblN = new Label { Text = "Nombre de Sucursal (*):", Location = new Point(16, 12), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtName = new TextBox { Location = new Point(16, 34), Width = 280 };

            var lblP = new Label { Text = "Teléfono:", Location = new Point(314, 12), AutoSize = true };
            txtPhone = new TextBox { Location = new Point(314, 34), Width = 180 };

            var lblA = new Label { Text = "Dirección:", Location = new Point(16, 68), AutoSize = true };
            txtAddress = new TextBox { Location = new Point(16, 90), Width = 478 };

            btnSave = new Button
            {
                Text = "Crear Sucursal",
                Location = new Point(514, 32),
                Size = new Size(184, 36),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += (s, e) => SaveBranch();

            btnNew = new Button
            {
                Text = "Limpiar / Nueva",
                Location = new Point(514, 80),
                Size = new Size(184, 34),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnNew.FlatAppearance.BorderSize = 0;
            btnNew.Click += (s, e) => ResetEditor();

            pnlForm.Controls.AddRange(new Control[] { lblN, txtName, lblP, txtPhone, lblA, txtAddress, btnSave, btnNew });

            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 10, 16, 16) };
            dgv = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 28 }
            };
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgv.EnableHeadersVisualStyles = false;

            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ID", FillWeight = 10 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sucursal", FillWeight = 30 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Teléfono", FillWeight = 20 });
            dgv.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dirección", FillWeight = 40 });

            dgv.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.RowIndex < _branches.Count)
                {
                    var b = _branches[e.RowIndex];
                    _editingId = b.Id;
                    txtName.Text = b.Name;
                    txtPhone.Text = b.Phone ?? "";
                    txtAddress.Text = b.Address ?? "";
                    btnSave.Text = $"Actualizar #{b.Id}";
                    btnSave.BackColor = Color.FromArgb(37, 99, 235);
                }
            };

            pnlCenter.Controls.Add(dgv);

            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                BackColor = Color.White,
                Padding = new Padding(16, 10, 16, 10)
            };

            var btnShareCatalog = new Button
            {
                Text = "🌐 Compartir Productos Actuales con Todas las Sucursales",
                Dock = DockStyle.Left,
                Width = 430,
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnShareCatalog.FlatAppearance.BorderSize = 0;
            btnShareCatalog.Click += (s, e) =>
            {
                if (MessageBox.Show(
                    "Esto convertirá los productos existentes en Catálogo Global (sin clonar filas ni perder el stock actual de cada sucursal).\n\nLos productos nuevos pueden marcarse como globales o exclusivos de una sucursal.\n\n¿Deseas continuar?",
                    "Compartir Catálogo",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    var r = _catalogService.ShareExistingProductsGlobally();
                    MessageBox.Show(r.message, r.success ? "Catálogo Compartido" : "Error", MessageBoxButtons.OK,
                        r.success ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                }
            };
            pnlBottom.Controls.Add(btnShareCatalog);

            this.Controls.Add(pnlCenter);
            this.Controls.Add(pnlBottom);
            this.Controls.Add(pnlForm);
        }

        private void LoadBranches()
        {
            _branches = _branchService.GetAllBranches();
            dgv.Rows.Clear();
            foreach (var b in _branches)
                dgv.Rows.Add(b.Id, b.Name, b.Phone ?? "—", b.Address ?? "—");
        }

        private void ResetEditor()
        {
            _editingId = 0;
            txtName.Clear();
            txtPhone.Clear();
            txtAddress.Clear();
            btnSave.Text = "Crear Sucursal";
            btnSave.BackColor = Color.FromArgb(16, 185, 129);
            txtName.Focus();
        }

        private void SaveBranch()
        {
            bool isNew = _editingId <= 0;
            var res = isNew
                ? _branchService.CreateBranch(txtName.Text, txtAddress.Text, txtPhone.Text)
                : _branchService.UpdateBranch(_editingId, txtName.Text, txtAddress.Text, txtPhone.Text);

            if (res.success)
            {
                Changed = true;
                MessageBox.Show(res.message, "Éxito", MessageBoxButtons.OK, MessageBoxIcon.Information);
                if (isNew && MessageBox.Show(
                    "¿Deseas compartir ahora los productos actuales con esta nueva sucursal?\n(No clona filas ni altera el stock de las demás sucursales)",
                    "Catálogo Global",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    var r = _catalogService.ShareExistingProductsGlobally();
                    MessageBox.Show(r.message, r.success ? "Catálogo Compartido" : "Error", MessageBoxButtons.OK,
                        r.success ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                }
                ResetEditor();
                LoadBranches();
            }
            else
            {
                MessageBox.Show(res.message, "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
