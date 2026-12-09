using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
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
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color GradientStart { get; set; } = Color.FromArgb(239, 246, 255);
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color GradientEnd { get; set; } = Color.FromArgb(219, 234, 254);
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color IconColor { get; set; } = Theme.AccentDark;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color IconTileColor { get; set; } = Color.FromArgb(175, 214, 255);
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color WatermarkColor { get; set; } = Color.FromArgb(62, 37, 99, 235);
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string TrendText { get; set; } = "";
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color TrendColor { get; set; } = Theme.GreenText;

        private readonly Label titleLabel, valueLabel, subLabel, trendLabel;

        public DashboardCard()
        {
            Padding = new Padding(22, 18, 20, 16);
            titleLabel = new Label { AutoSize = false, BackColor = Color.Transparent, ForeColor = Theme.TextDark, Font = Theme.BodyBold, AutoEllipsis = true };
            valueLabel = new Label { AutoSize = false, BackColor = Color.Transparent, ForeColor = Theme.TextDark, Font = Theme.ValueBig, AutoEllipsis = true };
            subLabel   = new Label { AutoSize = false, BackColor = Color.Transparent, ForeColor = Theme.TextGray, Font = Theme.Small, AutoEllipsis = true };
            trendLabel = new Label { AutoSize = false, BackColor = Color.Transparent, ForeColor = TrendColor, Font = Theme.SmallBold, AutoEllipsis = true };
            BackColorChanged += (s, e) =>
            {
                Invalidate();
            };
            Controls.Add(titleLabel);
            Controls.Add(valueLabel);
            Controls.Add(subLabel);
            Controls.Add(trendLabel);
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
            int valueHeight = Math.Max(1, TextRenderer.MeasureText("Ag", valueLabel.Font).Height);
            int titleHeight = Math.Max(1, TextRenderer.MeasureText("Ag", titleLabel.Font).Height);
            int subHeight = Math.Max(1, TextRenderer.MeasureText("Ag", subLabel.Font).Height +
                Math.Max(4, 4 * scale / 96));
            int trendHeight = Math.Max(1, TextRenderer.MeasureText("Ag", trendLabel.Font).Height);

            int textLeft = left + iconSize + gap;
            int textWidth = Math.Max(0, width - iconSize - gap);
            int valueY = top;
            int reservedBottom = (string.IsNullOrEmpty(Badge) ? 0 : Math.Max(22, 24 * scale / 96)) +
                                 (ShowMiniBars ? Math.Max(24, 30 * scale / 96) : 0);
            valueLabel.SetBounds(textLeft, valueY, textWidth, valueHeight);
            int titleY = valueY + valueHeight + Math.Max(2, 3 * scale / 96);
            titleLabel.SetBounds(textLeft, titleY, textWidth, titleHeight);
            int subY = titleY + titleHeight + Math.Max(1, 2 * scale / 96);
            subLabel.SetBounds(textLeft, subY, textWidth, subHeight);
            int trendY = subY + subHeight + Math.Max(1, 2 * scale / 96);
            int subBottom = ClientSize.Height - Padding.Bottom - reservedBottom;
            trendLabel.SetBounds(textLeft, trendY, textWidth, Math.Max(0, Math.Min(trendHeight, subBottom - trendY)));
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Title { set { titleLabel.Text = value; } }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Value { set { valueLabel.Text = value; valueLabel.Font = ValueFont; PlaceLabels(); } }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Sub   { set { subLabel.Text = value; } }
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Trend { set { TrendText = value ?? ""; trendLabel.Text = TrendText; trendLabel.ForeColor = TrendColor; PlaceLabels(); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); // draws the shadow and rounded base first
            var g = e.Graphics;
            var cardRect = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (var gradient = new LinearGradientBrush(cardRect, GradientStart, GradientEnd, 0f))
            using (var path = Gfx.Round(cardRect, CornerRadius))
            using (var border = new Pen(BorderColor))
            {
                g.FillPath(gradient, path);
                g.DrawPath(border, path);
            }

            float scale = Math.Max(1, DeviceDpi) / 96f;
            int iconSize = Math.Max(36, (int)(44 * scale));
            var box = new Rectangle(Padding.Left, Padding.Top, iconSize, iconSize);
            using (var path = Gfx.Round(new RectangleF(box.X, box.Y, box.Width, box.Height), 10))
            using (var b = new SolidBrush(IconTileColor)) g.FillPath(b, path);
            int glyphSize = Math.Max(16, (int)(20 * scale));
            Icons.Draw(g, Icon, new Rectangle(box.X + (box.Width - glyphSize) / 2,
                box.Y + (box.Height - glyphSize) / 2, glyphSize, glyphSize), IconColor, 1.7f);

            var watermark = new Rectangle(Math.Max(Width - 120, box.Right + 8), 30, 96, 96);
            Icons.Draw(g, Icon, watermark, WatermarkColor, 2.3f);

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
