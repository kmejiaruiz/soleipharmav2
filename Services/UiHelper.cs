using System.Drawing;
using System.Windows.Forms;

namespace SoleipharmaWin.Services
{
    public static class UiHelper
    {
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

                Color bg = isSelected ? Color.FromArgb(37, 99, 235) : Color.FromArgb(241, 245, 249);
                Color fg = isSelected ? Color.White : Color.FromArgb(51, 65, 85);

                using var bBg = new SolidBrush(bg);
                using var borderPen = new Pen(isSelected ? Color.FromArgb(29, 78, 216) : Color.FromArgb(203, 213, 225));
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
    }
}
