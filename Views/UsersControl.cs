using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Views
{
    public class UsersControl : UserControl
    {
        private readonly UserService _userService = new();
        private readonly BranchService _branchService = new();

        private TextBox txtSearch = null!;
        private ComboBox cboBranch = null!;
        private ComboBox cboRole = null!;
        private ComboBox cboStatus = null!;
        private Button btnSearch = null!;

        private Button btnNew = null!;
        private Button btnEdit = null!;
        private Button btnResetPass = null!;
        private Button btnToggleLock = null!;

        private DataGridView dgvUsers = null!;
        private List<User> _users = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

        public UsersControl()
        {
            InitializeComponent();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.F2:
                    OpenCreateUserFlow();
                    return true;
                case Keys.F3:
                    if (btnEdit.Enabled) OpenEditUserFlow();
                    return true;
                case Keys.F4:
                    if (btnResetPass.Enabled) OpenResetPasswordFlow();
                    return true;
                case Keys.F5:
                    if (btnToggleLock.Enabled) ToggleLockFlow();
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f);

            // 1. Barra Superior de Filtros y Acciones
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 100,
                BackColor = Color.White,
                Padding = new Padding(12, 8, 12, 8)
            };

            // Fila 1: Título + Botones de Acción
            var pnlRow1 = new Panel { Dock = DockStyle.Top, Height = 42 };
            var lblTitle = new Label
            {
                Text = "Gestión de Usuarios y Permisos",
                Location = new Point(0, 8),
                AutoSize = true,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42)
            };

            var flpActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false
            };

            btnNew = CreateBtn("F2 Nuevo", Color.FromArgb(37, 99, 235), 105);
            btnNew.Click += (s, e) => OpenCreateUserFlow();

            btnEdit = CreateBtn("F3 Editar", Color.FromArgb(14, 165, 233), 105);
            btnEdit.Enabled = false;
            btnEdit.Click += (s, e) => OpenEditUserFlow();

            btnResetPass = CreateBtn("F4 Contraseña", Color.FromArgb(124, 58, 237), 130);
            btnResetPass.Enabled = false;
            btnResetPass.Click += (s, e) => OpenResetPasswordFlow();

            btnToggleLock = CreateBtn("F5 Bloquear", Color.FromArgb(220, 38, 38), 120);
            btnToggleLock.Enabled = false;
            btnToggleLock.Click += (s, e) => ToggleLockFlow();

            var btnPerms = CreateBtn("Permisos", Color.FromArgb(5, 150, 105), 95);
            btnPerms.Click += (s, e) => OpenPermissionsFlow();

            var btnRolePerms = CreateBtn("Permisos por Rol", Color.FromArgb(3, 105, 161), 140);
            btnRolePerms.Click += (s, e) => OpenRolePermissionsFlow();

            var btnAudit = CreateBtn("🛡 Sesiones / Bitácora", Color.FromArgb(15, 23, 42), 175);
            btnAudit.Click += (s, e) =>
            {
                using var auth = new Forms.AdminAuthorizationDialog(requireSuperAdmin: true);
                if (auth.ShowDialog() == DialogResult.OK && auth.AuthorizedAdmin != null)
                {
                    using var dlg = new Forms.SuperAdminAuditDialog(CurrentBranch);
                    dlg.ShowDialog();
                }
            };

            flpActions.Controls.AddRange(new Control[] { btnAudit, btnRolePerms, btnPerms, btnToggleLock, btnResetPass, btnEdit, btnNew });
            pnlRow1.Controls.Add(lblTitle);
            pnlRow1.Controls.Add(flpActions);

            // Fila 2: Filtros
            var pnlRow2 = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 40,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 6, 0, 0)
            };

            txtSearch = new TextBox { Width = 230, PlaceholderText = "Buscar usuario, nombre o correo...", Margin = new Padding(0, 2, 10, 0) };
            txtSearch.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; LoadUsers(); } };

            pnlRow2.Controls.Add(new Label { Text = "Buscar:", AutoSize = true, Margin = new Padding(0, 5, 4, 0) });
            pnlRow2.Controls.Add(txtSearch);

            pnlRow2.Controls.Add(new Label { Text = "Sucursal:", AutoSize = true, Margin = new Padding(6, 5, 4, 0) });
            cboBranch = new ComboBox { Width = 160, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 2, 10, 0) };
            cboBranch.SelectedIndexChanged += (s, e) => LoadUsers();
            pnlRow2.Controls.Add(cboBranch);

            pnlRow2.Controls.Add(new Label { Text = "Rol:", AutoSize = true, Margin = new Padding(6, 5, 4, 0) });
            cboRole = new ComboBox { Width = 115, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 2, 10, 0) };
            cboRole.Items.AddRange(new object[] { "all", "cajero", "admin", "superadmin" });
            cboRole.SelectedIndex = 0;
            cboRole.SelectedIndexChanged += (s, e) => LoadUsers();
            pnlRow2.Controls.Add(cboRole);

            pnlRow2.Controls.Add(new Label { Text = "Estado:", AutoSize = true, Margin = new Padding(6, 5, 4, 0) });
            cboStatus = new ComboBox { Width = 110, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 2, 10, 0) };
            cboStatus.Items.AddRange(new object[] { "all", "active", "locked" });
            cboStatus.SelectedIndex = 0;
            cboStatus.SelectedIndexChanged += (s, e) => LoadUsers();
            pnlRow2.Controls.Add(cboStatus);

            btnSearch = new Button
            {
                Text = "Filtrar",
                Size = new Size(85, 28),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSearch.Click += (s, e) => LoadUsers();
            pnlRow2.Controls.Add(btnSearch);

            pnlTop.Controls.Add(pnlRow2);
            pnlTop.Controls.Add(pnlRow1);

            // 2. Grilla de Usuarios
            var pnlCenter = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10) };

            dgvUsers = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowTemplate = { Height = 32 },
                Font = new Font("Segoe UI", 9f)
            };
            dgvUsers.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvUsers.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvUsers.ColumnHeadersHeight = 32;
            dgvUsers.EnableHeadersVisualStyles = false;

            dgvUsers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ID", FillWeight = 6 });
            dgvUsers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Usuario", FillWeight = 14 });
            dgvUsers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nombre Completo", FillWeight = 24 });
            dgvUsers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Correo", FillWeight = 22 });
            dgvUsers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Rol", FillWeight = 11 });
            dgvUsers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sucursal", FillWeight = 15 });
            dgvUsers.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Estado", Name = "colStatus", FillWeight = 10 });

            dgvUsers.SelectionChanged += (s, e) => UpdateSelectionButtons();
            dgvUsers.DoubleClick += (s, e) => { if (btnEdit.Enabled) OpenEditUserFlow(); };

            pnlCenter.Controls.Add(dgvUsers);

            this.Controls.Add(pnlCenter);
            this.Controls.Add(pnlTop);
        }

        private Button CreateBtn(string text, Color bg, int minWidth)
        {
            var b = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(minWidth, 34),
                Height = 34,
                Padding = new Padding(10, 0, 10, 0),
                BackColor = bg,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(6, 2, 0, 0)
            };
            b.FlatAppearance.BorderSize = 0;
            b.EnabledChanged += (_, _) =>
            {
                b.BackColor = b.Enabled ? bg : Color.FromArgb(203, 213, 225);
                b.ForeColor = b.Enabled ? Color.White : Color.FromArgb(71, 85, 105);
            };
            return b;
        }

        public void InitializeFilters()
        {
            var cur = AuthService.CurrentUser;
            if (cur == null) return;

            bool isSuperAdmin = cur.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;

            cboBranch.SelectedIndexChanged -= OnBranchFilterChanged;
            cboBranch.Items.Clear();

            if (isSuperAdmin)
            {
                cboBranch.Items.Add("all");
                foreach (var b in _branchService.GetAllBranches())
                    cboBranch.Items.Add(b.Name);
                cboBranch.SelectedIndex = 0;
                cboBranch.Enabled = true;
            }
            else
            {
                cboBranch.Items.Add(cur.Branch ?? CurrentBranch);
                cboBranch.SelectedIndex = 0;
                cboBranch.Enabled = false;
            }

            cboBranch.SelectedIndexChanged += OnBranchFilterChanged;
            LoadUsers();
        }

        private void OnBranchFilterChanged(object? sender, EventArgs e) => LoadUsers();

        public void LoadUsers()
        {
            var cur = AuthService.CurrentUser;
            if (cur == null) return;

            try
            {
                string branchF = cboBranch.SelectedItem?.ToString() ?? "all";
                string roleF = cboRole.SelectedItem?.ToString() ?? "all";
                string statusF = cboStatus.SelectedItem?.ToString() ?? "all";

                _users = _userService.GetUsers(cur, txtSearch.Text, branchF, roleF, statusF);

                dgvUsers.Rows.Clear();
                foreach (var u in _users)
                {
                    bool locked = u.IsLocked || u.Status == "locked";
                    string stText = locked ? "BLOQUEADO" : "ACTIVO";
                    string branchDisplay = string.IsNullOrWhiteSpace(u.Branch) ? "Todas (Global)" : u.Branch;

                    int idx = dgvUsers.Rows.Add(
                        u.Id,
                        u.Username,
                        u.DisplayName,
                        u.Email,
                        u.Role?.ToUpper(),
                        branchDisplay,
                        stText
                    );

                    var cell = dgvUsers.Rows[idx].Cells["colStatus"];
                    cell.Style.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
                    cell.Style.ForeColor = locked ? Color.FromArgb(220, 38, 38) : Color.FromArgb(5, 150, 105);
                }

                UpdateSelectionButtons();
            }
            catch (Exception ex)
            {
                MessageBox.Show(Database.DbConfig.FormatError(ex, "Error al cargar usuarios"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private User? GetSelectedUser()
        {
            if (dgvUsers.SelectedRows.Count == 0) return null;
            int idx = dgvUsers.SelectedRows[0].Index;
            if (idx < 0 || idx >= _users.Count) return null;
            return _users[idx];
        }

        private void UpdateSelectionButtons()
        {
            var sel = GetSelectedUser();
            var cur = AuthService.CurrentUser;
            bool canModify = sel != null && cur != null && sel.Id != cur.Id;

            btnEdit.Enabled = canModify;
            btnResetPass.Enabled = canModify;
            btnToggleLock.Enabled = canModify;

            if (sel != null)
            {
                bool isLocked = sel.IsLocked || sel.Status == "locked";
                btnToggleLock.Text = isLocked ? "F5 Desbloquear" : "F5 Bloquear";
                btnToggleLock.BackColor = isLocked ? Color.FromArgb(16, 185, 129) : Color.FromArgb(220, 38, 38);
            }
        }

        // ═══════════════════════════════════════════════════════════
        // MODAL OBLIGATORIO DE ADVERTENCIA ANTES DE EDITAR USUARIOS
        // ═══════════════════════════════════════════════════════════

        private bool ConfirmUserEditWarning(string actionDescription)
        {
            using var warnDlg = new Form
            {
                Text = "Advertencia - Edición de Usuarios",
                Size = new Size(540, 275),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };

            var pnlBanner = new Panel
            {
                Dock = DockStyle.Top,
                Height = 58,
                BackColor = Color.FromArgb(254, 243, 199),
                Padding = new Padding(18, 14, 18, 10)
            };
            var lblWarnTitle = new Label
            {
                Text = "⚠️ Estás a punto de editar datos de usuario",
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(180, 83, 9),
                Location = new Point(18, 16),
                AutoSize = true
            };
            pnlBanner.Controls.Add(lblWarnTitle);

            var lblMsg = new Label
            {
                Text = $"Acción: {actionDescription}\n\nLos cambios en cuentas, roles o sucursales afectan directamente el acceso al sistema web y de trastienda.\n\n¿Deseas continuar?",
                Location = new Point(22, 74),
                Size = new Size(480, 105),
                ForeColor = Color.FromArgb(51, 65, 85),
                Font = new Font("Segoe UI", 9.5f)
            };

            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(18, 10, 18, 10)
            };

            var btnOk = new Button
            {
                Text = "Sí, Continuar",
                Location = new Point(385, 10),
                Size = new Size(125, 36),
                BackColor = Color.FromArgb(217, 119, 6),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.OK,
                Cursor = Cursors.Hand
            };
            btnOk.FlatAppearance.BorderSize = 0;

            var btnCancel = new Button
            {
                Text = "Cancelar",
                Location = new Point(265, 10),
                Size = new Size(110, 36),
                BackColor = Color.FromArgb(226, 232, 240),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel,
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderSize = 0;

            pnlFooter.Controls.AddRange(new Control[] { btnCancel, btnOk });

            warnDlg.Controls.Add(lblMsg);
            warnDlg.Controls.Add(pnlFooter);
            warnDlg.Controls.Add(pnlBanner);
            warnDlg.AcceptButton = btnOk;
            warnDlg.CancelButton = btnCancel;

            return warnDlg.ShowDialog() == DialogResult.OK;
        }

        // ═══════════════════════════════════════════════════════════
        // FLUJOS CRUD (CREAR, EDITAR, CONTRASEÑA, BLOQUEAR)
        // ═══════════════════════════════════════════════════════════

        private void OpenCreateUserFlow()
        {
            if (!ConfirmUserEditWarning("Crear un nuevo usuario en el sistema")) return;
            ShowUserFormDialog(null);
        }

        private void OpenEditUserFlow()
        {
            var target = GetSelectedUser();
            if (target == null) return;
            if (!ConfirmUserEditWarning($"Modificar datos del usuario '{target.Username}'")) return;
            ShowUserFormDialog(target);
        }

        private void OpenResetPasswordFlow()
        {
            var target = GetSelectedUser();
            var cur = AuthService.CurrentUser;
            if (target == null || cur == null) return;

            if (!ConfirmUserEditWarning($"Restablecer la contraseña de '{target.Username}'")) return;

            using var dlg = new Form
            {
                Text = $"Restablecer Contraseña - {target.Username}",
                Size = new Size(420, 240),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };

            var lblP1 = new Label { Text = "Nueva Contraseña (mín. 6 caracteres):", Location = new Point(20, 20), AutoSize = true };
            var txtP1 = new TextBox { Location = new Point(20, 44), Width = 360, UseSystemPasswordChar = true };
            var lblP2 = new Label { Text = "Confirmar Contraseña:", Location = new Point(20, 82), AutoSize = true };
            var txtP2 = new TextBox { Location = new Point(20, 106), Width = 360, UseSystemPasswordChar = true };

            var btnSave = new Button
            {
                Text = "Guardar Contraseña",
                Location = new Point(230, 152),
                Size = new Size(150, 36),
                BackColor = Color.FromArgb(124, 58, 237),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += (s, e) =>
            {
                if (txtP1.Text != txtP2.Text)
                {
                    MessageBox.Show("Las contraseñas no coinciden.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                var res = _userService.ResetPassword(cur, target, txtP1.Text);
                if (res.success)
                {
                    MessageBox.Show(res.message, "Éxito", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(res.message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            dlg.Controls.AddRange(new Control[] { lblP1, txtP1, lblP2, txtP2, btnSave });
            if (dlg.ShowDialog() == DialogResult.OK) LoadUsers();
        }

        private void ToggleLockFlow()
        {
            var target = GetSelectedUser();
            var cur = AuthService.CurrentUser;
            if (target == null || cur == null) return;

            bool isLocked = target.IsLocked || target.Status == "locked";
            string action = isLocked ? $"Desbloquear la cuenta '{target.Username}'" : $"Bloquear la cuenta '{target.Username}'";
            if (!ConfirmUserEditWarning(action)) return;

            var res = _userService.ToggleLock(cur, target);
            if (res.success)
            {
                MessageBox.Show(res.message, "Estado Actualizado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                LoadUsers();
            }
            else
            {
                MessageBox.Show(res.message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ShowUserFormDialog(User? existing)
        {
            var cur = AuthService.CurrentUser;
            if (cur == null) return;

            bool isEdit = existing != null;
            bool isSuperAdmin = cur.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;

            using var dlg = new Form
            {
                Text = isEdit ? $"Editar Usuario: {existing!.Username}" : "Crear Nuevo Usuario",
                Size = new Size(520, 480),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };

            var lblFn = new Label { Text = "Nombre (*):", Location = new Point(22, 18), AutoSize = true };
            var txtFn = new TextBox
            {
                Location = new Point(22, 42),
                Width = 220,
                Text = existing?.FirstName ?? "",
                Enabled = !isEdit
            };

            var lblLn = new Label { Text = "Apellido (*):", Location = new Point(260, 18), AutoSize = true };
            var txtLn = new TextBox
            {
                Location = new Point(260, 42),
                Width = 220,
                Text = existing?.LastName ?? "",
                Enabled = !isEdit
            };

            var lblUser = new Label { Text = "Usuario (generado automáticamente):", Location = new Point(22, 80), AutoSize = true };
            var txtUser = new TextBox
            {
                Location = new Point(22, 104),
                Width = 458,
                Text = existing?.Username ?? "",
                Enabled = false,
                BackColor = Color.FromArgb(241, 245, 249)
            };

            var lblEmail = new Label { Text = "Correo Electrónico (generado automáticamente):", Location = new Point(22, 142), AutoSize = true };
            var txtEmail = new TextBox
            {
                Location = new Point(22, 166),
                Width = 458,
                Text = existing?.Email ?? "",
                Enabled = false,
                BackColor = Color.FromArgb(241, 245, 249)
            };

            if (!isEdit)
            {
                EventHandler autoGen = (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtFn.Text) || string.IsNullOrWhiteSpace(txtLn.Text))
                    {
                        txtUser.Text = "";
                        txtEmail.Text = "";
                        return;
                    }
                    try
                    {
                        string sug = _userService.SuggestUsername(txtFn.Text, txtLn.Text);
                        txtUser.Text = sug;
                        txtEmail.Text = !string.IsNullOrEmpty(sug) ? $"{sug}@soleipharma.com" : "";
                    }
                    catch { }
                };
                txtFn.TextChanged += autoGen;
                txtLn.TextChanged += autoGen;
            }

            var lblRole = new Label { Text = "Rol (*):", Location = new Point(22, 204), AutoSize = true };
            var cboR = new ComboBox { Location = new Point(22, 228), Width = 220, DropDownStyle = ComboBoxStyle.DropDownList };
            cboR.Items.Add("cajero");
            cboR.Items.Add("admin");
            if (isSuperAdmin) cboR.Items.Add("superadmin");
            cboR.SelectedItem = existing?.Role ?? "cajero";
            if (cboR.SelectedIndex < 0) cboR.SelectedIndex = 0;

            var lblBr = new Label { Text = "Sucursal (*):", Location = new Point(260, 204), AutoSize = true };
            var cboBr = new ComboBox { Location = new Point(260, 228), Width = 220, DropDownStyle = ComboBoxStyle.DropDownList };

            if (isSuperAdmin)
            {
                foreach (var b in _branchService.GetAllBranches())
                    cboBr.Items.Add(b.Name);
                if (!string.IsNullOrWhiteSpace(existing?.Branch))
                    cboBr.SelectedItem = existing.Branch;
                else if (cboBr.Items.Count > 0)
                    cboBr.SelectedIndex = 0;
            }
            else
            {
                cboBr.Items.Add(cur.Branch ?? CurrentBranch);
                cboBr.SelectedIndex = 0;
                cboBr.Enabled = false;
            }

            cboR.SelectedIndexChanged += (s, e) =>
            {
                bool isSA = cboR.SelectedItem?.ToString() == "superadmin";
                cboBr.Enabled = isSuperAdmin && !isSA;
            };
            if (isEdit && existing?.Role == "superadmin") cboBr.Enabled = false;

            var lblPass = new Label
            {
                Text = isEdit ? "Nueva Contraseña (dejar vacío para no cambiar):" : "Contraseña (* mín. 6 caracteres):",
                Location = new Point(22, 268),
                AutoSize = true
            };
            var txtPass = new TextBox { Location = new Point(22, 292), Width = 458, UseSystemPasswordChar = true };

            var pnlFoot = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 58,
                BackColor = Color.FromArgb(248, 250, 252)
            };

            var btnCancel = new Button
            {
                Text = "Cancelar",
                Location = new Point(220, 10),
                Size = new Size(110, 38),
                BackColor = Color.FromArgb(226, 232, 240),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel,
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderSize = 0;

            var btnSave = new Button
            {
                Text = isEdit ? "Guardar Cambios" : "Crear Usuario",
                Location = new Point(340, 10),
                Size = new Size(145, 38),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += (s, e) =>
            {
                string role = cboR.SelectedItem?.ToString() ?? "cajero";
                string? br = cboBr.SelectedItem?.ToString();

                var res = isEdit
                    ? _userService.UpdateUser(cur, existing!, role, br, txtPass.Text)
                    : _userService.CreateUser(cur, txtFn.Text, txtLn.Text, txtUser.Text, txtEmail.Text, txtPass.Text, role, br);

                if (res.success)
                {
                    MessageBox.Show(res.message, "Éxito", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                }
                else
                {
                    MessageBox.Show(res.message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            pnlFoot.Controls.AddRange(new Control[] { btnCancel, btnSave });

            dlg.Controls.AddRange(new Control[] {
                lblFn, txtFn, lblLn, txtLn,
                lblUser, txtUser,
                lblEmail, txtEmail,
                lblRole, cboR, lblBr, cboBr,
                lblPass, txtPass,
                pnlFoot
            });

            if (dlg.ShowDialog() == DialogResult.OK) LoadUsers();
        }

        private void OpenPermissionsFlow()
        {
            var sel = GetSelectedUser();
            if (sel == null)
            {
                MessageBox.Show("Seleccione un usuario primero.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (sel.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true)
            {
                MessageBox.Show("Un usuario Superadmin siempre tiene acceso completo a todos los módulos.", "Superadmin", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var auth = new Forms.AdminAuthorizationDialog(requireSuperAdmin: true);
            if (auth.ShowDialog() != DialogResult.OK) return;

            string? currentPerms = null;
            try
            {
                using var conn = Database.DbConfig.GetConnection();
                AuthService.EnsurePermissionsColumn(conn);
                using var cmd = new MySqlConnector.MySqlCommand("SELECT app_permissions FROM users WHERE id = @id LIMIT 1;", conn);
                cmd.Parameters.AddWithValue("@id", sel.Id);
                object? res = cmd.ExecuteScalar();
                if (res != null && res != DBNull.Value)
                    currentPerms = res.ToString();
            }
            catch { }

            ShowPermissionsTreeDialog(
                $"Permisos Granulares — {sel.DisplayName}",
                $"Seleccione las vistas y acciones permitidas para \"{sel.Username}\" ({sel.Role}):",
                sel.Role ?? "admin",
                currentPerms,
                valueToSave =>
                {
                    using var conn = Database.DbConfig.GetConnection();
                    AuthService.EnsurePermissionsColumn(conn);
                    using var cmd = new MySqlConnector.MySqlCommand("UPDATE users SET app_permissions = @p WHERE id = @id;", conn);
                    cmd.Parameters.AddWithValue("@p", (object?)valueToSave ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@id", sel.Id);
                    cmd.ExecuteNonQuery();
                    return "Permisos actualizados correctamente. Aplicarán en el próximo inicio de sesión del usuario.";
                });
        }

        private void OpenRolePermissionsFlow()
        {
            using var auth = new Forms.AdminAuthorizationDialog(requireSuperAdmin: true);
            if (auth.ShowDialog() != DialogResult.OK) return;

            using var roleDlg = new Form
            {
                Text = "Permisos Masivos por Rol",
                ClientSize = new Size(360, 170),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };

            var lbl = new Label { Text = "Seleccione el rol al que aplicará los permisos:", Location = new Point(20, 18), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            var cbo = new ComboBox { Location = new Point(20, 44), Width = 320, DropDownStyle = ComboBoxStyle.DropDownList };
            cbo.Items.AddRange(new object[] { "admin", "cajero" });
            cbo.SelectedIndex = 0;

            var btnNext = new Button
            {
                Text = "Continuar",
                Location = new Point(20, 102),
                Size = new Size(320, 38),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnNext.FlatAppearance.BorderSize = 0;
            btnNext.Click += (s, e) => { roleDlg.DialogResult = DialogResult.OK; roleDlg.Close(); };

            roleDlg.Controls.AddRange(new Control[] { lbl, cbo, btnNext });
            if (roleDlg.ShowDialog() != DialogResult.OK) return;

            string targetRole = cbo.SelectedItem?.ToString() ?? "admin";
            string? samplePerms = null;
            try
            {
                using var conn = Database.DbConfig.GetConnection();
                AuthService.EnsurePermissionsColumn(conn);
                using var cmd = new MySqlConnector.MySqlCommand(
                    "SELECT app_permissions FROM users WHERE LOWER(role) = @r AND app_permissions IS NOT NULL LIMIT 1;", conn);
                cmd.Parameters.AddWithValue("@r", targetRole);
                object? res = cmd.ExecuteScalar();
                if (res != null && res != DBNull.Value)
                    samplePerms = res.ToString();
            }
            catch { }

            ShowPermissionsTreeDialog(
                $"Permisos Masivos — Rol: {targetRole.ToUpperInvariant()}",
                $"Se aplicará a TODOS los usuarios con rol \"{targetRole}\":",
                targetRole,
                samplePerms,
                valueToSave =>
                {
                    using var conn = Database.DbConfig.GetConnection();
                    AuthService.EnsurePermissionsColumn(conn);
                    using var cmd = new MySqlConnector.MySqlCommand("UPDATE users SET app_permissions = @p WHERE LOWER(role) = @r;", conn);
                    cmd.Parameters.AddWithValue("@p", (object?)valueToSave ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@r", targetRole);
                    int affected = cmd.ExecuteNonQuery();
                    return $"Permisos aplicados masivamente a {affected} usuario(s) con rol \"{targetRole}\".\nAplicarán en su próximo inicio de sesión.";
                });
        }

        private void ShowPermissionsTreeDialog(
            string title,
            string headerText,
            string roleHint,
            string? initialPerms,
            Func<string?, string> saveAction)
        {
            var treeSpec = new (string Key, string Label, (string Key, string Label)[] Children)[]
            {
                ("archivo", "Archivo", new[]
                {
                    ("archivo.retiros", "Retiros de Caja"),
                    ("archivo.subdepositos", "Solicitud Subdepósitos"),
                    ("archivo.negocio", "Configuración del Negocio"),
                    ("archivo.respaldo", "Respaldar Base de Datos"),
                    ("archivo.mysql", "Conexión MySQL")
                }),
                ("pedidos", "Pedidos a Proveedor", Array.Empty<(string, string)>()),
                ("entradas", "Entrada de Mercadería", Array.Empty<(string, string)>()),
                ("traslados", "Traslados entre Sucursales", Array.Empty<(string, string)>()),
                ("conteo", "Conteo por Sucursal", Array.Empty<(string, string)>()),
                ("inventario", "Inventario", new[]
                {
                    ("inventario.general", "Inventario y Precios (Vista)"),
                    ("inventario.editar_precios", "Modificar Precios / Costos"),
                    ("inventario.editar_productos", "Crear / Editar Productos"),
                    ("inventario.etiquetas_csv", "Imprimir Etiquetas / Importar CSV"),
                    ("inventario.devoluciones", "Devolución a Proveedor"),
                    ("inventario.historial_dev", "Historial Devoluciones"),
                    ("inventario.lotes", "Lotes y Vencimientos"),
                    ("inventario.kardex", "Kardex"),
                    ("inventario.proveedores", "Proveedores"),
                    ("inventario.cuentas_pagar", "Cuentas por Pagar"),
                    ("inventario.descartes", "Descartes")
                }),
                ("reportes", "Reportes", new[]
                {
                    ("reportes.cierre_cajero", "Caja > Cierre por Cajero"),
                    ("reportes.valorizacion", "Inventario > Valorización de Inventario"),
                    ("reportes.control_entradas", "Inventario > Control de Entradas de Mercadería"),
                    ("reportes.auditoria", "Auditoría del Sistema")
                }),
                ("usuarios", "Gestión de Usuarios", Array.Empty<(string, string)>())
            };

            var allLeafKeys = treeSpec
                .SelectMany(t => t.Children.Length > 0 ? t.Children.Select(c => c.Key) : new[] { t.Key })
                .ToList();

            var dummyUser = new User { Role = roleHint, AppPermissions = initialPerms };

            using var dlg = new Form
            {
                Text = title,
                ClientSize = new Size(490, 540),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f)
            };

            var lblInfo = new Label
            {
                Text = headerText,
                Location = new Point(16, 12),
                Size = new Size(458, 22),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };

            var tree = new TreeView
            {
                Location = new Point(16, 40),
                Size = new Size(458, 425),
                CheckBoxes = true,
                Font = new Font("Segoe UI", 9.5f),
                ShowLines = true,
                ShowPlusMinus = true,
                ShowRootLines = true
            };

            bool updatingChecks = false;
            foreach (var (key, label, children) in treeSpec)
            {
                var pNode = new TreeNode(label) { Tag = key };
                if (children.Length == 0)
                {
                    pNode.Checked = dummyUser.HasPermission(key);
                }
                else
                {
                    bool anyChecked = false;
                    foreach (var (cKey, cLabel) in children)
                    {
                        bool chk = dummyUser.HasPermission(cKey);
                        if (chk) anyChecked = true;
                        pNode.Nodes.Add(new TreeNode(cLabel) { Tag = cKey, Checked = chk });
                    }
                    pNode.Checked = anyChecked;
                }
                tree.Nodes.Add(pNode);
            }
            tree.ExpandAll();

            tree.AfterCheck += (s, e) =>
            {
                if (updatingChecks || e.Node == null) return;
                updatingChecks = true;
                try
                {
                    if (e.Node.Nodes.Count > 0)
                    {
                        foreach (TreeNode child in e.Node.Nodes)
                            child.Checked = e.Node.Checked;
                    }
                    else if (e.Node.Parent != null)
                    {
                        bool anyChild = e.Node.Parent.Nodes.Cast<TreeNode>().Any(n => n.Checked);
                        e.Node.Parent.Checked = anyChild;
                    }
                }
                finally { updatingChecks = false; }
            };

            var btnSave = new Button
            {
                Text = "Guardar Permisos",
                Location = new Point(16, 480),
                Size = new Size(458, 42),
                BackColor = Color.FromArgb(5, 150, 105),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += (s, e) =>
            {
                var selectedKeys = new List<string>();
                foreach (TreeNode pNode in tree.Nodes)
                {
                    if (pNode.Nodes.Count == 0)
                    {
                        if (pNode.Checked && pNode.Tag is string pk)
                            selectedKeys.Add(pk);
                    }
                    else
                    {
                        foreach (TreeNode cNode in pNode.Nodes)
                        {
                            if (cNode.Checked && cNode.Tag is string ck)
                                selectedKeys.Add(ck);
                        }
                    }
                }

                string? valueToSave = selectedKeys.Count == allLeafKeys.Count
                    ? null
                    : string.Join(",", selectedKeys);

                try
                {
                    string msg = saveAction(valueToSave);
                    MessageBox.Show(msg, "Permisos Guardados", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    dlg.Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(Database.DbConfig.FormatError(ex, "Error al guardar permisos"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            dlg.Controls.AddRange(new Control[] { lblInfo, tree, btnSave });
            dlg.ShowDialog();
        }
    }
}
