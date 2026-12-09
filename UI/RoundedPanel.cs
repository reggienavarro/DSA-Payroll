using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PAYROLL.UI
{
    public class RoundedPanel : Panel
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int CornerRadius { get; set; } = 14;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color BorderColor { get; set; } = Theme.CardBorder;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color SurroundColor { get; set; } = Theme.Bg;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        // Flat outlined surfaces are more consistent and print better than a
        // shadow on every card. Use a shadow only for a floating dialog.
        public bool Shadow { get; set; } = false;

        public RoundedPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;   
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(SurroundColor);
            if (Shadow)
            {
                var shadowRect = new RectangleF(2.5f, 3.5f, Width - 5, Height - 5);
                using (var shadowPath = Gfx.Round(shadowRect, CornerRadius))
                using (var shadow = new SolidBrush(Color.FromArgb(18, 20, 38, 55)))
                    g.FillPath(shadow, shadowPath);
            }
            var rect = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
            using (var path = Gfx.Round(rect, CornerRadius))
            {
                using (var b = new SolidBrush(BackColor)) g.FillPath(b, path);
                using (var p = new Pen(BorderColor)) g.DrawPath(p, path);
            }
            base.OnPaint(e);
        }
    }
}
