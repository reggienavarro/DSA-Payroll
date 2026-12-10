using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace PAYROLL.UI
{
    public class PayrollSummaryChart : Control
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Title { get; set; } = "Payroll Summary";
        private readonly List<(string Label, decimal Value, Color Color)> slices = new List<(string, decimal, Color)>();

        public PayrollSummaryChart()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void SetData(List<(string, decimal)>? rows)
        {
            slices.Clear();
            foreach (var r in rows ?? new List<(string, decimal)>())
                slices.Add((r.Item1, r.Item2, ColorFor(r.Item1)));
            Invalidate();
        }

        private static Color ColorFor(string label)
        {
            string s = (label ?? "").ToLowerInvariant();
            if (s.Contains("unpaid") || s.Contains("overdue") || s.Contains("fail")) return Color.FromArgb(239, 68, 68);
            if (s.Contains("paid"))  return Theme.Accent;
            if (s.Contains("pend"))  return Theme.Amber;
            if (s.Contains("net"))      return Theme.Accent;   
            if (s.Contains("overtime")) return Theme.Amber;    

            // Give department slices distinct, repeatable colors across refreshes.
            Color[] departmentColors =
            {
                Theme.Accent,
                Theme.GreenText,
                Theme.GreenBright,
                Theme.GreenLight
            };
            int hash = 0;
            foreach (char character in s) hash = (hash * 31 + character) & 0x7fffffff;
            return departmentColors[hash % departmentColors.Length];
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            g.Clear(Theme.Bg);
            using (var card = Gfx.Round(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 14))
            {
                using (var b = new SolidBrush(Color.White)) g.FillPath(b, card);
                using (var p = new Pen(Theme.CardBorder)) g.DrawPath(p, card);
            }
            using (var badge = Gfx.Round(new RectangleF(18, 15, 28, 28), 8))
            using (var b = new SolidBrush(Theme.AccentDark)) g.FillPath(b, badge);
            Icons.Draw(g, IconKind.Chart, new Rectangle(23, 20, 18, 18), Color.White, 1.6f);
            TextRenderer.DrawText(g, Title, Theme.H2, new Point(58, 16), Theme.TextDark);

            decimal total = slices.Sum(s => s.Value);
            bool hasData = total > 0 && slices.Count > 0;
            int dia = Math.Max(110, Math.Min(170, Math.Min(Height - 100, Width / 2 - 56)));
            var donut = new Rectangle(28, Math.Max(58, (Height - dia) / 2 + 8), dia, dia);

            if (hasData)
            {
                float start = -90;
                foreach (var s in slices)
                {
                    float sweep = (float)(360m * s.Value / total);
                    if (sweep <= 0) continue;
                    using (var p = new Pen(s.Color, 26f) { StartCap = LineCap.Flat, EndCap = LineCap.Flat })
                        g.DrawArc(p, donut, start, sweep);
                    start += sweep;
                }
            }
            else
            {
                using (var p = new Pen(Color.FromArgb(226, 232, 240), 26f))
                    g.DrawArc(p, donut, -90, 359.8f);
            }

            string centerPercent = hasData ? "100%" : "0%";
            string centerLabel = slices.Count == 0 ? "No data" : "Total";
            if (hasData)
            {
                var top = slices.OrderByDescending(s => s.Value).First();
                centerPercent = (int)Math.Round(100 * (double)(top.Value / total)) + "%";
                centerLabel = top.Label;
            }
            var centerFont = new Font("Segoe UI Semibold", 17f);
            int centerX = donut.X + dia / 2, centerY = donut.Y + dia / 2;
            // Keep a generous fixed text box inside the donut. A measured-width
            // box can be too tight for the percent sign at smaller card sizes.
            TextRenderer.DrawText(g, centerPercent, centerFont,
                new Rectangle(centerX - 58, centerY - 25, 116, 30),
                Theme.TextDark, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, centerLabel, Theme.Small,
                new Rectangle(centerX - 82, centerY + 3, 164, 24), Theme.TextGray,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            int lx = donut.Right + 24;
            int ly = Math.Max(62, (Height - Math.Max(1, slices.Count) * 46) / 2);
            if (hasData)
            {
                foreach (var s in slices)
                {
                    using (var b = new SolidBrush(s.Color)) g.FillEllipse(b, lx, ly + 5, 10, 10);
                    int labelWidth = Math.Max(40, Width - lx - 32);
                    TextRenderer.DrawText(g, s.Label, Theme.BodyBold,
                        new Rectangle(lx + 20, ly - 2, labelWidth, 20), Theme.TextDark,
                        TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    string detail = Theme.Money(s.Value) +
                                    "  ·  " + (int)Math.Round(100 * (double)(s.Value / total)) + "%";
                    TextRenderer.DrawText(g, detail, Theme.Small, new Point(lx + 20, ly + 18), Theme.TextGray);
                    ly += 46;
                }
            }
            if (!hasData)
            {
                using (var b = new SolidBrush(Color.FromArgb(148, 163, 184))) g.FillEllipse(b, lx, Height / 2 - 5, 10, 10);
                TextRenderer.DrawText(g, "No payroll summary data", Theme.Body,
                    new Rectangle(lx + 20, Height / 2 - 14, Math.Max(80, Width - lx - 28), 28), Theme.TextDark,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }
    }
}
