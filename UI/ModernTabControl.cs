using System.Drawing;
using System.Windows.Forms;

namespace PAYROLL.UI
{
    // Hosts tab pages while a separate button strip provides the modern tabs.
    // Keeping the standard TabControl means existing TabPage code still works.
    public class ModernTabControl : TabControl
    {
        public ModernTabControl()
        {
            DrawMode = TabDrawMode.OwnerDrawFixed;
            SizeMode = TabSizeMode.Fixed;
            ItemSize = new Size(1, 1);
            Padding = new Point(0, 0);
            Appearance = TabAppearance.FlatButtons;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            // The native header is intentionally one pixel high. Navigation is
            // drawn by the button strip above, avoiding the dated WinForms tabs.
            e.Graphics.Clear(Theme.Bg);
        }
    }
}
