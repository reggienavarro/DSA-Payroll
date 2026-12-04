using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace PAYROLL.UI
{
    public class SidebarButton : Control
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public IconKind Icon { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Active { get; set; }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool TopNavigation { get; set; }
        private bool hover;

        public SidebarButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 46;
            Cursor = Cursors.Hand;
            Font = Theme.Body;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Color background = TopNavigation ? Parent?.BackColor ?? Theme.Bg : Theme.Navy;
            g.Clear(background);

            var highlight = TopNavigation
                ? new RectangleF(2, 5, Width - 4, Height - 10)
                : new RectangleF(10, 5, Width - 20, Height - 10);
            if (Active)
                using (var b = new SolidBrush(TopNavigation ? Theme.AccentSoft : Theme.Accent))
                using (var p = Gfx.Round(highlight, 9)) g.FillPath(b, p);
            else if (hover)
                using (var b = new SolidBrush(TopNavigation ? Color.FromArgb(241, 245, 249) : Theme.NavyHover))
                using (var p = Gfx.Round(highlight, 9)) g.FillPath(b, p);

            int iconSize = TopNavigation ? 16 : 18;
            int iconX = TopNavigation ? 11 : 20;
            Color inactiveColor = TopNavigation ? Theme.TextGray : Theme.SidebarText;
            Icons.Draw(g, Icon, new Rectangle(iconX, (Height - iconSize) / 2, iconSize, iconSize),
                Active ? (TopNavigation ? Theme.AccentDark : Color.White) : inactiveColor, 1.7f);

            var textColor = Active
                ? TopNavigation ? Theme.AccentDark : Color.White
                : hover && !TopNavigation ? Color.FromArgb(226, 232, 240) : inactiveColor;
            int textX = TopNavigation ? 33 : 48;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(textX, 0, Width - textX - 6, Height),
                textColor, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }
}