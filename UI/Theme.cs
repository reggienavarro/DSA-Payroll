using System;
using System.Drawing;

namespace PAYROLL.UI
{
    // One central place for colors + fonts so the whole UI stays consistent.
    internal static class Theme
    {
        // One restrained business palette: dark brand surfaces, neutral workspaces,
        // and a single blue reserved for actions and active states.
        public static readonly Color Navy        = Color.FromArgb(15, 23, 42);
        public static readonly Color NavyHover   = Color.FromArgb(30, 41, 59);
        public static readonly Color SidebarProfile = Color.FromArgb(30, 41, 59);
        public static readonly Color SidebarText = Color.FromArgb(203, 213, 225);
        public static readonly Color Accent      = Color.FromArgb(37, 99, 235);
        public static readonly Color AccentDark  = Color.FromArgb(29, 78, 216);
        public static readonly Color AccentSoft  = Color.FromArgb(219, 234, 254);
        public static readonly Color Bg          = Color.FromArgb(248, 250, 252);
        public static readonly Color CardBorder  = Color.FromArgb(226, 232, 240);
        public static readonly Color TextDark    = Color.FromArgb(30, 41, 59);
        public static readonly Color TextGray    = Color.FromArgb(100, 116, 139);
        public static readonly Color GreenBg     = Color.FromArgb(220, 252, 231);
        public static readonly Color GreenText   = Color.FromArgb(21, 128, 61);
        public static readonly Color GreenBright = Color.FromArgb(34, 197, 94);
        public static readonly Color GreenLight  = Color.FromArgb(134, 239, 172);
        public static readonly Color AmberBg     = Color.FromArgb(254, 243, 199);
        public static readonly Color AmberText   = Color.FromArgb(180, 83, 9);
        public static readonly Color Amber       = Color.FromArgb(245, 158, 11);
        public static readonly Color RedBg       = Color.FromArgb(254, 226, 226);
        public static readonly Color RedText     = Color.FromArgb(220, 38, 38);
        public static readonly Color GridLine    = Color.FromArgb(236, 240, 243);
        public static readonly Color SearchBg    = Color.FromArgb(241, 245, 249);
        public static readonly Color Purple      = Color.FromArgb(124, 58, 237);
        public static readonly Color PurpleSoft  = Color.FromArgb(237, 233, 254);

        // ₱ = Philippine Peso (your existing code uses ₱).
        public static string Currency = "\u20B1";

        public static readonly Font H1        = new Font("Segoe UI Semibold", 19f);
        public static readonly Font H2        = new Font("Segoe UI Semibold", 15f);
        public static readonly Font ValueBig  = new Font("Segoe UI Semibold", 19f);
        public static readonly Font Body      = new Font("Segoe UI", 10f);
        public static readonly Font BodyBold  = new Font("Segoe UI Semibold", 10f);
        public static readonly Font Small     = new Font("Segoe UI", 9f);
        public static readonly Font SmallBold = new Font("Segoe UI Semibold", 9f);

        public static string Money(decimal v) => Currency + v.ToString("N2");
    }

    internal static class Gfx
    {
        public static System.Drawing.Drawing2D.GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new System.Drawing.Drawing2D.GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Color Lighten(Color c, float amount) =>
            Color.FromArgb(c.A,
                (int)(c.R + (255 - c.R) * amount),
                (int)(c.G + (255 - c.G) * amount),
                (int)(c.B + (255 - c.B) * amount));
    }
}
