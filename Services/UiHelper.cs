using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace SoleipharmaWin.Services
{
    public static class UiHelper
    {
        private static readonly string PrefsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Soleipharma",
            "ui_theme.txt");

        public static bool IsDarkMode { get; private set; } = LoadThemePreference();

        private static bool LoadThemePreference()
        {
            try
            {
                if (File.Exists(PrefsPath))
                    return File.ReadAllText(PrefsPath).Trim().Equals("dark", StringComparison.OrdinalIgnoreCase);
            }
            catch { }
            return false;
        }

        public static void SetDarkMode(bool enabled)
        {
            IsDarkMode = enabled;
            try
            {
                string? dir = Path.GetDirectoryName(PrefsPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(PrefsPath, enabled ? "dark" : "light");
            }
            catch { }
        }

        // Paleta centralizada (Modo Claro / Modo Oscuro)
        public static Color WindowBg => IsDarkMode ? Color.FromArgb(24, 27, 32) : Color.FromArgb(245, 246, 248);
        public static Color ContentBg => IsDarkMode ? Color.FromArgb(18, 20, 24) : Color.FromArgb(226, 232, 240);
        public static Color Surface => IsDarkMode ? Color.FromArgb(32, 36, 43) : Color.White;
        public static Color SurfaceAlt => IsDarkMode ? Color.FromArgb(40, 45, 54) : Color.FromArgb(241, 245, 249);
        public static Color SurfaceRowAlt => IsDarkMode ? Color.FromArgb(36, 40, 48) : Color.FromArgb(250, 251, 252);
        public static Color Border => IsDarkMode ? Color.FromArgb(52, 58, 70) : Color.FromArgb(218, 222, 228);
        public static Color GridLine => IsDarkMode ? Color.FromArgb(46, 52, 64) : Color.FromArgb(234, 238, 243);
        public static Color TextPrimary => IsDarkMode ? Color.FromArgb(226, 232, 240) : Color.FromArgb(30, 41, 59);
        public static Color TextSecondary => IsDarkMode ? Color.FromArgb(203, 213, 225) : Color.FromArgb(71, 85, 105);
        public static Color TextMuted => IsDarkMode ? Color.FromArgb(148, 163, 184) : Color.FromArgb(100, 116, 139);
        public static Color SelectionBg => IsDarkMode ? Color.FromArgb(30, 58, 95) : Color.FromArgb(224, 236, 255);
        public static Color SelectionFg => IsDarkMode ? Color.White : Color.FromArgb(15, 23, 42);
        public static Color InputBg => IsDarkMode ? Color.FromArgb(26, 30, 36) : Color.White;
        public static Color BadgeBg => IsDarkMode ? Color.FromArgb(30, 58, 95) : Color.FromArgb(239, 246, 255);
        public static Color BadgeFg => IsDarkMode ? Color.FromArgb(191, 219, 254) : Color.FromArgb(30, 58, 138);

        public static void ApplyTabHighlighting(TabControl tab)
        {
            tab.DrawMode = TabDrawMode.OwnerDrawFixed;
            tab.SizeMode = TabSizeMode.Normal;
            tab.Padding = new Point(14, 6);
            tab.DrawItem += (s, e) =>
            {
                if (e.Index < 0 || e.Index >= tab.TabPages.Count) return;
                bool isSelected = (e.Index == tab.SelectedIndex);
                var page = tab.TabPages[e.Index];

                Color bg = isSelected ? Color.FromArgb(37, 99, 235) : SurfaceAlt;
                Color fg = isSelected ? Color.White : TextSecondary;

                using var bBg = new SolidBrush(bg);
                using var borderPen = new Pen(isSelected ? Color.FromArgb(29, 78, 216) : Border);
                using var font = new Font("Segoe UI", 9.5f, isSelected ? FontStyle.Bold : FontStyle.Regular);

                e.Graphics.FillRectangle(bBg, e.Bounds);
                e.Graphics.DrawRectangle(borderPen, e.Bounds.X, e.Bounds.Y, e.Bounds.Width - 1, e.Bounds.Height - 1);

                TextRenderer.DrawText(
                    e.Graphics,
                    page.Text,
                    font,
                    e.Bounds,
                    fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            };
        }

        public static void StyleDataGridView(DataGridView dgv)
        {
            dgv.EnableHeadersVisualStyles = false;
            dgv.BackgroundColor = Surface;
            dgv.GridColor = GridLine;
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgv.RowHeadersVisible = false;

            dgv.ColumnHeadersDefaultCellStyle.BackColor = SurfaceAlt;
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = TextSecondary;
            dgv.ColumnHeadersDefaultCellStyle.SelectionBackColor = SurfaceAlt;
            dgv.ColumnHeadersDefaultCellStyle.SelectionForeColor = TextSecondary;

            dgv.DefaultCellStyle.BackColor = Surface;
            dgv.DefaultCellStyle.ForeColor = TextPrimary;
            dgv.DefaultCellStyle.SelectionBackColor = SelectionBg;
            dgv.DefaultCellStyle.SelectionForeColor = SelectionFg;

            dgv.AlternatingRowsDefaultCellStyle.BackColor = SurfaceRowAlt;
            dgv.AlternatingRowsDefaultCellStyle.ForeColor = TextPrimary;
            dgv.AlternatingRowsDefaultCellStyle.SelectionBackColor = SelectionBg;
            dgv.AlternatingRowsDefaultCellStyle.SelectionForeColor = SelectionFg;

            foreach (DataGridViewRow row in dgv.Rows)
            {
                var bg = row.DefaultCellStyle.BackColor;
                if (!bg.IsEmpty)
                {
                    if (bg == Color.FromArgb(239, 246, 255) || bg == Color.FromArgb(30, 58, 95))
                        row.DefaultCellStyle.BackColor = BadgeBg;
                    else if (IsNeutralColor(bg))
                        row.DefaultCellStyle.BackColor = SurfaceAlt;
                }

                if (!row.DefaultCellStyle.ForeColor.IsEmpty && IsNeutralColor(row.DefaultCellStyle.ForeColor))
                    row.DefaultCellStyle.ForeColor = TextPrimary;
            }
        }

        public static void ApplyTheme(Control root)
        {
            if (root == null || root.IsDisposed) return;
            ApplyThemeInternal(root);
        }

        private static void ApplyThemeInternal(Control c)
        {
            if (c is Form form)
            {
                form.BackColor = WindowBg;
                form.ForeColor = TextPrimary;
            }
            else if (c is MenuStrip ms)
            {
                if (IsDarkMode)
                {
                    ms.RenderMode = ToolStripRenderMode.Professional;
                    ms.Renderer = new ToolStripProfessionalRenderer(new DarkMenuColorTable());
                    ms.BackColor = Surface;
                    ms.ForeColor = TextPrimary;
                    ApplyToolStripItemsTheme(ms.Items, true);
                }
                else
                {
                    ms.RenderMode = ToolStripRenderMode.System;
                    ms.BackColor = SystemColors.MenuBar;
                    ms.ForeColor = TextPrimary;
                    ApplyToolStripItemsTheme(ms.Items, false);
                }
                return;
            }
            else if (c is StatusStrip ss)
            {
                if (IsDarkMode)
                {
                    ss.RenderMode = ToolStripRenderMode.Professional;
                    ss.Renderer = new ToolStripProfessionalRenderer(new DarkMenuColorTable());
                    ss.BackColor = Surface;
                    ss.ForeColor = TextPrimary;
                }
                else
                {
                    ss.RenderMode = ToolStripRenderMode.System;
                    ss.BackColor = SystemColors.Control;
                    ss.ForeColor = TextPrimary;
                }
                foreach (ToolStripItem item in ss.Items)
                {
                    if (item is ToolStripStatusLabel sl && IsNeutralColor(sl.ForeColor))
                        sl.ForeColor = TextPrimary;
                }
                return;
            }
            else if (c is DataGridView dgv)
            {
                StyleDataGridView(dgv);
                return;
            }
            else if (c is SplitContainer sc)
            {
                sc.BackColor = WindowBg;
                ApplyThemeInternal(sc.Panel1);
                ApplyThemeInternal(sc.Panel2);
                return;
            }
            else if (c is TabControl tc)
            {
                tc.BackColor = WindowBg;
                tc.ForeColor = TextPrimary;
                tc.Invalidate();
            }
            else if (c is TabPage tp)
            {
                tp.BackColor = WindowBg;
                tp.ForeColor = TextPrimary;
            }
            else if (c is Button btn)
            {
                if (btn.BackColor == Color.FromArgb(254, 242, 242) || btn.BackColor == Color.FromArgb(69, 26, 26))
                {
                    btn.BackColor = IsDarkMode ? Color.FromArgb(69, 26, 26) : Color.FromArgb(254, 242, 242);
                    btn.ForeColor = IsDarkMode ? Color.FromArgb(252, 165, 165) : Color.FromArgb(220, 38, 38);
                }
                else if (!btn.Enabled && btn.Tag is Color)
                {
                    btn.BackColor = IsDarkMode ? Color.FromArgb(45, 51, 62) : Color.FromArgb(226, 232, 240);
                    btn.ForeColor = TextMuted;
                }
                else if (IsNeutralColor(btn.BackColor) || Equals(btn.Tag, "neutral"))
                {
                    btn.Tag = "neutral";
                    btn.BackColor = SurfaceAlt;
                    btn.ForeColor = TextPrimary;
                    if (btn.FlatStyle == FlatStyle.Flat)
                        btn.FlatAppearance.BorderColor = Border;
                }
            }
            else if (c is TextBoxBase tb)
            {
                tb.BackColor = tb.ReadOnly ? SurfaceAlt : InputBg;
                tb.ForeColor = TextPrimary;
            }
            else if (c is ComboBox || c is NumericUpDown || c is DateTimePicker)
            {
                c.BackColor = InputBg;
                c.ForeColor = TextPrimary;
            }
            else if (c is CheckBox || c is RadioButton)
            {
                c.ForeColor = TextPrimary;
            }
            else if (c is Label lbl)
            {
                if (lbl.BackColor == Color.FromArgb(239, 246, 255) || lbl.BackColor == Color.FromArgb(30, 58, 95))
                {
                    lbl.BackColor = BadgeBg;
                    lbl.ForeColor = BadgeFg;
                }
                else if (!lbl.BackColor.IsEmpty && lbl.BackColor != Color.Transparent && IsNeutralColor(lbl.BackColor))
                {
                    lbl.BackColor = SurfaceAlt;
                    lbl.ForeColor = TextPrimary;
                }

                if (IsNeutralColor(lbl.ForeColor))
                {
                    bool isMuted = lbl.ForeColor == Color.FromArgb(100, 116, 139) || lbl.ForeColor == Color.FromArgb(148, 163, 184) || lbl.ForeColor == Color.Gray;
                    lbl.ForeColor = isMuted ? TextMuted : TextPrimary;
                }
            }
            else if (c is Panel || c is GroupBox)
            {
                bool isDivider = (c.Height <= 2 && (c.Dock == DockStyle.Top || c.Dock == DockStyle.Bottom)) ||
                                 (c.Width <= 2 && (c.Dock == DockStyle.Left || c.Dock == DockStyle.Right));
                if (isDivider)
                {
                    c.BackColor = Border;
                    return;
                }

                if (Equals(c.Tag, "content-bg"))
                {
                    c.BackColor = ContentBg;
                }
                else if (IsWindowBgColor(c.BackColor))
                {
                    c.BackColor = WindowBg;
                }
                else if (IsSurfaceAltColor(c.BackColor))
                {
                    c.BackColor = SurfaceAlt;
                }
                else if (IsSurfaceColor(c.BackColor))
                {
                    c.BackColor = Surface;
                }

                if (c is GroupBox)
                    c.ForeColor = TextPrimary;
            }

            foreach (Control child in c.Controls)
                ApplyThemeInternal(child);
        }

        private static void ApplyToolStripItemsTheme(ToolStripItemCollection items, bool dark)
        {
            foreach (ToolStripItem item in items)
            {
                if (dark)
                {
                    item.BackColor = Surface;
                    item.ForeColor = TextPrimary;
                }
                else
                {
                    item.BackColor = Color.Empty;
                    item.ForeColor = Color.Empty;
                }

                if (item is ToolStripDropDownItem dd && dd.HasDropDownItems)
                    ApplyToolStripItemsTheme(dd.DropDownItems, dark);
            }
        }

        private static bool IsNeutralColor(Color c)
        {
            if (c.IsEmpty || c == Color.Transparent) return false;
            if (c == SystemColors.ControlText || c == SystemColors.WindowText || c == SystemColors.Control || c == SystemColors.Window)
                return true;
            int max = Math.Max(c.R, Math.Max(c.G, c.B));
            int min = Math.Min(c.R, Math.Min(c.G, c.B));
            // Colores grises/neutros o azul pizarra muy poco saturados (ej. Slate 50..900)
            return (max - min) <= 32;
        }

        private static bool IsWindowBgColor(Color c) =>
            c == Color.FromArgb(245, 246, 248) ||
            c == Color.FromArgb(245, 247, 250) ||
            c == Color.FromArgb(240, 244, 248) ||
            c == Color.FromArgb(24, 27, 32);

        private static bool IsSurfaceAltColor(Color c) =>
            c == Color.FromArgb(241, 245, 249) ||
            c == Color.FromArgb(248, 250, 252) ||
            c == Color.FromArgb(40, 45, 54);

        private static bool IsSurfaceColor(Color c) =>
            c == Color.White ||
            c == Color.FromArgb(255, 255, 255) ||
            c == Color.FromArgb(32, 36, 43);

        private sealed class DarkMenuColorTable : ProfessionalColorTable
        {
            public override Color MenuStripGradientBegin => Color.FromArgb(32, 36, 43);
            public override Color MenuStripGradientEnd => Color.FromArgb(32, 36, 43);
            public override Color MenuBorder => Color.FromArgb(52, 58, 70);
            public override Color MenuItemBorder => Color.FromArgb(59, 130, 246);
            public override Color MenuItemSelected => Color.FromArgb(45, 52, 64);
            public override Color MenuItemSelectedGradientBegin => Color.FromArgb(45, 52, 64);
            public override Color MenuItemSelectedGradientEnd => Color.FromArgb(45, 52, 64);
            public override Color MenuItemPressedGradientBegin => Color.FromArgb(30, 58, 95);
            public override Color MenuItemPressedGradientEnd => Color.FromArgb(30, 58, 95);
            public override Color ToolStripDropDownBackground => Color.FromArgb(32, 36, 43);
            public override Color ImageMarginGradientBegin => Color.FromArgb(32, 36, 43);
            public override Color ImageMarginGradientMiddle => Color.FromArgb(32, 36, 43);
            public override Color ImageMarginGradientEnd => Color.FromArgb(32, 36, 43);
            public override Color SeparatorDark => Color.FromArgb(52, 58, 70);
            public override Color SeparatorLight => Color.FromArgb(52, 58, 70);
            public override Color StatusStripGradientBegin => Color.FromArgb(32, 36, 43);
            public override Color StatusStripGradientEnd => Color.FromArgb(32, 36, 43);
        }
    }
}
