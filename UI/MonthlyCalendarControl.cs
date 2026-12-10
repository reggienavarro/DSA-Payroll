using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PAYROLL.UI
{
    // A full-width calendar for the Attendance DTR card. The native
    // MonthCalendar control keeps a fixed-size window and leaves unused white
    // space, so this control paints the month grid into its entire client area.
    public sealed class MonthlyCalendarControl : Control
    {
        private readonly HashSet<DateTime> markedDates = new();
        private readonly Dictionary<DateTime, Rectangle> dateBounds = new();
        private DateTime displayedMonth;
        private DateTime selectionStart;
        private Rectangle previousMonthBounds;
        private Rectangle nextMonthBounds;

        public DateTime SelectionStart => selectionStart;

        public event EventHandler? DateChanged;

        public MonthlyCalendarControl()
        {
            DateTime today = DateTime.Today;
            displayedMonth = new DateTime(today.Year, today.Month, 1);
            selectionStart = today;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void RemoveAllBoldedDates()
        {
            markedDates.Clear();
            Invalidate();
        }

        public void AddBoldedDate(DateTime date)
        {
            markedDates.Add(date.Date);
        }

        public void UpdateBoldedDates() => Invalidate();

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            int width = ClientSize.Width;
            int height = ClientSize.Height;
            if (width <= 20 || height <= 20) return;

            const int horizontalPadding = 10;
            const int headerHeight = 48;
            const int weekdayHeight = 28;
            const int footerHeight = 34;
            Rectangle content = new Rectangle(
                horizontalPadding, 0,
                Math.Max(1, width - horizontalPadding * 2), height);

            previousMonthBounds = new Rectangle(content.Left, 8, 34, 32);
            nextMonthBounds = new Rectangle(content.Right - 34, 8, 34, 32);
            DrawButton(g, previousMonthBounds, "<");
            DrawButton(g, nextMonthBounds, ">");

            using (var monthFont = new Font("Segoe UI Semibold", 11f))
            using (var monthBrush = new SolidBrush(Theme.TextDark))
            {
                TextRenderer.DrawText(g, displayedMonth.ToString("MMMM yyyy"), monthFont,
                    new Rectangle(content.Left + 38, 8, Math.Max(1, content.Width - 76), 32),
                    Theme.TextDark, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            string[] weekdays = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
            int gridTop = headerHeight + weekdayHeight;
            int gridHeight = Math.Max(42, height - gridTop - footerHeight);
            int cellWidth = Math.Max(1, content.Width / 7);
            int cellHeight = Math.Max(1, gridHeight / 6);

            using (var weekdayFont = new Font("Segoe UI Semibold", 8.5f))
            {
                for (int column = 0; column < 7; column++)
                {
                    Rectangle dayHeader = new Rectangle(
                        content.Left + column * cellWidth, headerHeight,
                        column == 6 ? content.Right - (content.Left + column * cellWidth) : cellWidth,
                        weekdayHeight);
                    TextRenderer.DrawText(g, weekdays[column], weekdayFont, dayHeader,
                        Theme.TextGray, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }

            using (var gridPen = new Pen(Color.FromArgb(241, 245, 249)))
            {
                for (int row = 0; row <= 6; row++)
                {
                    int y = gridTop + Math.Min(gridHeight, row * cellHeight);
                    g.DrawLine(gridPen, content.Left, y, content.Right, y);
                }
                for (int column = 0; column <= 7; column++)
                {
                    int x = content.Left + Math.Min(content.Width, column * cellWidth);
                    g.DrawLine(gridPen, x, gridTop, x, gridTop + gridHeight);
                }
            }

            dateBounds.Clear();
            DateTime firstDay = displayedMonth;
            int firstOffset = (int)firstDay.DayOfWeek;
            using (var regularFont = new Font("Segoe UI", 9.5f))
            using (var markedFont = new Font("Segoe UI Semibold", 9.5f))
            {
                for (int index = 0; index < 42; index++)
                {
                    DateTime date = firstDay.AddDays(index - firstOffset).Date;
                    int row = index / 7;
                    int column = index % 7;
                    int x = content.Left + column * cellWidth;
                    int y = gridTop + row * cellHeight;
                    int currentCellWidth = column == 6 ? content.Right - x : cellWidth;
                    int currentCellHeight = row == 5 ? gridTop + gridHeight - y : cellHeight;
                    Rectangle cell = new Rectangle(x, y, currentCellWidth, currentCellHeight);
                    dateBounds[date] = cell;

                    bool isCurrentMonth = date.Month == displayedMonth.Month && date.Year == displayedMonth.Year;
                    bool isSelected = date == selectionStart.Date;
                    bool isMarked = markedDates.Contains(date);
                    Rectangle dayBounds = new Rectangle(cell.X + 2, cell.Y + 3,
                        Math.Max(1, cell.Width - 4), Math.Max(1, cell.Height - 6));

                    if (isSelected)
                    {
                        Rectangle highlight = new Rectangle(
                            cell.X + Math.Max(2, (cell.Width - 30) / 2),
                            cell.Y + Math.Max(2, (cell.Height - 30) / 2), 30, 30);
                        using var path = RoundedRectangle(highlight, 9);
                        using var brush = new SolidBrush(Theme.Accent);
                        g.FillPath(brush, path);
                    }

                    Color textColor = isSelected
                        ? Color.White
                        : isCurrentMonth ? Theme.TextDark : Color.FromArgb(180, 190, 204);
                    TextRenderer.DrawText(g, date.Day.ToString(), isMarked ? markedFont : regularFont,
                        dayBounds, textColor,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                    if (isMarked && !isSelected)
                    {
                        using var marker = new SolidBrush(Theme.Accent);
                        g.FillEllipse(marker, cell.X + cell.Width / 2 - 2, cell.Bottom - 8, 4, 4);
                    }
                }
            }

            using (var footerPen = new Pen(Theme.CardBorder))
                g.DrawLine(footerPen, content.Left, height - footerHeight, content.Right, height - footerHeight);
            TextRenderer.DrawText(g, "Today: " + DateTime.Today.ToString("MMMM d, yyyy"), Theme.Small,
                new Rectangle(content.Left + 2, height - footerHeight + 5, Math.Max(1, content.Width / 2), footerHeight - 6),
                Theme.TextGray, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            int legendX = content.Right - 78;
            using (var legendBrush = new SolidBrush(Theme.Accent))
                g.FillEllipse(legendBrush, legendX, height - footerHeight + 14, 6, 6);
            TextRenderer.DrawText(g, "Holiday", Theme.Small,
                new Rectangle(legendX + 12, height - footerHeight + 5, 64, footerHeight - 6),
                Theme.TextGray, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (previousMonthBounds.Contains(e.Location))
            {
                MoveMonth(-1);
                return;
            }
            if (nextMonthBounds.Contains(e.Location))
            {
                MoveMonth(1);
                return;
            }
            foreach (var pair in dateBounds)
            {
                if (!pair.Value.Contains(e.Location)) continue;
                SelectDate(pair.Key);
                return;
            }
        }

        private void MoveMonth(int offset)
        {
            displayedMonth = displayedMonth.AddMonths(offset);
            int day = Math.Min(selectionStart.Day, DateTime.DaysInMonth(displayedMonth.Year, displayedMonth.Month));
            selectionStart = new DateTime(displayedMonth.Year, displayedMonth.Month, day);
            Invalidate();
            DateChanged?.Invoke(this, EventArgs.Empty);
        }

        private void SelectDate(DateTime date)
        {
            displayedMonth = new DateTime(date.Year, date.Month, 1);
            selectionStart = date.Date;
            Invalidate();
            DateChanged?.Invoke(this, EventArgs.Empty);
        }

        private static void DrawButton(Graphics g, Rectangle bounds, string text)
        {
            using (var path = RoundedRectangle(bounds, 8))
            using (var brush = new SolidBrush(Theme.AccentSoft))
                g.FillPath(brush, path);
            TextRenderer.DrawText(g, text, new Font("Segoe UI Semibold", 11f), bounds,
                Theme.AccentDark, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
