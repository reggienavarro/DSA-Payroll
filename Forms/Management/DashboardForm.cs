using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PAYROLL.UI;

namespace PAYROLL
{
    // Redesigned dashboard matching the reference image, built in code only
    // (no .Designer.cs). The class name is unchanged, so LoginForm keeps
    // working with zero edits.
    public class DashboardForm : Form
    {
        private static readonly Font WorkspaceBody = new Font("Segoe UI", 10.5f);
        private static readonly Font WorkspaceBodyBold = new Font("Segoe UI Semibold", 10.5f);
        private static readonly Font WorkspaceSmall = new Font("Segoe UI", 9.5f);
        private static readonly Font WorkspaceSmallBold = new Font("Segoe UI Semibold", 9.5f);

        // ----- controls created in BuildMain() (assigned there, hence null!) -----
        private Label headerTitle = null!;
        private DashboardCard dateCard = null!, netPayCard = null!, grossPayCard = null!;
        private PaymentHistoryChart payrollChart = null!;
        private PayrollSummaryChart summaryChart = null!;
        private ComboBox payrollPeriodCombo = null!;
        private DashboardData? loadedDashboardData;
        private DataGridView employeeGrid = null!;
        private RoundedPanel employeeSection = null!;
        private Label employeeCountLabel = null!;
        private LinkLabel employeeViewAllLink = null!;
        private Label warningBanner = null!;
        private ProfileChip profileChip = null!;
        private NotificationBell bell = null!;
        private readonly System.Windows.Forms.Timer notificationTimer = new() { Interval = 30000 };
        private readonly System.Windows.Forms.Timer payrollReleaseTimer = new() { Interval = 300000 };
        private bool payrollReleaseRunning;
        private (int TicketLow, int TicketMedium, int TicketHigh, int Overtime, int Leave, int Undertime)? announcedNotifications;
        private SidebarButton[] navButtons = Array.Empty<SidebarButton>();
        private SidebarButton? leaveNavigationButton;

        private readonly Panel contentHost = new Panel();      // dashboard view OR embedded EmployeeManagementForm
        private readonly Panel dashboardContent = new Panel(); // cards + charts + employee table
        private Panel mainSurface = null!;
        private TableLayoutPanel dashboardTopRow = null!, dashboardAnalytics = null!, dashboardBottomRow = null!;
        private bool fittingDashboardViewport;
        private Panel? ticketsContent;                         // built lazily on first visit
        private Panel? payslipsContent;                        // built lazily on first visit
        private CompanyPanel? companyContent;                  // built lazily on first visit
        private CompanyPanel? attendanceContent;              // built lazily on first Attendance visit
        private LeaveRequestsPanel? leaveRequestsContent;
        private TextBox ticketSearchBox = null!;
        private ComboBox ticketDepartmentFilter = null!;
        private FlowLayoutPanel pendingTicketCards = null!, resolvedTicketCards = null!;
        private Label pendingTicketCount = null!, resolvedTicketCount = null!;
        private List<TicketRow> allTickets = new();
        private bool loadingTicketFilters;
        private DataGridView payslipsGrid = null!;
        private Form? hostedEmployeeForm;                      // EmployeeManagementForm, embedded in the dashboard
        private bool loggingOut;
        private readonly int? signedInEmployeeId;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CurrentUser { get; set; }

        // Default "Admin" keeps LoginForm compiling without any change.
        public DashboardForm(string loggedInUser = "Admin", int? loggedInEmployeeId = null)
        {
            CurrentUser = loggedInUser;
            signedInEmployeeId = loggedInEmployeeId;
            Text = "Payroll Dashboard";                     // same title as before
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = Screen.FromPoint(Cursor.Position).Bounds;
            BackColor = Theme.Bg;
            Font = Theme.Body;

            BuildMain();
            BuildTopNavigation();

            Load += (s, e) =>
            {
                RefreshData(); // old form loaded stats on startup too
                FitDashboardViewport();
            };

            // Pending management work: update the bell on launch and recheck every 30 seconds.
            Shown += (s, e) =>
            {
                RefreshNotifications();
                notificationTimer.Start();
                RunAutomaticPayrollRelease(showErrors: true);
                payrollReleaseTimer.Start();
            };
            notificationTimer.Tick += (s, e) => RefreshNotifications();
            payrollReleaseTimer.Tick += (s, e) => RunAutomaticPayrollRelease(showErrors: false);
            FormClosed += (s, e) =>
            {
                notificationTimer.Dispose();
                payrollReleaseTimer.Dispose();
            };

            FormClosing += (s, e) =>
            {
                // The old app left a hidden LoginForm running when the dashboard
                // was closed with X. This ends the app instead. Remove if unwanted.
                if (!loggingOut) Application.Exit();
            };
        }

        // ------------------------------------------------------------------
        // MODERN APP SHELL — dark sidebar + search top bar
        // ------------------------------------------------------------------
        private void BuildTopNavigation()
        {
            var sidebar = new Panel
            {
                Dock = DockStyle.Left, Width = 210, BackColor = Theme.Navy,
                Padding = Padding.Empty
            };
            var brand = new Panel { Dock = DockStyle.Top, Height = 158, BackColor = Theme.Navy };
            brand.Paint += (s, e) =>
            {
                using (var path = Gfx.Round(new RectangleF(27, 20, 48, 48), 14))
                using (var b = new SolidBrush(Theme.AccentDark)) e.Graphics.FillPath(b, path);
                Icons.Draw(e.Graphics, IconKind.Grid, new Rectangle(38, 31, 26, 26), Color.White, 1.9f);
                TextRenderer.DrawText(e.Graphics, "PayrollPro", new Font("Segoe UI Semibold", 18f),
                    new Point(27, 82), Color.White);
                TextRenderer.DrawText(e.Graphics, "Manage. Pay. Grow.", Theme.Small,
                    new Point(28, 111), Theme.SidebarText);
            };

            var items = new (string key, string text, IconKind icon)[]
            {
                ("overview", "Dashboard", IconKind.Grid),
                ("employee", "Employees", IconKind.Users),
                ("payroll", "Payroll", IconKind.Card),
                ("attendance", "Attendance", IconKind.Calendar),
                ("tickets", "Tickets", IconKind.Bell),
                ("leave", "Leave Requests", IconKind.Calendar),
                ("company", "Company Settings", IconKind.Sliders),
            };

            var nav = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
                WrapContents = false, AutoScroll = true, BackColor = Theme.Navy,
                Padding = new Padding(0, 10, 0, 8)
            };
            nav.Controls.Add(new Label
            {
                Text = "WORKSPACE", Font = new Font("Segoe UI Semibold", 8.5f),
                ForeColor = Color.FromArgb(120, 143, 180), BackColor = Theme.Navy,
                Width = sidebar.Width - 32, Height = 18, Margin = new Padding(18, 0, 0, 1)
            });
            var buttons = new List<SidebarButton>();
            for (int i = 0; i < items.Length; i++)
            {
                var it = items[i];
                if (i == 4)
                {
                    nav.Controls.Add(new Label
                    {
                        Text = "MORE", Font = new Font("Segoe UI Semibold", 8.5f),
                        ForeColor = Color.FromArgb(120, 143, 180), BackColor = Theme.Navy,
                        Width = sidebar.Width - 32, Height = 18, Margin = new Padding(18, 5, 0, 1)
                    });
                }
                var btn = new SidebarButton
                {
                    Text = it.text, Icon = it.icon, Tag = it.key,
                    Font = Theme.BodyBold, Width = sidebar.Width, Height = 44,
                    TopNavigation = false, Margin = Padding.Empty
                };
                btn.Click += (s, e) => Navigate(it.key);
                nav.Controls.Add(btn);
                buttons.Add(btn);
                if (it.key == "leave") leaveNavigationButton = btn;
            }
            navButtons = buttons.ToArray();
            navButtons[0].Active = true;

            var sidebarFooter = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = Theme.Navy };

            var sidebarLogout = new SidebarButton
            {
                Text = "Logout", Icon = IconKind.Logout, Font = Theme.BodyBold,
                Width = sidebar.Width, Height = 46, TopNavigation = false,
                Location = new Point(0, 6), Margin = Padding.Empty
            };
            sidebarLogout.Click += (s, e) => Logout();
            sidebarFooter.Controls.Add(sidebarLogout);
            sidebar.Controls.Add(nav);
            sidebar.Controls.Add(sidebarFooter);
            sidebar.Controls.Add(brand);

            var topBar = new Panel { Dock = DockStyle.Top, Height = 76, BackColor = Color.White };
            topBar.Paint += (s, e) =>
            {
                using var border = new Pen(Theme.CardBorder);
                e.Graphics.DrawLine(border, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
            };
            var searchHost = new Panel
            {
                Location = new Point(26, 19), Size = new Size(340, 38),
                BackColor = Theme.SearchBg
            };
            searchHost.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var path = Gfx.Round(new RectangleF(0, 0, searchHost.Width - 1, searchHost.Height - 1), 19);
                using var brush = new SolidBrush(Theme.SearchBg);
                e.Graphics.FillPath(brush, path);
                Icons.Draw(e.Graphics, IconKind.Search, new Rectangle(15, 9, 20, 20), Theme.TextDark, 1.8f);
            };
            var search = new TextBox
            {
                Location = new Point(44, 5), Width = searchHost.Width - 58, Height = 28,
                BorderStyle = BorderStyle.None, BackColor = Theme.SearchBg, Font = WorkspaceBody,
                PlaceholderText = "Search employees, departments..."
            };
            searchHost.Controls.Add(search);

            var right = new FlowLayoutPanel
            {
                Dock = DockStyle.Right, AutoSize = true, WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight, BackColor = Color.White,
                Padding = new Padding(0, 15, 24, 0)
            };
            bell = new NotificationBell { Icon = IconKind.Bell, Size = new Size(46, 46), Margin = new Padding(0, 0, 10, 0) };
            bell.Click += (s, e) => OpenNotifications();
            profileChip = new ProfileChip
            {
                Size = new Size(150, 46), Margin = new Padding(0, 0, 0, 0),
                UserName = CurrentUser, BackColor = Color.White
            };
            var profileMenu = new ContextMenuStrip();
            profileMenu.Items.Add(new ToolStripMenuItem("Signed in as " + CurrentUser) { Enabled = false });
            profileMenu.Items.Add(new ToolStripSeparator());
            var logoutItem = new ToolStripMenuItem("Log out");
            logoutItem.Click += (s, e) => Logout();
            profileMenu.Items.Add(logoutItem);
            profileChip.Click += (s, e) => profileMenu.Show(profileChip, new Point(0, profileChip.Height));

            right.Controls.Add(bell);
            right.Controls.Add(profileChip);
            topBar.Controls.Add(searchHost);
            topBar.Controls.Add(right);

            // Keep the sidebar and the workspace header in separate dock regions.
            // This prevents the header/search pill from covering the sidebar at the top.
            Controls.Remove(mainSurface);
            var workspace = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            workspace.Controls.Add(mainSurface);
            workspace.Controls.Add(topBar);
            var shell = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            shell.Controls.Add(workspace);
            shell.Controls.Add(sidebar);
            Controls.Add(shell);
        }

        // ------------------------------------------------------------------
        // MAIN AREA (header + content host)
        // ------------------------------------------------------------------
        private void BuildMain()
        {
            var main = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(24, 14, 24, 16) };
            mainSurface = main;

            // ----- section title -----
            var header = new Panel { Dock = DockStyle.Top, Height = 76, BackColor = Theme.Bg };
            var headerIcon = new Panel { Location = new Point(0, 12), Size = new Size(48, 48), BackColor = Theme.Bg };
            headerIcon.Paint += (s, e) =>
            {
                using var brush = new SolidBrush(Theme.Accent);
                e.Graphics.FillRectangle(brush, 2, 2, 20, 20);
                e.Graphics.FillRectangle(brush, 26, 2, 20, 20);
                e.Graphics.FillRectangle(brush, 2, 26, 20, 20);
                e.Graphics.FillRectangle(brush, 26, 26, 20, 20);
            };
            headerTitle = new Label
            {
                Text = "Payroll Dashboard", Font = new Font("Segoe UI Semibold", 24f), ForeColor = Theme.TextDark,
                AutoSize = true, Location = new Point(64, 5), BackColor = Theme.Bg
            };
            var headerSubtitle = new Label
            {
                Text = "Welcome back, " + CurrentUser + "! Here's what's happening today.",
                Font = WorkspaceBody, ForeColor = Theme.AccentDark, AutoSize = true,
                Location = new Point(65, 45), BackColor = Theme.Bg
            };
            var headerFilter = new ComboBox
            {
                Width = 150, Height = 34, DropDownStyle = ComboBoxStyle.DropDownList,
                Font = WorkspaceBodyBold, BackColor = Color.White, Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            headerFilter.Items.AddRange(new object[] { "This Month", "This Year" });
            headerFilter.SelectedIndex = 0;
            header.Resize += (s, e) => headerFilter.Location = new Point(header.ClientSize.Width - headerFilter.Width, 19);
            header.Controls.Add(headerIcon);
            header.Controls.Add(headerTitle);
            header.Controls.Add(headerSubtitle);
            header.Controls.Add(headerFilter);

            // ----- warning banner: only shows up if a DB query actually fails -----
            warningBanner = new Label
            {
                Dock = DockStyle.Top, Height = 32, Visible = false,
                BackColor = Theme.RedBg, ForeColor = Theme.RedText, Font = Theme.SmallBold,
                TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0)
            };

            // ----- content host: dashboard view OR the embedded employee management screen -----
            contentHost.Dock = DockStyle.Fill;
            contentHost.BackColor = Theme.Bg;

            dashboardContent.Dock = DockStyle.Fill;
            dashboardContent.BackColor = Theme.Bg;
            dashboardContent.AutoScroll = true;
            contentHost.Controls.Add(dashboardContent);

            // --- employee table (added first: Dock=Top stacks in reverse order) ---
            employeeSection = new RoundedPanel
            {
                Dock = DockStyle.Top, Height = 340,
                Padding = new Padding(16, 52, 16, 14), Margin = Padding.Empty
            };
            var empTitle = new Label
            {
                Text = "Employee List", Font = Theme.H2, ForeColor = Theme.TextDark,
                AutoSize = true, BackColor = Color.White, Location = new Point(58, 18)
            };
            var empIcon = new Panel { Location = new Point(20, 20), Size = new Size(28, 28), BackColor = Color.White };
            empIcon.Paint += (s, e) => Icons.Draw(e.Graphics, IconKind.Card,
                new Rectangle(2, 2, 24, 24), Theme.AccentDark, 2f);
            employeeCountLabel = new Label { Font = Theme.Small, ForeColor = Theme.TextGray, AutoSize = true, BackColor = Color.White };
            employeeViewAllLink = new LinkLabel
            {
                Text = "View All  →", AutoSize = true, Font = WorkspaceBodyBold,
                LinkColor = Theme.AccentDark, ActiveLinkColor = Theme.Accent,
                BackColor = Color.White, Cursor = Cursors.Hand, Padding = Padding.Empty
            };
            employeeViewAllLink.Click += (s, e) => Navigate("employee");
            employeeSection.Resize += (s, e) => LayoutEmployeeHeader();

            employeeGrid = new DataGridView { Dock = DockStyle.Fill };
            GridStyle.Apply(employeeGrid);
            employeeGrid.CellPainting += GridStyle.PaintStatusBadges; // activates if a Status column exists
            employeeGrid.DataError += (s, e) => { e.ThrowException = false; };
            employeeGrid.CellFormatting += EmployeeGrid_CellFormatting;
            employeeGrid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex < 0 || employeeGrid.Rows[e.RowIndex].DataBoundItem is not DataRowView row)
                    return;
                NavigateToEmployee(Convert.ToInt32(row["EmployeeID"]));
            };

            employeeSection.Controls.Add(employeeGrid);
            employeeSection.Controls.Add(empIcon);
            employeeSection.Controls.Add(empTitle);
            employeeSection.Controls.Add(employeeCountLabel);
            employeeSection.Controls.Add(employeeViewAllLink);

            // --- analytics row: line chart (65%) + donut (35%) ---
            var analytics = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 207, ColumnCount = 2,
                BackColor = Theme.Bg, Padding = Padding.Empty, Margin = new Padding(0, 0, 0, 12)
            };
            analytics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65f));
            analytics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35f));

            var trendPanel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Margin = new Padding(0, 0, 10, 0) };
            var trendToolbar = new Panel { Dock = DockStyle.Top, Height = 36, BackColor = Theme.Bg };
            var trendLabel = new Label
            {
                Text = "View", Location = new Point(4, 8), AutoSize = true,
                Font = Theme.SmallBold, ForeColor = Theme.TextGray, BackColor = Theme.Bg
            };
            payrollPeriodCombo = new ComboBox
            {
                Location = new Point(60, 4), Width = 150, Height = 28,
                DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Small
            };
            payrollPeriodCombo.Items.AddRange(new object[] { "By cutoff", "By month", "By year" });
            payrollPeriodCombo.SelectedIndex = 1; // Monthly is the most useful company-wide default.
            headerFilter.SelectedIndexChanged += (s, e) =>
            {
                payrollPeriodCombo.SelectedItem = headerFilter.SelectedIndex == 1 ? "By year" : "By month";
            };
            trendToolbar.Controls.Add(trendLabel);
            trendToolbar.Controls.Add(payrollPeriodCombo);

            payrollChart = new PaymentHistoryChart { Dock = DockStyle.Fill, Title = "Payroll Overview" };
            trendPanel.Controls.Add(payrollChart);
            trendPanel.Controls.Add(trendToolbar);
            payrollPeriodCombo.SelectedIndexChanged += (s, e) => UpdatePayrollTrend();

            summaryChart = new PayrollSummaryChart
            {
                Dock = DockStyle.Fill, Margin = Padding.Empty, Title = "Latest Payroll by Department"
            };

            analytics.Controls.Add(trendPanel, 0, 0);
            analytics.Controls.Add(summaryChart, 1, 0);
            dashboardAnalytics = analytics;

            // --- top row: three summary cards ---
            var topRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 138, ColumnCount = 3,
                BackColor = Theme.Bg, Padding = Padding.Empty, Margin = new Padding(0, 0, 0, 12)
            };
            topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34f));

            dateCard = new DashboardCard
            {
                Dock = DockStyle.Fill, Icon = IconKind.Users,
                Margin = new Padding(0, 0, 10, 0), ValueFont = Theme.ValueBig,
                BackColor = Color.FromArgb(239, 246, 255),
                BorderColor = Color.FromArgb(185, 211, 250),
                GradientStart = Color.FromArgb(239, 246, 255),
                GradientEnd = Color.FromArgb(219, 234, 254),
                IconColor = Theme.AccentDark,
                IconTileColor = Color.FromArgb(190, 218, 255),
                WatermarkColor = Color.FromArgb(48, 37, 99, 235),
                TrendText = "↑ 0%", TrendColor = Theme.GreenText
            };
            dateCard.Title = "Total Employees";
            dateCard.Value = "0";
            dateCard.Sub = "Active employees";

            netPayCard = new DashboardCard
            {
                Dock = DockStyle.Fill, Icon = IconKind.Card,
                Margin = new Padding(0, 0, 10, 0), ValueFont = Theme.ValueBig,
                BackColor = Color.FromArgb(236, 253, 245),
                BorderColor = Color.FromArgb(183, 231, 218),
                GradientStart = Color.FromArgb(236, 253, 245),
                GradientEnd = Color.FromArgb(209, 250, 229),
                IconColor = Color.FromArgb(5, 150, 105),
                IconTileColor = Color.FromArgb(204, 244, 228),
                WatermarkColor = Color.FromArgb(48, 5, 150, 105),
                TrendText = "↑ 0%", TrendColor = Theme.GreenText
            };
            netPayCard.Title = "Total Net Pay";

            grossPayCard = new DashboardCard
            {
                Dock = DockStyle.Fill, Icon = IconKind.Chart, ValueFont = Theme.ValueBig,
                Margin = new Padding(0, 0, 10, 0), BackColor = Color.FromArgb(245, 243, 255),
                BorderColor = Color.FromArgb(215, 197, 250),
                GradientStart = Color.FromArgb(245, 243, 255),
                GradientEnd = Color.FromArgb(237, 233, 254),
                IconColor = Theme.Purple,
                IconTileColor = Color.FromArgb(235, 225, 255),
                WatermarkColor = Color.FromArgb(48, 124, 58, 237),
                TrendText = "↑ 0%", TrendColor = Theme.Purple
            };
            grossPayCard.Title = "Total Gross Pay";
            dateCard.Trend = "↑ 0%";
            netPayCard.Trend = "↑ 0%";
            grossPayCard.Trend = "↑ 0%";

            topRow.Controls.Add(dateCard, 0, 0);
            topRow.Controls.Add(netPayCard, 1, 0);
            topRow.Controls.Add(grossPayCard, 2, 0);
            dashboardTopRow = topRow;

            // Reverse docking order: KPI cards, charts, then the employee/action row.
            var bottomRow = BuildDashboardBottomRow(employeeSection);
            dashboardBottomRow = bottomRow;
            dashboardContent.Controls.Add(bottomRow);
            dashboardContent.Controls.Add(analytics);
            dashboardContent.Controls.Add(topRow);
            dashboardContent.Resize += (s, e) => FitDashboardViewport();

            main.Controls.Add(contentHost);   // fill first...
            main.Controls.Add(warningBanner); // ...then this strip sits just below the header...
            main.Controls.Add(header);        // ...then top → header sits above everything
            Controls.Add(main);             // the top navigation is added afterwards and owns the top edge
        }

        private TableLayoutPanel BuildDashboardBottomRow(RoundedPanel employeePanel)
        {
            employeePanel.Dock = DockStyle.Fill;
            employeePanel.Margin = new Padding(0, 0, 12, 0);

            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 250, ColumnCount = 2, RowCount = 1,
                BackColor = Theme.Bg, Padding = Padding.Empty, Margin = Padding.Empty
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68f));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));

            var quickActions = new RoundedPanel
            {
                Dock = DockStyle.Fill, BackColor = Color.White, SurroundColor = Theme.Bg,
                BorderColor = Theme.CardBorder, CornerRadius = 14, Shadow = false,
                Padding = new Padding(14, 14, 14, 12)
            };
            var quickTitle = new Label
            {
                Text = "Quick Actions", Font = Theme.H2, ForeColor = Theme.TextDark,
                Dock = DockStyle.Top, Height = 28, BackColor = Color.White
            };
            var actions = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2,
                BackColor = Color.White, Padding = Padding.Empty, Margin = Padding.Empty
            };
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            actions.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            actions.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

            QuickActionButton MakeActionButton(string text, Color fill, Color fore, IconKind icon, Action click)
            {
                var button = new QuickActionButton
                {
                    Text = text, Dock = DockStyle.Fill, Margin = new Padding(5),
                    FillColor = fill, ForeColor = fore, Icon = icon,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    SurroundColor = Color.White
                };
                button.Click += (s, e) => click();
                return button;
            }

            actions.Controls.Add(MakeActionButton("Add Employee", Theme.AccentSoft, Theme.AccentDark,
                IconKind.Users, () => Navigate("employee")), 0, 0);
            actions.Controls.Add(MakeActionButton("Process Payroll", Theme.GreenBg, Theme.GreenText,
                IconKind.Card, () => Navigate("payroll")), 1, 0);
            actions.Controls.Add(MakeActionButton("Attendance", Theme.PurpleSoft,
                Theme.Purple, IconKind.Calendar, () => Navigate("attendance")), 0, 1);
            actions.Controls.Add(MakeActionButton("Settings", Color.FromArgb(255, 237, 213),
                Theme.AmberText, IconKind.Sliders, () => Navigate("company")), 1, 1);

            quickActions.Controls.Add(actions);
            quickActions.Controls.Add(quickTitle);
            row.Controls.Add(employeePanel, 0, 0);
            row.Controls.Add(quickActions, 1, 0);
            return row;
        }

        private void FitDashboardViewport()
        {
            if (fittingDashboardViewport || dashboardBottomRow == null ||
                dashboardTopRow == null || dashboardAnalytics == null || dashboardContent.ClientSize.Height <= 0)
                return;

            fittingDashboardViewport = true;
            try
            {
                int occupied = dashboardTopRow.Height + dashboardTopRow.Margin.Bottom
                    + dashboardAnalytics.Height + dashboardAnalytics.Margin.Bottom;
                int bottomHeight = dashboardContent.ClientSize.Height - occupied - 16;
                dashboardBottomRow.Margin = Padding.Empty;
                dashboardBottomRow.Height = Math.Max(1, bottomHeight);
            }
            finally
            {
                fittingDashboardViewport = false;
            }
        }

        private sealed class QuickActionButton : Control
        {
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public IconKind Icon { get; set; }
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Color FillColor { get; set; } = Theme.AccentSoft;
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Color SurroundColor { get; set; } = Color.White;

            private bool hover;
            private bool pressed;

            public QuickActionButton()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                Cursor = Cursors.Hand;
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                hover = true;
                Invalidate();
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                hover = pressed = false;
                Invalidate();
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                pressed = true;
                Invalidate();
                base.OnMouseDown(e);
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                pressed = false;
                Invalidate();
                base.OnMouseUp(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(SurroundColor);
                var rect = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
                Color fill = pressed ? Gfx.Lighten(FillColor, 0.18f)
                    : hover ? Gfx.Lighten(FillColor, 0.08f) : FillColor;
                using (var path = Gfx.Round(rect, 10))
                using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);

                int iconTop = Math.Max(0, (Height - 40) / 2);
                int labelTop = iconTop + 22;
                Icons.Draw(g, Icon, new Rectangle((Width - 20) / 2, iconTop, 20, 20), ForeColor, 1.7f);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(4, labelTop, Width - 8, 18),
                    ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }
        }

        // ------------------------------------------------------------------
        // NAVIGATION — same behaviors as the old button handlers
        // ------------------------------------------------------------------
        private void Navigate(string key)
        {
            foreach (var b in navButtons)
            {
                b.Active = (string?)b.Tag == key;
                b.Invalidate();
            }
            if (key == "overview") ShowOverview();
            else if (key == "employee") ShowEmployee();
            else if (key == "tickets") ShowTickets();
            else if (key == "payroll") { ShowPayslips(); headerTitle.Text = "Payroll Management"; }
            else if (key == "payslips") ShowPayslips();
            else if (key == "attendance") ShowAttendance();
            else if (key == "leave") ShowLeaveRequests();
            else if (key == "company") ShowCompany();
        }

        // Old btnDashboard_Click: show the stats and reload them.
        private void ShowOverview()
        {
            if (hostedEmployeeForm != null)
            {
                contentHost.Controls.Remove(hostedEmployeeForm);
                hostedEmployeeForm.Dispose();
                hostedEmployeeForm = null;
            }
            if (ticketsContent != null) ticketsContent.Visible = false;
            if (payslipsContent != null) payslipsContent.Visible = false;
            if (companyContent != null) companyContent.Visible = false;
            if (attendanceContent != null) attendanceContent.Visible = false;
            if (leaveRequestsContent != null) leaveRequestsContent.Visible = false;
            dashboardContent.Visible = true;
            headerTitle.Text = "Payroll Dashboard";
            RefreshData();
        }

        // Embed the employee management screen in the dashboard content area.
        private void ShowEmployee()
        {
            ShowEmployee(null);
        }

        private void ShowEmployee(int? employeeId)
        {
            if (hostedEmployeeForm != null)
            {
                if (employeeId.HasValue && hostedEmployeeForm is EmployeeManagementForm employeeForm)
                    employeeForm.FocusEmployee(employeeId.Value);
                return; // already open — keeps typed input unless a dashboard row was chosen
            }
            if (ticketsContent != null) ticketsContent.Visible = false;
            if (payslipsContent != null) payslipsContent.Visible = false;
            if (companyContent != null) companyContent.Visible = false;
            if (attendanceContent != null) attendanceContent.Visible = false;
            if (leaveRequestsContent != null) leaveRequestsContent.Visible = false;
            dashboardContent.Visible = false;
            headerTitle.Text = "Employee Management";
            hostedEmployeeForm = new EmployeeManagementForm(CurrentUser)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None,
                Dock = DockStyle.Fill
            };
            contentHost.Controls.Add(hostedEmployeeForm);
            hostedEmployeeForm.Show();
            if (employeeId.HasValue && hostedEmployeeForm is EmployeeManagementForm openedEmployeeForm)
                openedEmployeeForm.FocusEmployee(employeeId.Value);
        }

        private void NavigateToEmployee(int employeeId)
        {
            foreach (var button in navButtons)
            {
                button.Active = (string?)button.Tag == "employee";
                button.Invalidate();
            }
            ShowEmployee(employeeId);
        }

        // ------------------------------------------------------------------
        // TICKETS — salary disputes filed by employees through their portal
        // ------------------------------------------------------------------
        private void ShowTickets()
        {
            if (hostedEmployeeForm != null)
            {
                contentHost.Controls.Remove(hostedEmployeeForm);
                hostedEmployeeForm.Dispose();
                hostedEmployeeForm = null;
            }
            dashboardContent.Visible = false;
            headerTitle.Text = "Salary Dispute Tickets";
            if (payslipsContent != null) payslipsContent.Visible = false;
            if (companyContent != null) companyContent.Visible = false;
            if (attendanceContent != null) attendanceContent.Visible = false;
            if (leaveRequestsContent != null) leaveRequestsContent.Visible = false;

            if (ticketsContent == null)
            {
                ticketsContent = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(20, 18, 20, 18) };
                var filters = new RoundedPanel
                {
                    Dock = DockStyle.Top, Height = 58, BackColor = Color.White,
                    SurroundColor = Theme.Bg, BorderColor = Theme.CardBorder,
                    CornerRadius = 10, Shadow = false, Padding = new Padding(12)
                };
                ticketSearchBox = new TextBox
                {
                    Location = new Point(12, 12), Width = 330, Height = 32,
                    Font = WorkspaceBody,
                    PlaceholderText = "Search subject, employee, or ticket..."
                };
                ticketDepartmentFilter = new ComboBox
                {
                    Location = new Point(358, 11), Width = 240, Font = WorkspaceBody,
                    DropDownStyle = ComboBoxStyle.DropDownList
                };
                ticketSearchBox.TextChanged += (s, e) => RefreshTicketBoard();
                ticketDepartmentFilter.SelectedIndexChanged += (s, e) =>
                {
                    if (!loadingTicketFilters) RefreshTicketBoard();
                };
                filters.Controls.Add(ticketSearchBox);
                filters.Controls.Add(ticketDepartmentFilter);

                var board = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
                    BackColor = Theme.Bg, Padding = new Padding(0, 10, 0, 0)
                };
                board.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                board.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                var pendingLane = CreateTicketLane("PENDING", out pendingTicketCards, out pendingTicketCount);
                var resolvedLane = CreateTicketLane("RESOLVED", out resolvedTicketCards, out resolvedTicketCount);
                pendingLane.Margin = new Padding(0, 0, 8, 0);
                resolvedLane.Margin = new Padding(8, 0, 0, 0);
                board.Controls.Add(pendingLane, 0, 0);
                board.Controls.Add(resolvedLane, 1, 0);

                ticketsContent.Controls.Add(board);
                ticketsContent.Controls.Add(filters);
                contentHost.Controls.Add(ticketsContent);
            }
            ticketsContent.Visible = true;
            ticketsContent.BringToFront();
            RefreshTickets();
        }

        private void RefreshTickets()
        {
            try
            {
                allTickets = TicketService.LoadAll();
                loadingTicketFilters = true;
                string selectedDepartment = ticketDepartmentFilter.SelectedItem?.ToString() ?? "All departments";
                ticketDepartmentFilter.Items.Clear();
                ticketDepartmentFilter.Items.Add("All departments");
                foreach (string department in allTickets.Select(ticket => ticket.DepartmentName)
                    .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(name => name))
                    ticketDepartmentFilter.Items.Add(department);
                int selectedIndex = ticketDepartmentFilter.Items.IndexOf(selectedDepartment);
                ticketDepartmentFilter.SelectedIndex = selectedIndex >= 0 ? selectedIndex : 0;
                loadingTicketFilters = false;
                RefreshTicketBoard();
            }
            catch (Exception ex)
            {
                loadingTicketFilters = false;
                MessageBox.Show("Could not load tickets: " + ex.Message, "Database Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private Panel CreateTicketLane(string title, out FlowLayoutPanel cards, out Label count)
        {
            var lane = new RoundedPanel
            {
                Dock = DockStyle.Fill, BackColor = Color.White, SurroundColor = Theme.Bg,
                BorderColor = Theme.CardBorder, CornerRadius = 12, Shadow = false,
                Padding = new Padding(10)
            };
            var header = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Color.White };
            var titleLabel = new Label
            {
                Text = title, Font = WorkspaceBodyBold, ForeColor = Theme.TextDark,
                Location = new Point(4, 9), AutoSize = true, BackColor = Color.White
            };
            var countLabel = new Label
            {
                Text = "0", Font = WorkspaceBodyBold, ForeColor = Theme.AccentDark,
                AutoSize = true, BackColor = Color.White, Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            header.Controls.Add(titleLabel);
            header.Controls.Add(countLabel);
            header.Resize += (s, e) => countLabel.Location = new Point(header.Width - countLabel.Width - 8, 9);
            count = countLabel;
            cards = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoScroll = true, WrapContents = false,
                FlowDirection = FlowDirection.TopDown, BackColor = Theme.Bg,
                Padding = new Padding(5)
            };
            var cardList = cards;
            cardList.SizeChanged += (s, e) =>
            {
                foreach (Control card in cardList.Controls)
                    card.Width = Math.Max(250, cardList.ClientSize.Width - 28);
            };
            lane.Controls.Add(cardList);
            lane.Controls.Add(header);
            return lane;
        }

        private void RefreshTicketBoard()
        {
            if (pendingTicketCards == null || ticketDepartmentFilter == null) return;
            string query = ticketSearchBox.Text.Trim();
            string department = ticketDepartmentFilter.SelectedItem?.ToString() ?? "All departments";
            var filtered = allTickets.Where(ticket =>
                (department == "All departments" || ticket.DepartmentName.Equals(department, StringComparison.OrdinalIgnoreCase)) &&
                (query.Length == 0 || ticket.Subject.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 ticket.Category.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 ticket.EmployeeName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 ticket.Message.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 ticket.TicketId.ToString().Contains(query, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(ticket => UrgencyRank(ticket.Urgency))
                .ThenByDescending(ticket => ticket.CreatedAt).ToList();
            var pending = filtered.Where(ticket => !IsTicketResolved(ticket)).ToList();
            var resolved = filtered.Where(IsTicketResolved).ToList();
            AddTicketCards(pendingTicketCards, pending, isResolved: false);
            AddTicketCards(resolvedTicketCards, resolved, isResolved: true);
            pendingTicketCount.Text = pending.Count.ToString();
            resolvedTicketCount.Text = resolved.Count.ToString();
        }

        private void AddTicketCards(FlowLayoutPanel cards, List<TicketRow> tickets, bool isResolved)
        {
            cards.SuspendLayout();
            cards.Controls.Clear();
            if (tickets.Count == 0)
            {
                cards.Controls.Add(new Label
                {
                    Text = isResolved ? "No resolved tickets." : "No pending tickets.",
                    AutoSize = true, Font = WorkspaceBody, ForeColor = Theme.TextGray,
                    Margin = new Padding(8, 12, 8, 8), BackColor = Theme.Bg
                });
            }
            foreach (var ticket in tickets)
                cards.Controls.Add(CreateTicketCard(ticket, isResolved, Math.Max(250, cards.ClientSize.Width - 28)));
            cards.ResumeLayout();
        }

        private Control CreateTicketCard(TicketRow ticket, bool isResolved, int width)
        {
            var card = new RoundedPanel
            {
                Width = width, Height = 154, Margin = new Padding(3, 3, 3, 8),
                BackColor = Color.White, SurroundColor = Theme.Bg,
                BorderColor = Theme.CardBorder, CornerRadius = 10, Shadow = false,
                Cursor = Cursors.Hand
            };
            Color urgencyBack = ticket.Urgency.Equals("High", StringComparison.OrdinalIgnoreCase) ? Theme.RedBg
                : ticket.Urgency.Equals("Low", StringComparison.OrdinalIgnoreCase) ? Theme.GreenBg : Theme.AmberBg;
            Color urgencyFore = ticket.Urgency.Equals("High", StringComparison.OrdinalIgnoreCase) ? Theme.RedText
                : ticket.Urgency.Equals("Low", StringComparison.OrdinalIgnoreCase) ? Theme.GreenText : Theme.AmberText;
            var accent = new Panel
            {
                Location = new Point(1, 11), Size = new Size(5, 132),
                BackColor = urgencyFore, Cursor = Cursors.Hand
            };
            var subject = new Label
            {
                Text = $"{ticket.Subject}  [{ticket.Category}]", Location = new Point(16, 11),
                Size = new Size(width - 124, 26), AutoEllipsis = true,
                Font = WorkspaceBodyBold, ForeColor = Theme.TextDark, BackColor = Color.White,
                Cursor = Cursors.Hand
            };
            var urgency = new Label
            {
                Text = ticket.Urgency.ToUpperInvariant(), Location = new Point(width - 94, 9),
                Size = new Size(78, 26), TextAlign = ContentAlignment.MiddleCenter,
                Font = WorkspaceSmallBold, ForeColor = urgencyFore, BackColor = urgencyBack,
                Cursor = Cursors.Hand
            };
            var employee = new Label
            {
                Text = $"{ticket.EmployeeName}  ·  {ticket.DepartmentName}",
                Location = new Point(16, 46), Size = new Size(width - 30, 24),
                Font = WorkspaceSmallBold, ForeColor = Theme.TextGray, AutoEllipsis = true,
                BackColor = Color.White, Cursor = Cursors.Hand
            };
            string message = ticket.Message.Replace("\r", " ").Replace("\n", " ").Trim();
            if (message.Length > 100) message = message.Substring(0, 97) + "...";
            var preview = new Label
            {
                Text = message, Location = new Point(16, 74), Size = new Size(width - 30, 38),
                Font = WorkspaceBody, ForeColor = Theme.TextDark, AutoEllipsis = true,
                BackColor = Color.White, Cursor = Cursors.Hand
            };
            var footer = new Label
            {
                Text = $"{ticket.CreatedAt:MMM d, yyyy}   ·   {ticket.Status}",
                Location = new Point(16, 122), Size = new Size(width - 30, 20),
                Font = WorkspaceSmall, ForeColor = Theme.TextGray, BackColor = Color.White,
                Cursor = Cursors.Hand
            };
            EventHandler open = (s, e) => OpenTicket(ticket, isResolved);
            card.Click += open;
            subject.Click += open;
            urgency.Click += open;
            employee.Click += open;
            preview.Click += open;
            footer.Click += open;
            card.Controls.Add(accent);
            card.Controls.Add(subject);
            card.Controls.Add(urgency);
            card.Controls.Add(employee);
            card.Controls.Add(preview);
            card.Controls.Add(footer);
            return card;
        }

        private static bool IsTicketResolved(TicketRow ticket)
            => ticket.Status.Equals("Resolved", StringComparison.OrdinalIgnoreCase) ||
               ticket.Status.Equals("Closed", StringComparison.OrdinalIgnoreCase);

        private static int UrgencyRank(string urgency)
            => urgency.Equals("High", StringComparison.OrdinalIgnoreCase) ? 3
             : urgency.Equals("Medium", StringComparison.OrdinalIgnoreCase) ? 2 : 1;

        private void OpenTicket(TicketRow ticket, bool isResolved)
        {
            using var form = new TicketResponseForm(ticket, readOnly: isResolved);
            if (!isResolved && form.ShowDialog(this) == DialogResult.OK)
            {
                TicketService.Respond(ticket.TicketId, form.Response);
                RefreshTickets();
                RefreshNotifications();
            }
            else if (isResolved)
            {
                form.ShowDialog(this);
            }

        }

        // ------------------------------------------------------------------
        // PAYSLIPS — itemized, cutoff-based payslip history + generation
        // ------------------------------------------------------------------
        private void ShowPayslips()
        {
            if (hostedEmployeeForm != null)
            {
                contentHost.Controls.Remove(hostedEmployeeForm);
                hostedEmployeeForm.Dispose();
                hostedEmployeeForm = null;
            }
            dashboardContent.Visible = false;
            if (ticketsContent != null) ticketsContent.Visible = false;
            if (attendanceContent != null) attendanceContent.Visible = false;
            if (companyContent != null) companyContent.Visible = false;
            if (leaveRequestsContent != null) leaveRequestsContent.Visible = false;
            headerTitle.Text = "Payslips";

            if (payslipsContent == null)
            {
                payslipsContent = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(20) };

                var hint = new RoundedPanel
                {
                    Dock = DockStyle.Top, Height = 74, BackColor = Color.White,
                    SurroundColor = Theme.Bg, BorderColor = Theme.CardBorder,
                    CornerRadius = 10, Shadow = false, Padding = new Padding(14)
                };
                var hintLabel = new Label
                {
                    Text = "Management history shows payslips generated during the current company cutoff window. Older records remain stored for payroll reference. To generate a payslip, open the Employee screen and select an employee.",
                    Font = WorkspaceBody, ForeColor = Theme.TextGray, Dock = DockStyle.Fill,
                    AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.White
                };
                hint.Controls.Add(hintLabel);

                var tableCard = new RoundedPanel
                {
                    Dock = DockStyle.Fill, BackColor = Color.White, SurroundColor = Theme.Bg,
                    BorderColor = Theme.CardBorder, CornerRadius = 12, Shadow = false,
                    Padding = new Padding(2)
                };
                payslipsGrid = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true };
                GridStyle.Apply(payslipsGrid);
                payslipsGrid.DefaultCellStyle.Font = WorkspaceBody;
                payslipsGrid.ColumnHeadersDefaultCellStyle.Font = WorkspaceBodyBold;
                payslipsGrid.RowTemplate.Height = 52;
                payslipsGrid.ColumnHeadersHeight = 52;
                payslipsGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
                payslipsGrid.CellDoubleClick += PayslipsGrid_CellDoubleClick;

                tableCard.Controls.Add(payslipsGrid);
                payslipsContent.Controls.Add(tableCard);
                payslipsContent.Controls.Add(hint);
                contentHost.Controls.Add(payslipsContent);
            }
            payslipsContent.Visible = true;
            payslipsContent.BringToFront();
            RefreshPayslips();
        }

        private void RefreshPayslips()
        {
            try
            {
                var payslips = PayslipService.LoadAll();
                var table = new DataTable();
                table.Columns.Add("PayslipID", typeof(int));
                table.Columns.Add("Department");
                table.Columns.Add("Employee");
                table.Columns.Add("Cutoff");
                table.Columns.Add("No. of Days", typeof(decimal));
                table.Columns.Add("Net Pay");
                table.Columns.Add("Total Amount Receivable");
                foreach (var p in payslips)
                    table.Rows.Add(
                        p.PayslipId,
                        p.DepartmentName,
                        p.EmployeeName,
                        $"{p.CutoffStart:MMM d} - {p.CutoffEnd:MMM d, yyyy}",
                        p.NoOfDays,
                        Theme.Money(p.NetPay),
                        Theme.Money(p.TotalAmountReceivable));
                payslipsGrid.DataSource = table;
                payslipsGrid.Columns["PayslipID"].Visible = false;
                payslipsGrid.Columns["Department"].HeaderText = "Department";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load payslips: " + ex.Message, "Database Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async void RunAutomaticPayrollRelease(bool showErrors)
        {
            if (payrollReleaseRunning || IsDisposed) return;
            payrollReleaseRunning = true;
            try
            {
                var result = await Task.Run(() => PayrollScheduleService.ReleaseDuePayslips());
                if (result.PayslipsCreated > 0)
                {
                    RefreshData();
                    if (payslipsContent?.Visible == true) RefreshPayslips();
                    MessageBox.Show(this,
                        $"Automatically released {result.PayslipsCreated} payslip(s). They are now available in the Payslips history and employee accounts.",
                        "Payroll Release", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                if (showErrors && result.Errors.Count > 0)
                {
                    string details = string.Join(Environment.NewLine, result.Errors.Take(5));
                    if (result.Errors.Count > 5) details += Environment.NewLine + $"…and {result.Errors.Count - 5} more.";
                    MessageBox.Show(this, "Some automatic payslips could not be released. The system will retry while the app is running or next time it opens.\n\n" + details,
                        "Automatic Payroll Release", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                if (showErrors)
                    MessageBox.Show(this, "Automatic payroll release could not run: " + ex.Message,
                        "Automatic Payroll Release", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                payrollReleaseRunning = false;
            }
        }

        private void PayslipsGrid_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || payslipsGrid.Rows[e.RowIndex].Cells["PayslipID"].Value is not int id)
                return;

            try
            {
                var payslip = PayslipService.LoadAll().Find(p => p.PayslipId == id);
                if (payslip != null)
                    using (var form = new PayslipPreviewForm(payslip)) form.ShowDialog(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not open payslip: " + ex.Message, "Database Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ------------------------------------------------------------------
        // COMPANY — payroll defaults, holiday calendar, departments
        // ------------------------------------------------------------------
        private void ShowCompany()
        {
            if (hostedEmployeeForm != null)
            {
                contentHost.Controls.Remove(hostedEmployeeForm);
                hostedEmployeeForm.Dispose();
                hostedEmployeeForm = null;
            }
            dashboardContent.Visible = false;
            if (ticketsContent != null) ticketsContent.Visible = false;
            if (payslipsContent != null) payslipsContent.Visible = false;
            if (attendanceContent != null) attendanceContent.Visible = false;
            if (leaveRequestsContent != null) leaveRequestsContent.Visible = false;
            headerTitle.Text = "Company Settings";

            if (companyContent == null)
            {
                companyContent = new CompanyPanel(signedInEmployeeId) { Dock = DockStyle.Fill };
                contentHost.Controls.Add(companyContent);
            }
            companyContent.Visible = true;
            companyContent.BringToFront();
            companyContent.RefreshAll();
        }

        private void ShowAttendance()
        {
            if (hostedEmployeeForm != null)
            {
                contentHost.Controls.Remove(hostedEmployeeForm);
                hostedEmployeeForm.Dispose();
                hostedEmployeeForm = null;
            }
            dashboardContent.Visible = false;
            if (ticketsContent != null) ticketsContent.Visible = false;
            if (payslipsContent != null) payslipsContent.Visible = false;
            if (companyContent != null) companyContent.Visible = false;
            if (leaveRequestsContent != null) leaveRequestsContent.Visible = false;
            headerTitle.Text = "Attendance DTR";

            if (attendanceContent == null)
            {
                attendanceContent = new CompanyPanel(null, attendanceOnly: true)
                {
                    Dock = DockStyle.Fill
                };
                contentHost.Controls.Add(attendanceContent);
            }
            attendanceContent.Visible = true;
            attendanceContent.BringToFront();
            attendanceContent.RefreshAll();
        }

        private void ShowLeaveRequests()
        {
            if (hostedEmployeeForm != null)
            {
                contentHost.Controls.Remove(hostedEmployeeForm);
                hostedEmployeeForm.Dispose();
                hostedEmployeeForm = null;
            }
            dashboardContent.Visible = false;
            if (ticketsContent != null) ticketsContent.Visible = false;
            if (payslipsContent != null) payslipsContent.Visible = false;
            if (companyContent != null) companyContent.Visible = false;
            if (attendanceContent != null) attendanceContent.Visible = false;
            headerTitle.Text = "Leave Requests";
            if (leaveRequestsContent == null)
            {
                leaveRequestsContent = new LeaveRequestsPanel(CurrentUser, RefreshNotifications) { Dock = DockStyle.Fill };
                contentHost.Controls.Add(leaveRequestsContent);
            }
            leaveRequestsContent.Visible = true;
            leaveRequestsContent.BringToFront();
            leaveRequestsContent.RefreshRequests();
        }

        // Old btnLogout_Click, preserved.
        // ------------------------------------------------------------------
        // NOTIFICATIONS: pending tickets, overtime approvals, leave requests,
        // and undertime follow-ups are combined in the header bell.
        // ------------------------------------------------------------------
        private void RefreshNotifications()
        {
            (int TicketLow, int TicketMedium, int TicketHigh, int Overtime, int Leave, int Undertime) current;
            try
            {
                var ticketCounts = TicketService.CountPendingByUrgency();
                current = (ticketCounts.Low, ticketCounts.Medium, ticketCounts.High,
                    AttendanceService.ListPendingOvertimeApprovals().Count,
                    LeaveService.CountPending(),
                    AttendanceService.CountOpenUndertimeNotices());
            }
            catch { return; }   // a failed check shouldn't interrupt the dashboard; the next one retries

            int ticketTotal = current.TicketLow + current.TicketMedium + current.TicketHigh;
            int total = ticketTotal + current.Overtime + current.Leave + current.Undertime;
            bell.Count = total;
            bell.Invalidate();
            if (leaveNavigationButton != null)
            {
                leaveNavigationButton.Text = current.Leave > 0 ? $"Leave Requests ({current.Leave})" : "Leave Requests";
                leaveNavigationButton.Invalidate();
            }

            var previous = announcedNotifications ?? (0, 0, 0, 0, 0, 0);
            bool hasNewItems = current.TicketLow > previous.Item1 || current.TicketMedium > previous.Item2 ||
                current.TicketHigh > previous.Item3 || current.Overtime > previous.Item4 ||
                current.Leave > previous.Item5 || current.Undertime > previous.Item6;
            if (!hasNewItems) { announcedNotifications = current; return; }

            // Announce new items only while this dashboard is active, so the prompt
            // never appears on top of a different screen the user is working in.
            if (ActiveForm != this) return;
            announcedNotifications = current;
            var newItems = new List<string>();
            if (current.TicketLow > previous.Item1 || current.TicketMedium > previous.Item2 || current.TicketHigh > previous.Item3)
                newItems.Add($"Tickets: {current.TicketHigh} High, {current.TicketMedium} Medium, {current.TicketLow} Low");
            if (current.Overtime > previous.Item4) newItems.Add($"{current.Overtime} overtime approval(s)");
            if (current.Leave > previous.Item5) newItems.Add($"{current.Leave} pending leave request(s)");
            if (current.Undertime > previous.Item6) newItems.Add($"{current.Undertime} undertime follow-up(s)");
            if (MessageBox.Show(this,
                    "New management items are waiting:\n\n" + string.Join("\n", newItems) +
                    "\n\nOpen notifications now?",
                    "Pending Notifications", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                OpenNotifications();
        }

        private void OpenNotifications()
        {
            try
            {
                var ticketCounts = TicketService.CountPendingByUrgency();
                var current = (TicketLow: ticketCounts.Low, TicketMedium: ticketCounts.Medium,
                    TicketHigh: ticketCounts.High, Overtime: AttendanceService.ListPendingOvertimeApprovals().Count,
                    Leave: LeaveService.CountPending(), Undertime: AttendanceService.CountOpenUndertimeNotices());
                using var notifications = new ManagementNotificationsForm(
                    current.TicketLow, current.TicketMedium, current.TicketHigh,
                    current.Overtime, current.Leave, current.Undertime);
                if (notifications.ShowDialog(this) == DialogResult.OK)
                {
                    switch (notifications.SelectedAction)
                    {
                        case "tickets":
                            Navigate("tickets");
                            break;
                        case "overtime":
                            using (var overtime = new PendingOvertimeForm()) overtime.ShowDialog(this);
                            break;
                        case "leave":
                            Navigate("leave");
                            break;
                        case "undertime":
                            using (var notices = new UndertimeNoticesForm(CurrentUser)) notices.ShowDialog(this);
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not load notifications: " + ex.Message,
                    "Notifications", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            RefreshNotifications();
        }

        private void Logout()
        {
            loggingOut = true;
            LoginForm login = new LoginForm();
            login.Show();
            Close();
        }

        // ------------------------------------------------------------------
        // DATA — real values from PayrollDB, "--" when unavailable
        // ------------------------------------------------------------------
        private void RefreshData()
        {
            profileChip.UserName = CurrentUser;
            profileChip.Invalidate();

            DashboardData d;
            try { d = DashboardData.Load(); }
            catch
            {
                d = new DashboardData();
                d.Unavailable.Add("database connection failed");
            }

            loadedDashboardData = d;
            dateCard.Value = d.TotalEmployees.ToString("N0");
            dateCard.Sub = "Active employees";

            netPayCard.Value = Theme.Money(d.TotalNetPay);
            netPayCard.Sub = "Across active employees";

            grossPayCard.Value = Theme.Money(d.TotalGrossPay);
            grossPayCard.Sub = "incl. " + Theme.Money(d.TotalOvertimePay) + " overtime";

            UpdatePayrollTrend();
            summaryChart.SetData(d.PayByDepartment);

            employeeCountLabel.Text = d.TotalEmployees.ToString("N0") + " employees";
            LayoutEmployeeHeader();

            employeeGrid.DataSource = d.Employees;
            FormatGridColumns();
            employeeGrid.ClearSelection();

            if (d.Unavailable.Count > 0)
            {
                warningBanner.Text = "⚠ Some data could not load: " + string.Join("; ", d.Unavailable) +
                                      "  — check the database connection/password in AppConfig.cs";
                warningBanner.Visible = true;
            }
            else
            {
                warningBanner.Visible = false;
            }
        }

        private void UpdatePayrollTrend()
        {
            if (payrollChart == null || loadedDashboardData == null) return;
            string view = payrollPeriodCombo?.SelectedItem?.ToString() ?? "By month";
            List<PayrollTrendPoint> points;
            if (view == "By cutoff")
            {
                points = loadedDashboardData.PayrollByCutoff;
                payrollChart.Title = "Payroll Overview";
            }
            else if (view == "By year")
            {
                points = loadedDashboardData.PayrollByYear;
                payrollChart.Title = "Payroll Overview";
            }
            else
            {
                points = loadedDashboardData.PayrollByMonth;
                payrollChart.Title = "Payroll Overview";
            }

            var chartRows = points.Select(point => (point.Label, point.Total)).ToList();
            payrollChart.SetData(chartRows, Theme.Money(points.Sum(point => point.Total)));
        }

        private void FormatGridColumns()
        {
            employeeGrid.ReadOnly = true; // editing stays inside EmployeeManagementForm
            if (!employeeGrid.Columns.Contains("Actions"))
            {
                var actions = new DataGridViewTextBoxColumn
                {
                    Name = "Actions", HeaderText = "", ReadOnly = true,
                    SortMode = DataGridViewColumnSortMode.NotSortable,
                    FillWeight = 34, MinimumWidth = 42
                };
                employeeGrid.Columns.Add(actions);
            }
            foreach (DataGridViewColumn col in employeeGrid.Columns)
            {
                string n = col.Name.ToLowerInvariant();
                if (n.Contains("department"))
                {
                    // The dashboard keeps the department value in the data table,
                    // but the compact reference layout leaves it out of this preview.
                    col.Visible = false;
                    continue;
                }
                col.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                col.MinimumWidth = 72;
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
                col.DefaultCellStyle.Padding = new Padding(14, 0, 14, 0);
                col.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
                col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
                col.HeaderCell.Style.Padding = new Padding(14, 0, 14, 0);
                col.HeaderCell.Style.WrapMode = DataGridViewTriState.True;
                if (n.Contains("salary") || n.Contains("pay"))
                {
                    // Keep currency values aligned like the ID, name, and position columns.
                    col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
                    col.DefaultCellStyle.Format = Theme.Currency + "#,##0.00";
                    col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
                    col.HeaderCell.Style.Padding = new Padding(14, 0, 14, 0);
                    col.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                    col.Width = 105;
                    col.MinimumWidth = 105;
                }
                else if (n.Contains("employeeid") || n == "id")
                {
                    col.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                    col.Width = 110;
                    col.MinimumWidth = 110;
                }
                else if (n.Contains("name"))
                {
                    col.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                    col.Width = 160;
                    col.MinimumWidth = 160;
                }
                else if (n.Contains("position"))
                {
                    col.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                    col.Width = 145;
                    col.MinimumWidth = 145;
                }
                else if (n.Contains("department")) col.FillWeight = 115;
                else if (n.Contains("status"))
                {
                    col.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                    col.Width = 88;
                    col.MinimumWidth = 88;
                }
                else if (n == "actions")
                {
                    col.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                    col.Width = 45;
                    col.MinimumWidth = 45;
                    col.DefaultCellStyle.Padding = new Padding(2, 0, 2, 0);
                    col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                    col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
                }
            }

        }

        private void LayoutEmployeeHeader()
        {
            if (employeeSection == null || employeeCountLabel == null || employeeViewAllLink == null) return;
            employeeViewAllLink.Location = new Point(
                Math.Max(employeeSection.Padding.Left, employeeSection.ClientSize.Width - employeeSection.Padding.Right - employeeViewAllLink.Width), 18);
            employeeCountLabel.Location = new Point(
                Math.Max(employeeSection.Padding.Left,
                    employeeViewAllLink.Left - employeeCountLabel.Width - 16), 24);
        }

        private void EmployeeGrid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.ColumnIndex >= employeeGrid.Columns.Count)
                return;

            DataGridViewColumn column = employeeGrid.Columns[e.ColumnIndex];
            string name = (column.DataPropertyName + " " + column.Name).ToLowerInvariant();
            if (name.Contains("actions"))
            {
                e.Value = "...";
                e.FormattingApplied = true;
                e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                e.CellStyle.Font = WorkspaceBodyBold;
                e.CellStyle.ForeColor = Theme.AccentDark;
                return;
            }
            if (name.Contains("salary") || name.Contains("grosspay") || name.Contains("netpay"))
            {
                e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
                e.CellStyle.Format = Theme.Currency + "#,##0.00";
            }
        }

        private class TopNavigationButton : Control
        {
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public IconKind Icon { get; set; }
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public bool Outlined { get; set; }
            private bool active;
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public bool Active
            {
                get => active;
                set { active = value; Invalidate(); }
            }

            private bool hover;

            public TopNavigationButton()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                Cursor = Cursors.Hand;
                BackColor = Color.White;
                Font = Theme.BodyBold;
            }

            protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Parent?.BackColor ?? Color.White);

                if (active || hover || Outlined)
                {
                    var rect = new RectangleF(1, 3, Width - 2, Height - 6);
                    using var path = Gfx.Round(rect, 9);
                    using var fill = new SolidBrush(active || (Outlined && hover) ? Theme.AccentSoft : Color.White);
                    g.FillPath(fill, path);
                    if (Outlined)
                    {
                        using var outline = new Pen(hover ? Theme.Accent : Theme.CardBorder);
                        g.DrawPath(outline, path);
                    }
                }

                Color foreground = active ? Theme.Accent :
                    Outlined ? (hover ? Theme.Accent : Theme.TextDark) : Theme.TextGray;
                int iconSize = 18;
                int iconX = 12;
                Icons.Draw(g, Icon, new Rectangle(iconX, (Height - iconSize) / 2, iconSize, iconSize),
                    foreground, 1.7f);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(37, 0, Width - 41, Height),
                    foreground, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                TextFormatFlags.EndEllipsis);
            }
        }

        // Small circle with initials + user name (top-right, like the reference).
        // The header bell, with a red badge showing how many notices are waiting.
        private class NotificationBell : IconButton
        {
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public int Count { get; set; }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (Count <= 0) return;

                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var badge = new Rectangle(Width - 19, 1, 18, 18);
                using (var fill = new SolidBrush(Color.FromArgb(239, 68, 68))) g.FillEllipse(fill, badge);
                using var font = new Font("Segoe UI Semibold", 7.5f);
                TextRenderer.DrawText(g, Count > 9 ? "9+" : Count.ToString(), font, badge, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        private class ProfileChip : Control
        {
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public string UserName { get; set; } = "Admin";

            public ProfileChip()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                         ControlStyles.OptimizedDoubleBuffer, true);
                Cursor = Cursors.Hand;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(Theme.AccentDark)) g.FillEllipse(b, 0, 2, 36, 36);
                TextRenderer.DrawText(g, Initials(UserName), Theme.SmallBold, new Rectangle(0, 2, 36, 36),
                    Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, UserName, Theme.BodyBold, new Rectangle(44, 2, Width - 64, 36),
                    Theme.TextDark, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }

            private static string Initials(string name)
            {
                var parts = name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) return "?";
                return (parts[0][0] + (parts.Length > 1 ? parts[parts.Length - 1][0].ToString() : "")).ToUpper();
            }
        }
    }
}
