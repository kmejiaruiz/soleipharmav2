using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using SoleipharmaWin.Forms;
using SoleipharmaWin.Models;
using SoleipharmaWin.Services;

namespace SoleipharmaWin.Views
{
    public class CashWithdrawalsControl : UserControl
    {
        private readonly CashService _cashService = new();

        private DataGridView dgvOpenSessions = null!;
        private DataGridView dgvWithdrawals = null!;
        private Button btnRefresh = null!;
        private Button btnCorteX = null!;
        private Button btnWithdraw = null!;
        private CheckBox chkAllBranches = null!;
        private Label lblSessionInfo = null!;

        private List<CashSessionDto> _openSessions = new();
        private List<CashWithdrawalDto> _withdrawals = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentBranch { get; set; } = "Principal";

        public CashWithdrawalsControl()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f);

            // Barra superior
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                BackColor = Color.White,
                Padding = new Padding(14, 10, 14, 10)
            };

            var lblTitle = new Label
            {
                Text = "Archivo > Retiros  •  Cajas Abiertas",
                Location = new Point(14, 15),
                AutoSize = true,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42)
            };

            var flpTopRight = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 4, 0, 0)
            };

            chkAllBranches = new CheckBox
            {
                Text = "Mostrar todas las sucursales",
                AutoSize = true,
                Checked = false,
                Margin = new Padding(0, 6, 14, 0),
                Font = new Font("Segoe UI", 9f)
            };
            chkAllBranches.CheckedChanged += (s, e) => LoadOpenSessions();

            btnRefresh = new Button
            {
                Text = "Actualizar",
                Size = new Size(100, 32),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnRefresh.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnRefresh.Click += (s, e) => LoadOpenSessions();

            flpTopRight.Controls.AddRange(new Control[] { chkAllBranches, btnRefresh });
            pnlTop.Controls.Add(lblTitle);
            pnlTop.Controls.Add(flpTopRight);

            // SplitContainer: Cajas abiertas arriba, Retiros de la caja seleccionada abajo
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 260,
                Padding = new Padding(12)
            };

            // Panel superior: Cajas abiertas
            dgvOpenSessions = new DataGridView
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
            dgvOpenSessions.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvOpenSessions.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvOpenSessions.ColumnHeadersHeight = 32;
            dgvOpenSessions.EnableHeadersVisualStyles = false;

            dgvOpenSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sesión", FillWeight = 8 });
            dgvOpenSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Estado", Name = "colStatus", FillWeight = 10 });
            dgvOpenSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sucursal", FillWeight = 13 });
            dgvOpenSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Usuario Cajero", FillWeight = 14 });
            dgvOpenSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nombre Completo", FillWeight = 19 });
            dgvOpenSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Apertura", FillWeight = 13 });
            dgvOpenSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Inicial", FillWeight = 10, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvOpenSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Ventas Efectivo", FillWeight = 11, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvOpenSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Devoluciones", FillWeight = 10, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, ForeColor = Color.FromArgb(185, 28, 28) } });
            dgvOpenSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Retiros", FillWeight = 10, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvOpenSessions.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Efectivo Esperado", FillWeight = 12, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });

            dgvOpenSessions.SelectionChanged += (s, e) => OnSessionSelected();
            split.Panel1.Controls.Add(dgvOpenSessions);

            // Panel inferior: Retiros de la sesión seleccionada
            var lblSubTitle = new Label
            {
                Text = "Retiros registrados en la caja seleccionada:",
                Dock = DockStyle.Top,
                Height = 28,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Padding = new Padding(0, 4, 0, 0)
            };

            dgvWithdrawals = new DataGridView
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
            dgvWithdrawals.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgvWithdrawals.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvWithdrawals.ColumnHeadersHeight = 30;
            dgvWithdrawals.EnableHeadersVisualStyles = false;

            dgvWithdrawals.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "N° Retiro", FillWeight = 12 });
            dgvWithdrawals.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fecha y Hora", FillWeight = 18 });
            dgvWithdrawals.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Realizado Por", FillWeight = 18 });
            dgvWithdrawals.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Motivo", FillWeight = 34 });
            dgvWithdrawals.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Monto Retirado", FillWeight = 18, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9f, FontStyle.Bold) } });

            split.Panel2.Controls.Add(dgvWithdrawals);
            split.Panel2.Controls.Add(lblSubTitle);

            // Footer con botón Retirar
            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 64,
                BackColor = Color.White,
                Padding = new Padding(16, 12, 16, 12)
            };

            lblSessionInfo = new Label
            {
                Text = "Seleccione una caja abierta para realizar un retiro o cierre.",
                Location = new Point(16, 21),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(71, 85, 105)
            };

            btnWithdraw = new Button
            {
                Text = "Retirar / Cerrar",
                Dock = DockStyle.Right,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(165, 38),
                Padding = new Padding(14, 0, 14, 0),
                BackColor = Color.FromArgb(203, 213, 225),
                ForeColor = Color.FromArgb(71, 85, 105),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Enabled = false
            };
            btnWithdraw.FlatAppearance.BorderSize = 0;
            btnWithdraw.EnabledChanged += (_, _) =>
            {
                btnWithdraw.BackColor = btnWithdraw.Enabled ? Color.FromArgb(37, 99, 235) : Color.FromArgb(203, 213, 225);
                btnWithdraw.ForeColor = btnWithdraw.Enabled ? Color.White : Color.FromArgb(71, 85, 105);
            };
            btnWithdraw.Click += (s, e) => ExecuteWithdrawalFlow();

            btnCorteX = new Button
            {
                Text = "Corte X (En Vivo)",
                Dock = DockStyle.Right,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(175, 38),
                Padding = new Padding(14, 0, 14, 0),
                BackColor = Color.FromArgb(203, 213, 225),
                ForeColor = Color.FromArgb(71, 85, 105),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Enabled = false
            };
            btnCorteX.FlatAppearance.BorderSize = 0;
            btnCorteX.EnabledChanged += (_, _) =>
            {
                btnCorteX.BackColor = btnCorteX.Enabled ? Color.FromArgb(15, 23, 42) : Color.FromArgb(203, 213, 225);
                btnCorteX.ForeColor = btnCorteX.Enabled ? Color.White : Color.FromArgb(71, 85, 105);
            };
            btnCorteX.Click += (s, e) => ExecuteCorteX();

            var pnlBtnSpacer = new Panel { Dock = DockStyle.Right, Width = 10 };

            pnlFooter.Controls.Add(lblSessionInfo);
            pnlFooter.Controls.Add(btnCorteX);
            pnlFooter.Controls.Add(pnlBtnSpacer);
            pnlFooter.Controls.Add(btnWithdraw);

            this.Controls.Add(split);
            this.Controls.Add(pnlFooter);
            this.Controls.Add(pnlTop);
        }

        public void LoadOpenSessions()
        {
            try
            {
                var cur = AuthService.CurrentUser;
                bool isSuperAdmin = cur?.Role?.Equals("superadmin", StringComparison.OrdinalIgnoreCase) == true;
                chkAllBranches.Visible = isSuperAdmin;

                string? branch = (isSuperAdmin && chkAllBranches.Checked) ? null : CurrentBranch;
                _openSessions = _cashService.GetOpenSessions(branch);

                dgvOpenSessions.Rows.Clear();
                foreach (var s in _openSessions)
                {
                    bool porCerrar = string.Equals(s.Status, "por_cerrar", StringComparison.OrdinalIgnoreCase);
                    int idx = dgvOpenSessions.Rows.Add(
                        $"#CS-{s.Id:D4}",
                        porCerrar ? "POR CERRAR" : "ABIERTA",
                        s.Branch,
                        s.OpenedByUsername,
                        s.OpenedByName,
                        s.OpenedAt.ToString("dd/MM/yyyy HH:mm"),
                        $"C$ {s.OpeningAmount:N2}",
                        $"C$ {s.CashSales:N2}",
                        $"C$ {s.TotalReturns:N2}",
                        $"C$ {s.TotalWithdrawals:N2}",
                        $"C$ {s.ExpectedCash:N2}"
                    );
                    var stCell = dgvOpenSessions.Rows[idx].Cells["colStatus"];
                    stCell.Style.Font = new Font("Segoe UI", 8.8f, FontStyle.Bold);
                    stCell.Style.ForeColor = porCerrar ? Color.FromArgb(220, 38, 38) : Color.FromArgb(5, 150, 105);
                }

                OnSessionSelected();
            }
            catch (Exception ex)
            {
                MessageBox.Show(Database.DbConfig.FormatError(ex, "Error al cargar cajas abiertas"), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private CashSessionDto? GetSelectedSession()
        {
            if (dgvOpenSessions.SelectedRows.Count == 0) return null;
            int idx = dgvOpenSessions.SelectedRows[0].Index;
            if (idx < 0 || idx >= _openSessions.Count) return null;
            return _openSessions[idx];
        }

        private void OnSessionSelected()
        {
            var sel = GetSelectedSession();
            btnWithdraw.Enabled = sel != null;
            btnCorteX.Enabled = sel != null;
            btnWithdraw.Text = (sel != null && string.Equals(sel.Status, "open", StringComparison.OrdinalIgnoreCase))
                ? "Retiro Parcial"
                : "Retirar / Cerrar";
            dgvWithdrawals.Rows.Clear();

            if (sel == null)
            {
                lblSessionInfo.Text = _openSessions.Count == 0
                    ? "No hay cajas abiertas en este momento."
                    : "Seleccione una caja abierta para realizar un retiro o cierre.";
                return;
            }

            lblSessionInfo.Text = $"Seleccionada: #CS-{sel.Id:D4}  |  Cajero: {sel.OpenedByUsername}  |  Efectivo esperado: C$ {sel.ExpectedCash:N2}";

            try
            {
                _withdrawals = _cashService.GetSessionWithdrawals(sel.Id);
                foreach (var w in _withdrawals)
                {
                    dgvWithdrawals.Rows.Add(
                        $"#RET-{w.Id:D5}",
                        w.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                        w.WithdrawnByUsername,
                        w.Reason,
                        $"C$ {w.TotalAmount:N2}"
                    );
                }
            }
            catch { }
        }

        private void ExecuteCorteX()
        {
            var sel = GetSelectedSession();
            if (sel == null) return;

            var fresh = _cashService.GetSessionById(sel.Id) ?? sel;
            string reqBy = AuthService.CurrentUser?.Username ?? AuthService.CurrentUser?.DisplayName ?? "Admin";
            ReportPrinter.PreviewThermalCorteX(fresh, reqBy);
        }

        private void ExecuteWithdrawalFlow()
        {
            var session = GetSelectedSession();
            var cur = AuthService.CurrentUser;
            if (session == null || cur == null) return;

            bool isOpenInPos = string.Equals(session.Status, "open", StringComparison.OrdinalIgnoreCase);

            using var dlg = new CashWithdrawalDialog(session);
            var dlgResult = dlg.ShowDialog();

            if (isOpenInPos)
            {
                if (dlgResult != DialogResult.OK) return;

                var resOpen = _cashService.RegisterWithdrawal(
                    session.Id,
                    cur.Id,
                    dlg.WithdrawnAmount,
                    dlg.SelectedDenominations,
                    string.IsNullOrWhiteSpace(dlg.ReasonText) ? "Retiro parcial por exceso de efectivo" : dlg.ReasonText);

                if (!resOpen.success)
                {
                    MessageBox.Show(resOpen.message, "Error en Retiro", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                MessageBox.Show(
                    $"Retiro parcial de C$ {dlg.WithdrawnAmount:N2} registrado correctamente.\n\nLa caja #CS-{session.Id:D4} continúa abierta en el POS (si estaba bloqueada por exceso de efectivo, ya puede seguir facturando).",
                    "Retiro Parcial Exitoso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                LoadOpenSessions();
                return;
            }

            decimal withdrawnNow = 0m;
            var denoms = new Dictionary<int, int>();

            if (dlgResult == DialogResult.OK)
            {
                var res = _cashService.RegisterWithdrawal(
                    session.Id,
                    cur.Id,
                    dlg.WithdrawnAmount,
                    dlg.SelectedDenominations,
                    dlg.ReasonText);

                if (!res.success)
                {
                    MessageBox.Show(res.message, "Error en Retiro", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                withdrawnNow = dlg.WithdrawnAmount;
                denoms = dlg.SelectedDenominations;

                // 1. Alerta previa confirmando el retiro
                MessageBox.Show("Retiro se realizó con éxito.", "Retiro Exitoso", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                // Si presionó Cancelar en el retiro, permitir igualmente cerrar la caja
                if (_withdrawals.Count > 0 && !string.IsNullOrWhiteSpace(_withdrawals[0].DenominationsJson))
                {
                    try
                    {
                        denoms = System.Text.Json.JsonSerializer.Deserialize<Dictionary<int, int>>(_withdrawals[0].DenominationsJson!) ?? new();
                    }
                    catch { }
                }
            }

            decimal displayWithdrawn = withdrawnNow > 0 ? withdrawnNow : session.TotalWithdrawals;

            // 2. Modal preguntando si desea realizar el cierre de caja
            if (ConfirmCloseRegisterModal(session, displayWithdrawn))
            {
                var closeRes = _cashService.CloseSessionAfterWithdrawal(
                    session.Id,
                    cur.Id,
                    withdrawnNow,
                    denoms);

                if (!closeRes.success || closeRes.closedSession == null)
                {
                    MessageBox.Show(closeRes.message, "Error al Cerrar Caja", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    LoadOpenSessions();
                    return;
                }

                // Mostrar ticket de cierre en formato de rollo térmico (80mm)
                ReportPrinter.PreviewCashClosingThermal(
                    closeRes.closedSession,
                    withdrawnNow,
                    denoms);
            }

            LoadOpenSessions();
        }

        private static bool ConfirmCloseRegisterModal(CashSessionDto session, decimal withdrawnAmount)
        {
            using var modal = new Form
            {
                Text = "Cierre de Caja",
                ClientSize = new Size(500, 235),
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
                Height = 52,
                BackColor = Color.FromArgb(15, 23, 42)
            };

            var lblHdr = new Label
            {
                Text = "Confirmación de Cierre de Caja",
                Location = new Point(20, 15),
                AutoSize = true,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Color.White
            };
            pnlBanner.Controls.Add(lblHdr);

            var lblQuestion = new Label
            {
                Text = $"Total retirado en sesión #CS-{session.Id:D4} ({session.OpenedByUsername}): C$ {withdrawnAmount:N2}\n\n¿Desea realizar el cierre de caja?",
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 18, 20, 10),
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };

            var pnlFoot = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 60,
                BackColor = Color.FromArgb(248, 250, 252)
            };

            var btnExit = new Button
            {
                Text = "Salir",
                Location = new Point(225, 12),
                Size = new Size(105, 36),
                BackColor = Color.FromArgb(226, 232, 240),
                ForeColor = Color.FromArgb(51, 65, 85),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.Cancel,
                Cursor = Cursors.Hand
            };
            btnExit.FlatAppearance.BorderSize = 0;

            var btnConfirm = new Button
            {
                Text = "✔  Cerrar Caja",
                Location = new Point(338, 12),
                Size = new Size(142, 36),
                BackColor = Color.FromArgb(16, 185, 129),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.OK,
                Cursor = Cursors.Hand
            };
            btnConfirm.FlatAppearance.BorderSize = 0;

            pnlFoot.Controls.AddRange(new Control[] { btnExit, btnConfirm });
            modal.Controls.Add(lblQuestion);
            modal.Controls.Add(pnlFoot);
            modal.Controls.Add(pnlBanner);
            modal.AcceptButton = btnConfirm;
            modal.CancelButton = btnExit;

            return modal.ShowDialog() == DialogResult.OK;
        }
    }
}
