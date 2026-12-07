using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace PAYROLL.UI
{
    public class DashboardCard : RoundedPanel
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public IconKind Icon { get; set; } = IconKind.Calendar;
        private bool showMiniBars;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowMiniBars
        {
            get => showMiniBars;
            set { showMiniBars = value; PlaceLabels(); Invalidate(); }
        }
        private string badge = "";
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Badge
        {
            get => badge;
            set { badge = value ?? ""; PlaceLabels(); Invalidate(); }
        }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Font ValueFont { get; set; } = Theme.ValueBig;

        private readonly Label titleLabel, valueLabel, subLabel;

        public DashboardCard()
        {
            Padding = new Padding(22, 18, 20, 16);
            titleLabel = new Label { AutoSize = false, BackColor = Color.White, ForeColor = Theme.TextGray, Font = Theme.Body, AutoEllipsis = true };
            valueLabel = new Label { AutoSize = false, BackColor = Color.White, ForeColor = Theme.TextDark, Font = Theme.ValueBig, AutoEllipsis = true };
            subLabel   = new Label { AutoSize = false, BackColor = Color.White, ForeColor = Theme.TextGray, Font = Theme.Body, AutoEllipsis = true };
            Controls.Add(titleLabel);
            Controls.Add(valueLabel);
            Controls.Add(subLabel);
            PlaceLabels();
            Resize += (s, e) => PlaceLabels();
            FontChanged += (s, e) => PlaceLabels();
            PaddingChanged += (s, e) => PlaceLabels();
        }

        private void PlaceLabels()
        {
            int scale = Math.Max(1, DeviceDpi);
            int iconSize = Math.Max(36, 44 * scale / 96);
            int gap = Math.Max(5, 9 * scale / 96);
            int left = Padding.Left;
            int top = Padding.Top;
            int width = Math.Max(0, ClientSize.Width - Padding.Left - Padding.Right);
            int titleHeight = Math.Max(1, TextRenderer.MeasureText("Ag", titleLabel.Font).Height);
            int valueHeight = Math.Max(1, TextRenderer.MeasureText("Ag", valueLabel.Font).Height);
            int subHeight = Math.Max(1, TextRenderer.MeasureText("Ag", subLabel.Font).Height +
                Math.Max(4, 4 * scale / 96));

            int textWidth = Math.Max(0, width - iconSize - gap);
            titleLabel.SetBounds(left, top, textWidth, titleHeight);
            int valueY = top + titleHeight + gap;
            int reservedBottom = (string.IsNullOrEmpty(Badge) ? 0 : Math.Max(22, 24 * scale / 96)) +
                                 (ShowMiniBars ? Math.Max(24, 30 * scale / 96) : 0);
            valueLabel.SetBounds(left, valueY, textWidth, valueHeight);
            int subY = valueY + valueHeight + Math.Max(2, 4 * scale / 96);
            int subBottom = ClientSize.Height - Padding.Bottom - reservedBottom;
            subLabel.SetBounds(left, subY, width, Math.Max(0, Math.Min(subHeight, subBottom - subY)));
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Title { set { titleLabel.Text = value; } }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Value { set { valueLabel.Text = value; valueLabel.Font = ValueFont; PlaceLabels(); } }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Sub   { set { subLabel.Text = value; } }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); // draws the white rounded card first
            var g = e.Graphics;

            float scale = Math.Max(1, DeviceDpi) / 96f;
            int iconSize = Math.Max(36, (int)(44 * scale));
            int inset = Math.Max(10, (int)(16 * scale));
            var box = new Rectangle(Width - inset - iconSize, inset, iconSize, iconSize);
            using (var path = Gfx.Round(new RectangleF(box.X, box.Y, box.Width, box.Height), 10))
            using (var b = new SolidBrush(Theme.AccentSoft)) g.FillPath(b, path);
            int glyphSize = Math.Max(16, (int)(20 * scale));
            Icons.Draw(g, Icon, new Rectangle(box.X + (box.Width - glyphSize) / 2,
                box.Y + (box.Height - glyphSize) / 2, glyphSize, glyphSize), Theme.Accent, 1.7f);

            if (ShowMiniBars) // decorative mini bar chart, bottom-right
            {
                int[] bars = { 9, 15, 11, 19, 13, 22 };
                int x = Width - Padding.Right - (int)(66 * scale), baseY = Height - (int)(16 * scale);
                foreach (int h in bars)
                {
                    using (var b = new SolidBrush(h == bars[bars.Length - 1] ? Theme.Accent : Color.FromArgb(185, 218, 232)))
                    using (var p = Gfx.Round(new RectangleF(x, baseY - h * scale, 7 * scale, h * scale), 3 * scale)) g.FillPath(b, p);
                    x += (int)(10 * scale);
                }
            }

            if (!string.IsNullOrEmpty(Badge))
            {
                var sz = TextRenderer.MeasureText(Badge, Theme.SmallBold);
                var rect = new RectangleF(Padding.Left, Height - 33 * scale, sz.Width + 16 * scale, 20 * scale);
                using (var path = Gfx.Round(rect, 9))
                using (var b = new SolidBrush(Theme.GreenBg)) g.FillPath(b, path);
                TextRenderer.DrawText(g, Badge, Theme.SmallBold, Rectangle.Round(rect), Theme.GreenText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }
}
