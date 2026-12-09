using System.Drawing;
using System.Windows.Forms;

namespace PAYROLL.UI
{
    public static class AuthBrandPanel
    {
        public static Panel Build(string tagline, (IconKind icon, string text)[] bullets)
        {
            // Keep the branding surface identical to the royal-blue Login button.
            var left = new Panel { Dock = DockStyle.Left, Width = 400, BackColor = Theme.Accent };

            var logoBox = new Panel { Size = new Size(56, 56), Location = new Point(48, 56), BackColor = Color.Transparent };
            logoBox.Paint += (s, e) =>
            {
                using var path = Gfx.Round(new RectangleF(0, 0, 56, 56), 14);
                using var b = new SolidBrush(Color.FromArgb(40, 255, 255, 255));
                e.Graphics.FillPath(b, path);
                Icons.Draw(e.Graphics, IconKind.Building, new Rectangle(14, 14, 28, 28), Color.White, 1.8f);
            };

            var brand = new Label
            {
                Text = "WORKFORCE PAYROLL",
                Font = new Font("Segoe UI", 19f, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(48, 130),
                BackColor = Color.Transparent
            };

            var taglineLabel = new Label
            {
                Text = tagline,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Color.White,
                Size = new Size(300, 50),
                Location = new Point(48, 168),
                BackColor = Color.Transparent
            };

            left.Controls.Add(logoBox);
            left.Controls.Add(brand);
            left.Controls.Add(taglineLabel);

            int fy = 268;
            foreach (var f in bullets)
            {
                var iconHost = new Panel { Location = new Point(48, fy), Size = new Size(32, 32), BackColor = Color.Transparent };
                iconHost.Paint += (s, e) =>
                {
                    using var path = Gfx.Round(new RectangleF(0, 0, 32, 32), 8);
                    using var b = new SolidBrush(Color.FromArgb(40, 255, 255, 255));
                    e.Graphics.FillPath(b, path);
                    Icons.Draw(e.Graphics, f.icon, new Rectangle(7, 7, 18, 18), Color.White, 1.6f);
                };
                var label = new Label
                {
                    Text = f.text,
                    Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                    ForeColor = Color.White,
                    Location = new Point(92, fy + 6),
                    Size = new Size(260, 40),
                    BackColor = Color.Transparent
                };
                left.Controls.Add(iconHost);
                left.Controls.Add(label);
                fy += 62;
            }

            return left;
        }
    }
}
