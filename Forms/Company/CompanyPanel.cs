using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PAYROLL.UI;

namespace PAYROLL
{
    // The "Company" screen: configuration/master data that Payroll and other
    // modules read from. Self-contained so DashboardForm just drops it into
    // its content area, the same way EmployeeManagementForm gets embedded for "Employee."
    public class CompanyPanel : Panel
    {
        private static readonly Font CompanyBody = new Font("Segoe UI", 12.5f);
        private static readonly Font CompanyBodyBold = new Font("Segoe UI Semibold", 12.5f);
        private static readonly Font CompanySmall = new Font("Segoe UI", 11f);
        private static readonly Font CompanySmallBold = new Font("Segoe UI Semibold", 11f);
        private static readonly Font CompanyHeader = new Font("Segoe UI Semibold", 13.5f);

        private TextBox hourlyRateBox = null!, benefitNameBox = null!, benefitAmountBox = null!;
        private ComboBox benefitSourceCombo = null!;
        private ComboBox payrollFrequencyCombo = null!;
        private ComboBox payrollModeCombo = null!;
        private Label payrollPolicyStatus = null!;
        private DataGridView benefitsGrid = null!;
        private AttendanceDataGridView calendarEventsGrid = null!;
        private FlowLayoutPanel calendarDepartmentCards = null!;
        private TableLayoutPanel calendarDetails = null!;
        private MonthlyCalendarControl calendarMonth = null!;
        private Label calendarDateLabel = null!, calendarHolidayLabel = null!;
        private int? selectedCalendarDepartmentId;
        private bool loadingCalendar;
        private DataGridView departmentsGrid = null!;
        private TextBox departmentName = null!;
        private ComboBox calendarDepartmentFilter = null!;
        private bool loadingDepartmentFilter;
        private readonly System.Windows.Forms.Timer calendarRefreshTimer = new() { Interval = 30000 };
        private TabControl companyTabs = null!;
        private FlowLayoutPanel settingsNav = null!;
        private readonly List<ModernButton> settingsNavButtons = new();
        private Label benefitsEmptyState = null!;
        private readonly int? signedInEmployeeId;
        private readonly bool attendanceOnly;
        private readonly int? attendanceDepartmentScopeId;
        private Label myAttendanceStatusLabel = null!;
        private readonly Dictionary<string, CheckBox> payslipFormatChecks = new();

        public CompanyPanel(int? signedInEmployeeId = null, bool attendanceOnly = false,
            int? attendanceDepartmentScopeId = null)
        {
            this.signedInEmployeeId = signedInEmployeeId;
            this.attendanceOnly = attendanceOnly;
            this.attendanceDepartmentScopeId = attendanceDepartmentScopeId;
            BackColor = Theme.Bg;
            Padding = new Padding(30, 24, 30, 24);
            Font = CompanyBody;

            var content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            settingsNav = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Theme.Bg, FlowDirection = FlowDirection.LeftToRight, WrapContents = true,
                Padding = new Padding(0, 0, 0, 8)
            };
            companyTabs = new ModernTabControl { Dock = DockStyle.Fill, Font = CompanyBody };
            if (!attendanceOnly)
            {
                companyTabs.TabPages.Add(BuildBenefitsTab());
                companyTabs.TabPages.Add(BuildPayslipFormatTab());
                companyTabs.TabPages.Add(BuildPayrollPolicyTab());
                companyTabs.TabPages.Add(BuildAccountSecurityTab());
            }
            companyTabs.TabPages.Add(BuildCalendarTab());
            if (!attendanceOnly)
                companyTabs.TabPages.Add(BuildDepartmentsTab());
            if (attendanceOnly)
            {
                // Attendance has one view only. Hide the shared Company
                // Settings button strip so the DTR content starts at the top.
                settingsNav.Visible = false;
                settingsNav.Height = 0;
                settingsNav.Padding = Padding.Empty;
            }
            else
            {
                BuildSettingsNavigation();
            }
            companyTabs.SelectedIndexChanged += (s, e) => UpdateSettingsNavigation();
            content.Controls.Add(companyTabs);
            content.Controls.Add(settingsNav);
            Controls.Add(content);

            calendarRefreshTimer.Tick += (s, e) =>
            {
                if (Visible && companyTabs.SelectedTab?.Text == "Calendar") LoadCalendar();
            };
            calendarRefreshTimer.Start();
        }

        public void RefreshAll()
        {
            if (attendanceOnly)
            {
                LoadCalendar();
                return;
            }
            LoadBenefits();
            LoadPayslipFormat();
            LoadPayrollPolicy();
            LoadCalendar();
            LoadDepartments();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) calendarRefreshTimer.Dispose();
            base.Dispose(disposing);
        }

        // A button strip is used instead of the standard Windows tab header.
        // The underlying TabControl stays in place, so all existing tab content
        // and event handlers keep working.
        private void BuildSettingsNavigation()
        {
            settingsNavButtons.Clear();
            foreach (TabPage page in companyTabs.TabPages)
            {
                int tabIndex = settingsNavButtons.Count;
                var button = new ModernButton
                {
                    Text = page.Text,
                    Size = new Size(page.Text == "Company Benefits" ? 154 : 138, 38),
                    Margin = new Padding(0, 0, 8, 0),
                    SurroundColor = Theme.Bg,
                    BorderColor = Theme.CardBorder,
                    BorderWidth = 1,
                    FillColor = Color.White,
                    PressedColor = Theme.AccentSoft,
                    ForeColor = Theme.TextGray
                };
                button.Click += (s, e) => companyTabs.SelectedIndex = tabIndex;
                settingsNavButtons.Add(button);
                settingsNav.Controls.Add(button);
            }
            UpdateSettingsNavigation();
        }

        private void UpdateSettingsNavigation()
        {
            for (int i = 0; i < settingsNavButtons.Count; i++)
            {
                bool active = i == companyTabs.SelectedIndex;
                var button = settingsNavButtons[i];
                button.FillColor = active ? Theme.Accent : Color.White;
                button.PressedColor = active ? Theme.AccentDark : Theme.AccentSoft;
                button.BorderColor = active ? Theme.Accent : Theme.CardBorder;
                button.ForeColor = active ? Color.White : Theme.TextGray;
                button.Invalidate();
            }
        }

        private static Panel BuildPageHeader(string title, string description, int height = 70)
        {
            var header = new Panel { Dock = DockStyle.Top, Height = height, BackColor = Theme.Bg };
            var titleLabel = new Label
            {
                Text = title, Dock = DockStyle.Top, Height = 30,
                Font = Theme.H2, ForeColor = Theme.TextDark, BackColor = Theme.Bg
            };
            var descriptionLabel = new Label
            {
                Text = description, Dock = DockStyle.Fill, AutoEllipsis = true,
                Font = CompanySmall, ForeColor = Theme.TextGray, BackColor = Theme.Bg
            };
            header.Controls.Add(descriptionLabel);
            header.Controls.Add(titleLabel);
            return header;
        }

        private static RoundedPanel BuildCard(int height = 0)
        {
            return new RoundedPanel
            {
                Dock = height > 0 ? DockStyle.Top : DockStyle.Fill,
                Height = height,
                Margin = new Padding(0, 0, 0, 14),
                BackColor = Color.White,
                BorderColor = Theme.CardBorder,
                SurroundColor = Theme.Bg,
                CornerRadius = 10,
                Shadow = false
            };
        }

        private static ModernButton BuildDangerButton(string text)
        {
            return new ModernButton
            {
                Text = text,
                FillColor = Color.White,
                ForeColor = Theme.RedText,
                BorderColor = Color.FromArgb(254, 202, 202),
                BorderWidth = 1,
                PressedColor = Theme.RedBg,
                SurroundColor = Color.White
            };
        }

        private static void StylePicker(ComboBox picker)
        {
            picker.Font = CompanyBody;
            picker.BackColor = Color.White;
            picker.ForeColor = Theme.TextDark;
            picker.FlatStyle = FlatStyle.Flat;
            picker.Height = 36;
            picker.DropDownStyle = ComboBoxStyle.DropDownList;
        }

        private TabPage BuildPayslipFormatTab()
        {
            var page = new TabPage("Payslip Format")
            {
                BackColor = Theme.Bg, Padding = Padding.Empty, AutoScroll = true
            };
            var formatCard = BuildCard(310);
            formatCard.Padding = new Padding(1);
            var cardHeader = new Panel { Dock = DockStyle.Top, Height = 62, BackColor = Color.White, Padding = new Padding(18, 10, 18, 0) };
            cardHeader.Controls.Add(new Label
            {
                Text = "Included pay items", Location = new Point(18, 10), Size = new Size(300, 22),
                Font = CompanyBodyBold, ForeColor = Theme.TextDark, BackColor = Color.White
            });
            var cardDescription = new Label
            {
                Text = "Basic pay and statutory deductions are always included for accurate payroll records.",
                Location = new Point(18, 33), Size = new Size(760, 19), AutoEllipsis = false, Font = CompanySmall,
                ForeColor = Theme.TextGray, BackColor = Color.White
            };
            cardHeader.Controls.Add(cardDescription);
            cardHeader.Resize += (s, e) =>
                cardDescription.Width = Math.Max(0, cardHeader.ClientSize.Width - cardDescription.Left - 18);
            var checklist = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
                WrapContents = true, BackColor = Color.White, Padding = new Padding(18, 8, 18, 8)
            };
            AddFormatCheck(checklist, "companyBenefits", "Company benefits for all employees");
            AddFormatCheck(checklist, "overtime", "Overtime pay");
            AddFormatCheck(checklist, "regularHoliday", "Regular holiday pay");
            AddFormatCheck(checklist, "specialHoliday", "Special holiday pay");
            AddFormatCheck(checklist, "paidLeave", "Paid leave");
            AddFormatCheck(checklist, "adjustment", "Payroll adjustment");
            AddFormatCheck(checklist, "attendanceBonus", "Attendance bonus");
            AddFormatCheck(checklist, "tenureBonus", "Tenure bonus");
            AddFormatCheck(checklist, "commission", "Internal commission");

            var save = new ModernButton
            {
                Text = "Save Payslip Format", Size = new Size(190, 36), SurroundColor = Color.White
            };
            save.Click += (s, e) => SavePayslipFormat();
            var actionBar = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = Color.White, Padding = new Padding(18, 10, 18, 10) };
            save.Location = new Point(18, 10);
            actionBar.Controls.Add(save);
            var actionNote = new Label
            {
                Text = "Company pay items are configured once and then used consistently for every generated payslip.",
                Location = new Point(220, 18), Size = new Size(760, 20), AutoEllipsis = true, Font = CompanySmall,
                ForeColor = Theme.TextGray, BackColor = Color.White
            };
            actionBar.Controls.Add(actionNote);
            var managePayItems = new ModernButton
            {
                Text = "Manage pay items", Dock = DockStyle.Right, Width = 156,
                FillColor = Theme.AccentSoft, ForeColor = Theme.AccentDark,
                PressedColor = Theme.NavyHover, BorderColor = Theme.AccentSoft, BorderWidth = 1,
                SurroundColor = Color.White
            };
            managePayItems.Click += (s, e) =>
            {
                companyTabs.SelectedIndex = 0;
                benefitNameBox.Focus();
            };
            actionBar.Controls.Add(managePayItems);
            actionBar.Resize += (s, e) =>
                actionNote.Width = Math.Max(0, actionBar.ClientSize.Width - actionNote.Left - managePayItems.Width - 24);
            bool singleColumnFormat = false;
            checklist.Resize += (s, e) =>
            {
                bool shouldUseSingleColumn = checklist.ClientSize.Width < 760;
                if (singleColumnFormat != shouldUseSingleColumn)
                {
                    singleColumnFormat = shouldUseSingleColumn;
                    checklist.WrapContents = !singleColumnFormat;
                    formatCard.Height = singleColumnFormat ? 480 : 310;
                }
                foreach (var check in payslipFormatChecks.Values)
                    check.Width = singleColumnFormat
                        ? Math.Max(0, checklist.ClientSize.Width - checklist.Padding.Horizontal - 16)
                        : 330;
            };
            formatCard.Controls.Add(checklist);
            formatCard.Controls.Add(actionBar);
            formatCard.Controls.Add(cardHeader);
            page.Controls.Add(formatCard);
            page.Controls.Add(BuildPageHeader("Payslip format", "Choose the pay items your company uses. The settings affect new payslips only, never saved payroll records."));
            return page;
        }

        private void AddFormatCheck(FlowLayoutPanel parent, string key, string text)
        {
            var check = new CheckBox
            {
                Text = text, AutoSize = false, Size = new Size(330, 30),
                Font = CompanyBody, ForeColor = Theme.TextDark, BackColor = Color.White,
                Margin = new Padding(4, 2, 12, 2)
            };
            payslipFormatChecks[key] = check;
            parent.Controls.Add(check);
        }

        private void LoadPayslipFormat()
        {
            if (payslipFormatChecks.Count == 0) return;
            try
            {
                var format = CompanyService.GetPayslipFormat();
                payslipFormatChecks["companyBenefits"].Checked = format.IncludeCompanyBenefits;
                payslipFormatChecks["overtime"].Checked = format.IncludeOvertime;
                payslipFormatChecks["regularHoliday"].Checked = format.IncludeRegularHoliday;
                payslipFormatChecks["specialHoliday"].Checked = format.IncludeSpecialHoliday;
                payslipFormatChecks["paidLeave"].Checked = format.IncludePaidLeave;
                payslipFormatChecks["adjustment"].Checked = format.IncludeAdjustment;
                payslipFormatChecks["attendanceBonus"].Checked = format.IncludeAttendanceBonus;
                payslipFormatChecks["tenureBonus"].Checked = format.IncludeTenureBonus;
                payslipFormatChecks["commission"].Checked = format.IncludeInternalCommission;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load the payslip format: " + ex.Message, "Payslip Format",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SavePayslipFormat()
        {
            try
            {
                CompanyService.SavePayslipFormat(new PayslipFormatConfig
                {
                    IncludeCompanyBenefits = payslipFormatChecks["companyBenefits"].Checked,
                    IncludeOvertime = payslipFormatChecks["overtime"].Checked,
                    IncludeRegularHoliday = payslipFormatChecks["regularHoliday"].Checked,
                    IncludeSpecialHoliday = payslipFormatChecks["specialHoliday"].Checked,
                    IncludePaidLeave = payslipFormatChecks["paidLeave"].Checked,
                    IncludeAdjustment = payslipFormatChecks["adjustment"].Checked,
                    IncludeAttendanceBonus = payslipFormatChecks["attendanceBonus"].Checked,
                    IncludeTenureBonus = payslipFormatChecks["tenureBonus"].Checked,
                    IncludeInternalCommission = payslipFormatChecks["commission"].Checked
                });
                MessageBox.Show("Payslip format saved. It applies when generating new payslips; existing payslips are preserved.",
                    "Payslip Format", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save the payslip format: " + ex.Message, "Payslip Format",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private TabPage BuildPayrollPolicyTab()
        {
            var page = new TabPage("Payroll Release") { BackColor = Theme.Bg, Padding = Padding.Empty };
            var policyCard = BuildCard(218);
            policyCard.Padding = new Padding(18, 16, 18, 14);
            var choices = new Panel { Dock = DockStyle.Top, Height = 126, BackColor = Color.White };
            choices.Controls.Add(new Label
            {
                Text = "PAYROLL FREQUENCY", Font = CompanySmallBold, ForeColor = Theme.TextDark,
                Location = new Point(0, 0), Size = new Size(280, 20), BackColor = Color.White
            });
            payrollFrequencyCombo = new ComboBox
            {
                Location = new Point(0, 25), Width = 360
            };
            StylePicker(payrollFrequencyCombo);
            payrollFrequencyCombo.Items.Add(new PayrollPeriodOption(7, "Every 7 days (weekly)"));
            payrollFrequencyCombo.Items.Add(new PayrollPeriodOption(15, "Every 15 days (semi-monthly: 1–15 / 16–end)"));
            payrollFrequencyCombo.Items.Add(new PayrollPeriodOption(30, "Every 1 month (calendar month)"));
            choices.Controls.Add(new Label
            {
                Text = "PROCESSING MODE", Font = CompanySmallBold, ForeColor = Theme.TextDark,
                Location = new Point(390, 0), Size = new Size(260, 20), BackColor = Color.White
            });
            payrollModeCombo = new ComboBox
            {
                Location = new Point(390, 25), Width = 360
            };
            StylePicker(payrollModeCombo);
            payrollModeCombo.Items.Add(new PayrollModeOption(true, "Automatic release after cutoff"));
            payrollModeCombo.Items.Add(new PayrollModeOption(false, "Manual review and release"));
            var save = new ModernButton
            {
                Text = "Save Payroll Policy", Location = new Point(0, 77), Size = new Size(184, 36),
                SurroundColor = Color.White
            };
            save.Click += (s, e) => SavePayrollPolicy();
            payrollPolicyStatus = new Label
            {
                Text = "", Font = CompanySmall, ForeColor = Theme.TextGray, Dock = DockStyle.Fill,
                Padding = new Padding(0, 8, 0, 0), BackColor = Color.White
            };
            choices.Controls.Add(payrollFrequencyCombo);
            choices.Controls.Add(payrollModeCombo);
            choices.Controls.Add(save);
            policyCard.Controls.Add(payrollPolicyStatus);
            policyCard.Controls.Add(choices);
            page.Controls.Add(policyCard);
            page.Controls.Add(BuildPageHeader("Payroll release", "Set the company cutoff frequency and choose whether completed payroll releases automatically or waits for review."));
            return page;
        }

        private void LoadPayrollPolicy()
        {
            if (payrollFrequencyCombo == null) return;
            try
            {
                var policy = PayrollScheduleService.GetPolicy();
                for (int i = 0; i < payrollFrequencyCombo.Items.Count; i++)
                    if (payrollFrequencyCombo.Items[i] is PayrollPeriodOption option && option.Days == policy.PeriodDays)
                        payrollFrequencyCombo.SelectedIndex = i;
                for (int i = 0; i < payrollModeCombo.Items.Count; i++)
                    if (payrollModeCombo.Items[i] is PayrollModeOption option && option.Automatic == policy.AutomaticReleaseEnabled)
                        payrollModeCombo.SelectedIndex = i;
                string mode = policy.AutomaticReleaseEnabled ? "Automatic release" : "Manual review";
                payrollPolicyStatus.Text = $"Current mode: {mode}. Policy is effective from {policy.EffectiveFrom:MMMM d, yyyy}. Changing the frequency starts with the next complete cutoff; existing payslips are not changed.";
            }
            catch (Exception ex)
            {
                payrollPolicyStatus.Text = "Could not load the payroll release policy: " + ex.Message;
                payrollPolicyStatus.ForeColor = Color.Firebrick;
            }
        }

        private void SavePayrollPolicy()
        {
            if (payrollFrequencyCombo.SelectedItem is not PayrollPeriodOption option ||
                payrollModeCombo.SelectedItem is not PayrollModeOption mode) return;
            try
            {
                PayrollScheduleService.SavePolicy(option.Days, mode.Automatic);
                LoadPayrollPolicy();
                MessageBox.Show("Payroll release policy saved. Automatic mode will release completed cutoffs; manual mode pauses automatic release so staff can review and generate payslips themselves.",
                    "Payroll Policy", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save the payroll release policy: " + ex.Message,
                    "Payroll Policy", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private TabPage BuildAccountSecurityTab()
        {
            var page = new TabPage("Account Security")
            {
                BackColor = Theme.Bg, Padding = Padding.Empty
            };
            var securityCard = BuildCard(226);
            securityCard.Padding = new Padding(18, 16, 18, 14);

            var title = new Label
            {
                Text = "Role-assignment passcode", Location = new Point(18, 16),
                Size = new Size(360, 28), Font = CompanyBodyBold,
                ForeColor = Theme.TextDark, BackColor = Color.White
            };
            var description = new Label
            {
                Text = "Change the passcode required when assigning an employee account role. The new passcode is stored securely as a salted hash.",
                Location = new Point(18, 50), Size = new Size(720, 42),
                Font = CompanySmall, ForeColor = Theme.TextGray,
                BackColor = Color.White, AutoEllipsis = false
            };
            var changeButton = new ModernButton
            {
                Text = "Change passcode", Location = new Point(18, 112),
                Size = new Size(178, 38), SurroundColor = Color.White,
                FillColor = Theme.Accent, PressedColor = Theme.AccentDark,
                ForeColor = Color.White
            };
            var status = new Label
            {
                Text = "Only administrators should change this passcode.",
                Location = new Point(18, 164), Size = new Size(720, 28),
                Font = CompanySmall, ForeColor = Theme.TextGray,
                BackColor = Color.White
            };
            changeButton.Click += (s, e) =>
            {
                bool changed = OwnerPasscodeDialog.Change(this, "Admin", passcode =>
                {
                    OwnerPasscodeService.Change(AppConfig.ConnectionString, passcode, "Admin");
                    return true;
                });
                status.Text = changed
                    ? "Role-assignment passcode changed successfully."
                    : "No changes were made.";
                status.ForeColor = changed ? Color.FromArgb(4, 120, 87) : Theme.TextGray;
            };

            securityCard.Controls.Add(title);
            securityCard.Controls.Add(description);
            securityCard.Controls.Add(changeButton);
            securityCard.Controls.Add(status);
            page.Controls.Add(securityCard);
            page.Controls.Add(BuildPageHeader("Account security", "Manage the administrator passcode used to authorize account-role changes."));
            return page;
        }

        private sealed class PayrollPeriodOption
        {
            public int Days { get; }
            private readonly string label;
            public PayrollPeriodOption(int days, string label) { Days = days; this.label = label; }
            public override string ToString() => label;
        }

        private sealed class PayrollModeOption
        {
            public bool Automatic { get; }
            private readonly string label;
            public PayrollModeOption(bool automatic, string label) { Automatic = automatic; this.label = label; }
            public override string ToString() => label;
        }

        private sealed class DepartmentFilterOption
        {
            public int? DepartmentId { get; }
            private readonly string label;
            public DepartmentFilterOption(int? departmentId, string label)
            {
                DepartmentId = departmentId;
                this.label = label;
            }
            public override string ToString() => label;
        }

        // ------------------------------------------------------------------
        // COMPANY BENEFITS
        // ------------------------------------------------------------------
        private TabPage BuildBenefitsTab()
        {
            var page = new TabPage("Company Benefits")
            {
                BackColor = Theme.Bg, Padding = new Padding(0), AutoScroll = true
            };
            var setupCard = BuildCard(138);
            setupCard.Padding = new Padding(18, 14, 18, 12);
            var setupLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, BackColor = Color.White, ColumnCount = 2, RowCount = 1
            };
            setupLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            setupLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            setupLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var benefitSection = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(0, 0, 18, 0) };
            var benefitFields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Color.White };
            benefitFields.ColumnCount = 4;
            benefitFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 39));
            benefitFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22));
            benefitFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 23));
            benefitFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16));
            var benefitNameField = InputField.Create("BENEFIT NAME", false, new Size(250, 36), Point.Empty);
            benefitNameBox = benefitNameField.box;
            benefitNameBox.PlaceholderText = "e.g., Meal allowance";
            benefitNameField.container.Dock = DockStyle.Fill;
            benefitNameField.container.Margin = new Padding(0, 0, 8, 0);
            var sourceField = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(0, 0, 8, 0) };
            benefitSourceCombo = new ComboBox { Dock = DockStyle.Top, Height = 36, Top = 24 };
            StylePicker(benefitSourceCombo);
            benefitSourceCombo.Items.AddRange(new object[]
            {
                "Company policy", "Attendance record", "Project / site work", "Management adjustment"
            });
            benefitSourceCombo.SelectedIndex = 0;
            benefitSourceCombo.Font = Theme.Body;
            sourceField.Controls.Add(benefitSourceCombo);
            sourceField.Controls.Add(new Label
            {
                Text = "PAY ITEM SOURCE", Dock = DockStyle.Top, Height = 22,
                Font = CompanySmallBold, ForeColor = Theme.TextGray, BackColor = Color.White
            });
            var benefitAmountField = InputField.Create("DEFAULT AMOUNT (₱)", false, new Size(130, 36), Point.Empty);
            benefitAmountBox = benefitAmountField.box;
            benefitAmountBox.PlaceholderText = "0.00";
            benefitAmountField.container.MinimumSize = new Size(145, 70);
            // Entry fields stay left-aligned so an amount is immediately visible
            // beside the peso label. Saved currency in the table stays right-aligned.
            benefitAmountBox.TextAlign = HorizontalAlignment.Left;
            benefitAmountField.container.Dock = DockStyle.Fill;
            benefitAmountField.container.Margin = new Padding(0, 0, 8, 0);
            var addBenefit = new ModernButton
            {
                Text = "Add Benefit", Dock = DockStyle.Top, Height = 36, ShowPlus = true,
                Margin = new Padding(0, 22, 8, 0), SurroundColor = Color.White,
                Font = Theme.BodyBold, FillColor = Theme.Accent,
                PressedColor = Theme.AccentDark, ForeColor = Color.White
            };
            addBenefit.Click += (s, e) => AddBenefit();
            benefitFields.Controls.Add(benefitNameField.container, 0, 0);
            benefitFields.Controls.Add(sourceField, 1, 0);
            benefitFields.Controls.Add(benefitAmountField.container, 2, 0);
            benefitFields.Controls.Add(addBenefit, 3, 0);
            // Add the fill area first, then the heading. WinForms applies Dock
            // layout by z-order; this keeps the heading visible above the fields.
            benefitSection.Controls.Add(benefitFields);
            benefitSection.Controls.Add(new Label
            {
                Text = "ADD A COMPANY BENEFIT", Dock = DockStyle.Top, Height = 23,
                Font = CompanySmallBold, ForeColor = Theme.TextDark, BackColor = Color.White
            });

            bool stackedSetup = false;
            var rateSection = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(18, 0, 0, 0) };
            rateSection.Paint += (s, e) =>
            {
                using var pen = new Pen(Theme.CardBorder);
                if (stackedSetup)
                    e.Graphics.DrawLine(pen, 0, 0, rateSection.Width, 0);
                else
                    e.Graphics.DrawLine(pen, 0, 0, 0, rateSection.Height);
            };
            var rateHint = new Label
            {
                Text = "Used for newly added employees", Dock = DockStyle.Top, Height = 20,
                Font = CompanySmall, ForeColor = Theme.TextGray, BackColor = Color.White
            };
            var rateFields = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            var hourlyRateField = InputField.Create("RATE (₱)", false, new Size(138, 36), Point.Empty);
            hourlyRateBox = hourlyRateField.box;
            hourlyRateBox.TextAlign = HorizontalAlignment.Left;
            hourlyRateField.container.Location = new Point(0, 4);
            hourlyRateField.container.Size = new Size(145, 65);
            hourlyRateField.container.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            var saveRate = new ModernButton
            {
                Text = "Save Rate", Location = new Point(153, 27), Size = new Size(112, 36), SurroundColor = Color.White
            };
            saveRate.Click += (s, e) => SaveDefaultHourlyRate();
            rateFields.Controls.Add(hourlyRateField.container);
            rateFields.Controls.Add(saveRate);
            // Add the fill area before the docked labels, so all labels and
            // numeric fields align in a single, non-overlapping column.
            rateSection.Controls.Add(rateFields);
            rateSection.Controls.Add(rateHint);
            rateSection.Controls.Add(new Label
            {
                Text = "DEFAULT HOURLY RATE", Dock = DockStyle.Top, Height = 23,
                Font = CompanySmallBold, ForeColor = Theme.TextDark, BackColor = Color.White
            });
            setupLayout.Controls.Add(benefitSection, 0, 0);
            setupLayout.Controls.Add(rateSection, 1, 0);
            setupCard.Controls.Add(setupLayout);
            setupLayout.Resize += (s, e) =>
            {
                bool shouldStack = setupLayout.ClientSize.Width < 1020;
                if (shouldStack == stackedSetup) return;
                stackedSetup = shouldStack;
                if (stackedSetup)
                {
                    setupCard.Height = 256;
                    setupLayout.SuspendLayout();
                    setupLayout.ColumnCount = 1;
                    setupLayout.RowCount = 2;
                    setupLayout.ColumnStyles.Clear();
                    setupLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                    setupLayout.RowStyles.Clear();
                    setupLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
                    setupLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
                    setupLayout.Controls.Remove(benefitSection);
                    setupLayout.Controls.Remove(rateSection);
                    benefitSection.Padding = Padding.Empty;
                    rateSection.Padding = new Padding(0, 8, 0, 0);
                    setupLayout.Controls.Add(benefitSection, 0, 0);
                    setupLayout.Controls.Add(rateSection, 0, 1);
                    setupLayout.ResumeLayout(true);
                }
                else
                {
                    setupCard.Height = 138;
                    setupLayout.SuspendLayout();
                    setupLayout.ColumnCount = 2;
                    setupLayout.RowCount = 1;
                    setupLayout.ColumnStyles.Clear();
                    setupLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
                    setupLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
                    setupLayout.RowStyles.Clear();
                    setupLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                    setupLayout.Controls.Remove(benefitSection);
                    setupLayout.Controls.Remove(rateSection);
                    benefitSection.Padding = new Padding(0, 0, 18, 0);
                    rateSection.Padding = new Padding(18, 0, 0, 0);
                    setupLayout.Controls.Add(benefitSection, 0, 0);
                    setupLayout.Controls.Add(rateSection, 1, 0);
                    setupLayout.ResumeLayout(true);
                }
                rateSection.Invalidate();
            };
            var gridCard = BuildCard();
            gridCard.Padding = new Padding(1);
            var gridHeader = new Panel { Dock = DockStyle.Top, Height = 62, BackColor = Color.White, Padding = new Padding(18, 10, 16, 8) };
            var benefitsTitle = new Label
            {
                Text = "Default benefits", Location = new Point(18, 10), Size = new Size(280, 22), AutoEllipsis = true,
                Font = CompanyBodyBold, ForeColor = Theme.TextDark, BackColor = Color.White
            };
            var benefitsDescription = new Label
            {
                Text = "Active items are included on future payslips; inactive items remain available for later use.", Location = new Point(18, 32), Size = new Size(560, 18),
                AutoEllipsis = true,
                Font = CompanySmall, ForeColor = Theme.TextGray, BackColor = Color.White
            };
            gridHeader.Controls.Add(benefitsTitle);
            gridHeader.Controls.Add(benefitsDescription);
            var deleteBenefit = BuildDangerButton("Remove Selected");
            deleteBenefit.Size = new Size(154, 36);
            deleteBenefit.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            deleteBenefit.Click += (s, e) => DeleteSelectedBenefit();

            var benefitsFooter = new Panel
            {
                Dock = DockStyle.Bottom, Height = 50, BackColor = Color.White,
                Padding = new Padding(14, 6, 14, 8)
            };
            benefitsFooter.Controls.Add(deleteBenefit);
            benefitsFooter.Resize += (s, e) =>
                deleteBenefit.Location = new Point(
                    Math.Max(0, benefitsFooter.ClientSize.Width - deleteBenefit.Width - benefitsFooter.Padding.Right),
                    Math.Max(0, benefitsFooter.ClientSize.Height - deleteBenefit.Height - benefitsFooter.Padding.Bottom));

            var gridHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            benefitsGrid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = false,
                AllowUserToAddRows = false,
                EditMode = DataGridViewEditMode.EditOnEnter,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect
            };
            GridStyle.Apply(benefitsGrid);
            benefitsGrid.DefaultCellStyle.Font = Theme.Body;
            benefitsGrid.AlternatingRowsDefaultCellStyle.Font = Theme.Body;
            benefitsGrid.ColumnHeadersDefaultCellStyle.Font = Theme.BodyBold;
            // Alternating rows have their own cell style. Apply alignment at
            // formatting time so every currency value shares the same right edge.
            benefitsGrid.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
                e.CellStyle.Font = Theme.Body;
                if (benefitsGrid.Columns[e.ColumnIndex].Name == "Default Amount")
                {
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                    e.CellStyle.Padding = Padding.Empty;
                    e.CellStyle.Format = "₱#,##0.00";
                }
                else if (benefitsGrid.Columns[e.ColumnIndex].Name == "Active")
                {
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                    e.CellStyle.Padding = Padding.Empty;
                }
            };
            benefitsGrid.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (benefitsGrid.IsCurrentCellDirty)
                    benefitsGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            benefitsGrid.CellValueChanged += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 ||
                    benefitsGrid.Columns[e.ColumnIndex].Name != "Active") return;
                if (benefitsGrid.Rows[e.RowIndex].Cells["BenefitID"].Value is not int id) return;
                bool active = Convert.ToBoolean(benefitsGrid.Rows[e.RowIndex].Cells["Active"].Value);
                try
                {
                    CompanyService.SetBenefitActive(id, active);
                    benefitsGrid.Rows[e.RowIndex].Cells["Active"].ToolTipText =
                        active ? "Included in new payslips" : "Excluded from new payslips";
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Could not update the pay item status: " + ex.Message,
                        "Company Benefits", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    LoadBenefits();
                }
            };
            benefitsEmptyState = new Label
            {
                Dock = DockStyle.Fill, Text = "No company benefits configured yet.\r\nAdd the first default benefit above.",
                TextAlign = ContentAlignment.MiddleCenter, Font = CompanyBody,
                ForeColor = Theme.TextGray, BackColor = Color.White, Visible = false
            };
            gridHeader.Resize += (s, e) =>
            {
                int textWidth = Math.Max(0, gridHeader.ClientSize.Width - 36);
                benefitsTitle.Width = textWidth;
                benefitsDescription.Width = textWidth;
            };
            gridHost.Controls.Add(benefitsEmptyState);
            gridHost.Controls.Add(benefitsGrid);
            gridCard.Controls.Add(gridHost);
            gridCard.Controls.Add(benefitsFooter);
            gridCard.Controls.Add(gridHeader);

            page.Controls.Add(gridCard);
            page.Controls.Add(setupCard);
            page.Controls.Add(BuildPageHeader("Company benefits", "Set the default benefits and hourly rate used when new employees or payslips are created."));
            return page;
        }

        private void LoadBenefits()
        {
            try
            {
                var benefits = CompanyService.ListBenefits();
                var table = new DataTable();
                table.Columns.Add("BenefitID", typeof(int));
                table.Columns.Add("Pay Item");
                table.Columns.Add("Source");
                table.Columns.Add("Default Amount", typeof(decimal));
                table.Columns.Add("Active", typeof(bool));
                foreach (var benefit in benefits)
                    table.Rows.Add(benefit.BenefitId, benefit.BenefitName, benefit.Source,
                        benefit.DefaultAmount, benefit.IsActive);
                benefitsGrid.DataSource = table;
                if (benefitsGrid.Columns["BenefitID"] is DataGridViewColumn idColumn)
                    idColumn.Visible = false;
                foreach (DataGridViewColumn column in benefitsGrid.Columns)
                    column.ReadOnly = column.Name != "Active";
                if (benefitsGrid.Columns["Active"] is DataGridViewColumn activeColumn)
                {
                    activeColumn.HeaderText = "Active";
                    activeColumn.Width = 72;
                    activeColumn.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                    activeColumn.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
                }
                if (benefitsGrid.Columns["Default Amount"] is DataGridViewColumn amountColumn)
                {
                    amountColumn.DefaultCellStyle.Format = "₱#,##0.00";
                    amountColumn.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                    amountColumn.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
                }
                benefitsGrid.Visible = table.Rows.Count > 0;
                benefitsEmptyState.Visible = table.Rows.Count == 0;
                hourlyRateBox.Text = CompanyService.GetPayrollDefaults().DefaultHourlyRate.ToString("0.00");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load company benefits: " + ex.Message, "Database Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void AddBenefit()
        {
            string name = benefitNameBox.Text.Trim();
            string source = benefitSourceCombo.SelectedItem?.ToString() ?? "Company policy";
            if (name.Length == 0 || !decimal.TryParse(benefitAmountBox.Text, out decimal amount) || amount < 0)
            {
                MessageBox.Show("Enter a benefit name and a non-negative amount.", "Check benefit details",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                CompanyService.AddBenefit(name, amount, source);
                benefitNameBox.Clear();
                benefitAmountBox.Clear();
                LoadBenefits();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not add benefit: " + ex.Message, "Company Benefits",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void DeleteSelectedBenefit()
        {
            if (benefitsGrid.CurrentRow?.Cells["BenefitID"].Value is not int id) return;
            if (MessageBox.Show(this, "Remove this benefit from future payslips? Existing saved payslips keep their recorded amount.",
                    "Delete Benefit", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            try
            {
                CompanyService.DeleteBenefit(id);
                LoadBenefits();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not delete benefit: " + ex.Message, "Company Benefits",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SaveDefaultHourlyRate()
        {
            if (!decimal.TryParse(hourlyRateBox.Text, out decimal rate) || rate <= 0)
            {
                MessageBox.Show("Enter a positive hourly rate.", "Hourly Rate", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                var defaults = CompanyService.GetPayrollDefaults();
                defaults.DefaultHourlyRate = rate;
                CompanyService.SavePayrollDefaults(defaults);
                MessageBox.Show("Default hourly rate saved.", "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save hourly rate: " + ex.Message, "Database Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ------------------------------------------------------------------
        // PHILIPPINE COMPANY CALENDAR
        // ------------------------------------------------------------------
        private TabPage BuildCalendarTab()
        {
            var page = new TabPage("Calendar") { BackColor = Theme.Bg, Padding = Padding.Empty };
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                BackColor = Theme.Bg,
                Padding = new Padding(0)
            };
            // Keep the employee/team table on the left where it can use the
            // wider working area. The calendar remains visible in the upper
            // right, matching the HR dashboard's information hierarchy.
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            calendarDateLabel = new Label
            {
                Font = CompanyBodyBold,
                ForeColor = Theme.TextGray,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Theme.Bg,
                Padding = new Padding(14, 0, 0, 0)
            };
            calendarMonth = new MonthlyCalendarControl
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = Padding.Empty
            };
            calendarMonth.DateChanged += (s, e) => LoadCalendar();

            var calendarCard = new RoundedPanel
            {
                Dock = DockStyle.Fill, BackColor = Color.White, SurroundColor = Theme.Bg,
                BorderColor = Theme.CardBorder, CornerRadius = 12, Shadow = false,
                Padding = new Padding(14)
            };
            var calendarCardTitle = new Label
            {
                Text = "My Calendar", Dock = DockStyle.Top, Height = 34,
                Font = CompanyBodyBold, ForeColor = Theme.TextDark,
                BackColor = Color.White, TextAlign = ContentAlignment.MiddleLeft
            };
            calendarCard.Controls.Add(calendarMonth);
            calendarCard.Controls.Add(calendarCardTitle);

            var calendarColumn = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = attendanceOnly ? 1 : 2,
                BackColor = Theme.Bg, Margin = Padding.Empty, Padding = Padding.Empty
            };
            calendarColumn.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            calendarColumn.RowStyles.Add(attendanceOnly
                ? new RowStyle(SizeType.Percent, 100)
                : new RowStyle(SizeType.Absolute, 300));
            calendarColumn.Controls.Add(calendarCard, 0, 0);
            if (!attendanceOnly)
            {
                calendarColumn.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                calendarColumn.Controls.Add(BuildMyAttendancePanel(), 0, 1);
            }

            calendarEventsGrid = new AttendanceDataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                EmptyMessage = "No attendance records for the selected date"
            };
            GridStyle.Apply(calendarEventsGrid);
            calendarEventsGrid.DefaultCellStyle.Font = CompanyBody;
            calendarEventsGrid.DefaultCellStyle.Padding = new Padding(8, 0, 6, 0);
            calendarEventsGrid.ColumnHeadersDefaultCellStyle.Font = CompanySmallBold;
            calendarEventsGrid.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 4, 0);
            calendarEventsGrid.ColumnHeadersHeight = 44;
            calendarEventsGrid.RowTemplate.Height = 52;
            calendarEventsGrid.DataBindingComplete += (s, e) => ConfigureCalendarEventsColumns();
            calendarEventsGrid.CellClick += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || calendarEventsGrid.Columns[e.ColumnIndex].Name != "Undertime") return;
                if (calendarEventsGrid.CurrentRow?.Cells["EmployeeID"].Value is not int employeeId ||
                    calendarEventsGrid.CurrentRow.Cells["AttendanceDate"].Value is not DateTime date) return;
                try
                {
                    var record = AttendanceService.ListForDate(date, employeeId).Find(item => item.EmployeeId == employeeId);
                    if (record != null && AttendanceService.GetUndertimeMinutes(record) > 0)
                        using (var receipt = new UndertimeReceiptForm(record)) receipt.ShowDialog(this);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Could not open the undertime record: " + ex.Message,
                        "Company Calendar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            calendarEventsGrid.CellFormatting += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && calendarEventsGrid.Columns[e.ColumnIndex].Name == "Undertime" &&
                    !string.IsNullOrWhiteSpace(e.Value?.ToString()) && e.Value?.ToString() != "â€”")
                {
                    e.CellStyle.ForeColor = Theme.Accent;
                    calendarEventsGrid.Rows[e.RowIndex].Cells[e.ColumnIndex].ToolTipText = "Click to view the undertime follow-up record";
                }
            };
            calendarEventsGrid.CellContentClick += (s, e) =>
            {
                if (!attendanceOnly || e.RowIndex < 0 || e.ColumnIndex < 0 ||
                    calendarEventsGrid.Columns[e.ColumnIndex].Name != "RecordAttendance") return;
                if (calendarEventsGrid.Rows[e.RowIndex].Cells["EmployeeID"].Value is not int employeeId) return;
                string employeeName = calendarEventsGrid.Rows[e.RowIndex].Cells["Employee"].Value?.ToString() ?? "Employee";
                OpenSupervisorAttendance(employeeId, employeeName);
            };
            calendarDepartmentCards = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoScroll = false, WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight, BackColor = Color.White,
                Padding = new Padding(6)
            };

            var details = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5,
                BackColor = Theme.Bg, Padding = new Padding(0)
            };
            calendarDetails = details;
            details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            details.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            details.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            details.RowStyles.Add(new RowStyle(SizeType.Absolute, 102));
            details.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            details.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            calendarHolidayLabel = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
                Font = CompanyBodyBold, ForeColor = Theme.TextDark,
                BackColor = Color.White, Padding = new Padding(12, 0, 8, 0),
                AutoEllipsis = true
            };
            var departmentHeading = new Panel
            {
                Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(0, 0, 8, 0)
            };
            var departmentHeadingLabel = new Label
            {
                Text = "CHOOSE A DEPARTMENT  ·  CHECKED IN ON THIS DATE",
                Dock = DockStyle.Fill, Font = CompanySmallBold, ForeColor = Theme.TextGray,
                TextAlign = ContentAlignment.MiddleLeft, BackColor = Theme.Bg
            };
            calendarDepartmentFilter = new ComboBox
            {
                Dock = DockStyle.Right, Width = 270, DropDownWidth = 270,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            StylePicker(calendarDepartmentFilter);
            calendarDepartmentFilter.SelectedIndexChanged += (s, e) =>
            {
                if (loadingDepartmentFilter || calendarDepartmentFilter.SelectedItem is not DepartmentFilterOption option)
                    return;
                selectedCalendarDepartmentId = option.DepartmentId;
                LoadCalendarDepartments();
            };
            departmentHeading.Controls.Add(departmentHeadingLabel);
            departmentHeading.Controls.Add(calendarDepartmentFilter);
            var attendanceToolbar = new Panel
            {
                Dock = DockStyle.Fill, BackColor = Theme.Bg,
                Margin = new Padding(0, 12, 0, 0)
            };
            var attendanceHeading = new Label
            {
                Text = attendanceOnly ? "Team attendance" : "Employee attendance", Font = CompanyBodyBold,
                ForeColor = Theme.TextDark, Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft, BackColor = Theme.Bg
            };
            var recordAttendance = new ModernButton
            {
                Text = "Record Employee Attendance",
                Dock = DockStyle.Right,
                Size = new Size(230, 34),
                SurroundColor = Theme.Bg,
                Visible = attendanceOnly
            };
            recordAttendance.Click += (s, e) => OpenSelectedSupervisorAttendance();
            var recordMyAttendance = new ModernButton
            {
                Text = "Record My Attendance",
                Dock = DockStyle.Right,
                Size = new Size(190, 34),
                SurroundColor = Theme.Bg,
                Visible = attendanceOnly && signedInEmployeeId.HasValue
            };
            recordMyAttendance.Click += (s, e) => OpenMyAttendance();
            var approveOvertime = new ModernButton
            {
                Text = "Approve Selected OT",
                Dock = DockStyle.Right,
                Size = new Size(190, 34),
                SurroundColor = Theme.Bg
            };
            approveOvertime.Click += (s, e) => ApproveSelectedOvertime();
            attendanceToolbar.Controls.Add(attendanceHeading);
            attendanceToolbar.Controls.Add(approveOvertime);
            if (attendanceOnly) attendanceToolbar.Controls.Add(recordAttendance);
            if (attendanceOnly && signedInEmployeeId.HasValue)
                attendanceToolbar.Controls.Add(recordMyAttendance);
            var holidayCard = new RoundedPanel
            {
                Dock = DockStyle.Fill, BackColor = Color.White, SurroundColor = Theme.Bg,
                BorderColor = Theme.CardBorder, CornerRadius = 12, Shadow = false,
                Padding = new Padding(12, 0, 8, 0)
            };
            calendarHolidayLabel.Padding = Padding.Empty;
            holidayCard.Controls.Add(calendarHolidayLabel);
            details.Controls.Add(holidayCard, 0, 0);
            details.Controls.Add(departmentHeading, 0, 1);
            details.Controls.Add(calendarDepartmentCards, 0, 2);
            details.Controls.Add(attendanceToolbar, 0, 3);
            var eventsCard = new RoundedPanel
            {
                Dock = DockStyle.Fill, BackColor = Color.White, SurroundColor = Theme.Bg,
                BorderColor = Theme.CardBorder, CornerRadius = 12, Shadow = false,
                Padding = new Padding(2)
            };
            eventsCard.Controls.Add(calendarEventsGrid);
            details.Controls.Add(eventsCard, 0, 4);

            layout.Controls.Add(calendarDateLabel, 1, 0);
            layout.Controls.Add(details, 0, 1);
            layout.Controls.Add(calendarColumn, 1, 1);
            page.Controls.Add(layout);
            details.Resize += (s, e) => FitCalendarDepartmentSection();
            calendarDepartmentCards.Resize += (s, e) => FitCalendarDepartmentSection();
            page.Controls.Add(BuildPageHeader("Calendar Attendance", "Review company holidays, department attendance, overtime, and undertime records for a selected date.", 62));
            return page;
        }

        private Panel BuildMyAttendancePanel()
        {
            var panel = new RoundedPanel
            {
                Dock = DockStyle.Fill, BackColor = Color.White,
                SurroundColor = Theme.Bg, BorderColor = Theme.CardBorder,
                CornerRadius = 12, Shadow = false,
                Padding = new Padding(16), Margin = new Padding(0, 8, 0, 0)
            };
            var heading = new Label
            {
                Text = "My attendance record", Location = new Point(16, 16), Size = new Size(300, 25),
                Font = Theme.H2, ForeColor = Theme.TextDark, BackColor = Color.White
            };
            var dateLabel = new Label
            {
                Text = "TODAY  ·  " + DateTime.Today.ToString("dddd, MMMM d, yyyy"),
                Location = new Point(16, 43), Size = new Size(420, 20),
                Font = CompanySmallBold, ForeColor = Theme.AccentDark, BackColor = Color.White
            };
            var recordCard = new RoundedPanel
            {
                Location = new Point(16, 70), Size = new Size(440, 68), BackColor = Theme.AccentSoft,
                SurroundColor = Color.White, BorderColor = Theme.AccentSoft,
                CornerRadius = 10, Shadow = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left
            };
            myAttendanceStatusLabel = new Label
            {
                Text = signedInEmployeeId.HasValue
                    ? "Loading today's attendance record…"
                    : "This admin account is not linked to an employee record.",
                Location = new Point(12, 10), Size = new Size(430, 48),
                AutoEllipsis = true, Font = CompanySmallBold,
                ForeColor = Theme.TextDark, BackColor = Theme.AccentSoft
            };
            recordCard.Controls.Add(myAttendanceStatusLabel);
            recordCard.Resize += (s, e) => myAttendanceStatusLabel.Width = Math.Max(0, recordCard.Width - 24);

            var departmentHint = new Label
            {
                Text = "Use actual work times. Entries are saved once under your employee-profile department.",
                Location = new Point(16, 148), Size = new Size(440, 34),
                Font = CompanySmall, ForeColor = Theme.TextGray, BackColor = Color.White
            };
            var actionsHeading = new Label
            {
                Text = "RECORD TODAY'S TIME", Location = new Point(16, 190), Size = new Size(260, 20),
                Font = CompanySmallBold, ForeColor = Theme.TextDark, BackColor = Color.White
            };
            panel.Controls.Add(heading);
            panel.Controls.Add(dateLabel);
            panel.Controls.Add(recordCard);
            panel.Controls.Add(departmentHint);
            panel.Controls.Add(actionsHeading);

            void LayoutAttendanceCard()
            {
                int contentWidth = Math.Max(0, panel.ClientSize.Width - 32);
                recordCard.Width = contentWidth;
                dateLabel.Width = contentWidth;
                departmentHint.Width = contentWidth;
            }
            panel.Resize += (s, e) => LayoutAttendanceCard();
            LayoutAttendanceCard();

            AddAttendanceAction(panel, "TIME IN", "Start of your scheduled duty", 216,
                time => AttendanceService.RecordTimeIn(RequireSignedInEmployee(), time));
            AddAttendanceAction(panel, "BREAK OUT", "Start break · available one hour after time in", 274,
                time => AttendanceService.RecordBreakOut(RequireSignedInEmployee(), time));
            AddAttendanceAction(panel, "BREAK IN", "Resume duty after your break", 332,
                time => RecordAdminBreakIn(time));
            AddAttendanceAction(panel, "TIME OUT", "End shift after break-in is recorded", 390,
                time => RecordAdminTimeOut(time));
            return panel;
        }

        private void AddAttendanceAction(Panel parent, string labelText, string description, int top, Action<TimeSpan> record)
        {
            var row = new Panel
            {
                Location = new Point(16, top), Size = new Size(440, 50), BackColor = Color.White,
                Anchor = AnchorStyles.Top | AnchorStyles.Left
            };
            var label = new Label
            {
                Text = labelText, Location = new Point(0, 2), Size = new Size(205, 20),
                Font = CompanySmallBold, ForeColor = Theme.TextDark, BackColor = Color.White
            };
            var detail = new Label
            {
                Text = description, Location = new Point(0, 23), Size = new Size(205, 20),
                AutoEllipsis = true, Font = CompanySmall, ForeColor = Theme.TextGray, BackColor = Color.White
            };
            var time = new DateTimePicker
            {
                Width = 132, Height = 32, Format = DateTimePickerFormat.Time,
                ShowUpDown = true, Value = DateTime.Now, Font = CompanyBody
            };
            var button = new ModernButton
            {
                Text = "Record", Size = new Size(96, 36), SurroundColor = Color.White,
                Enabled = signedInEmployeeId.HasValue
            };
            void LayoutRow()
            {
                int buttonX = Math.Max(220, row.Width - button.Width);
                button.Location = new Point(buttonX, 4);
                time.Location = new Point(Math.Max(100, buttonX - time.Width - 8), 6);
                int textWidth = Math.Max(90, time.Left - 10);
                label.Width = textWidth;
                detail.Width = textWidth;
            }
            row.Resize += (s, e) => LayoutRow();
            void LayoutActionRow()
            {
                row.Width = Math.Max(0, parent.ClientSize.Width - 32);
                LayoutRow();
            }
            parent.Resize += (s, e) => LayoutActionRow();
            LayoutActionRow();
            button.Click += (s, e) =>
            {
                try
                {
                    record(time.Value.TimeOfDay);
                    LoadCalendar();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "My Attendance", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            row.Controls.Add(label);
            row.Controls.Add(detail);
            row.Controls.Add(time);
            row.Controls.Add(button);
            parent.Controls.Add(row);
        }

        private int RequireSignedInEmployee()
            => signedInEmployeeId ?? throw new InvalidOperationException(
                "Your admin account is not linked to an employee record. Ask an administrator to link the account before recording attendance.");

        private void RecordAdminBreakIn(TimeSpan time)
        {
            int employeeId = RequireSignedInEmployee();
            int unfinished = AttendanceService.GetUnfinishedBreakMinutes(employeeId, time);
            if (unfinished > 0 && MessageBox.Show(this,
                    $"Your one-hour break isn't finished yet ({unfinished} minute(s) left).\n\n" +
                    "You can still break in, but the unfinished part of your break won't be counted on your payslip.\n\nBreak in now?",
                    "Break not finished", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            AttendanceService.RecordBreakIn(employeeId, time);
        }

        private void RecordAdminTimeOut(TimeSpan time)
        {
            int employeeId = RequireSignedInEmployee();
            int undertime = AttendanceService.GetUndertimeMinutes(employeeId, time);
            if (undertime > 0 && MessageBox.Show(this,
                    $"You are {AttendanceService.FormatDuration(undertime)} short of your regular duty. " +
                    "This will be recorded as undertime for management follow-up.\n\nTime out anyway?",
                    "Undertime", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            AttendanceService.RecordTimeOut(employeeId, time);
        }

        private void RefreshMyAttendanceStatus()
        {
            if (myAttendanceStatusLabel == null) return;
            if (!signedInEmployeeId.HasValue)
            {
                myAttendanceStatusLabel.Text = "This admin account is not linked to an employee record.";
                return;
            }

            var record = AttendanceService.ListForDate(DateTime.Today, signedInEmployeeId.Value)
                .Find(item => item.EmployeeId == signedInEmployeeId.Value);
            myAttendanceStatusLabel.Text = record == null
                ? "No time has been recorded yet. Start with Time In when your duty begins."
                : $"Time in: {Clock(record.TimeIn)}  ·  Break: {Clock(record.BreakOut)} – {Clock(record.BreakIn)}\r\n" +
                  $"Time out: {Clock(record.TimeOut)}";
        }

        private static string Clock(TimeSpan? time)
            => time.HasValue ? DateTime.Today.Add(time.Value).ToString("h:mm tt") : "—";

        private void LoadCalendar()
        {
            try
            {
                DateTime selected = calendarMonth.SelectionStart.Date;
                calendarDateLabel.Text = selected.ToString("dddd, MMMM d, yyyy");
                DateTime monthStart = new DateTime(selected.Year, selected.Month, 1);
                DateTime monthEnd = monthStart.AddMonths(1).AddDays(-1);
                var holidays = CompanyService.ListHolidays(selected.Year);
                var monthLeaveRequests = LeaveService.ListForRange(monthStart, monthEnd);
                var selectedHolidays = holidays.Where(holiday => holiday.HolidayDate.Date == selected).ToList();
                calendarHolidayLabel.Text = selectedHolidays.Count == 0
                    ? "No holiday on this date"
                    : "HOLIDAY  ·  " + string.Join("  /  ", selectedHolidays.Select(holiday =>
                        $"{holiday.HolidayName} ({holiday.HolidayType})"));
                calendarHolidayLabel.ForeColor = selectedHolidays.Count == 0
                    ? Theme.TextGray : Color.FromArgb(4, 120, 87);

                calendarMonth.RemoveAllBoldedDates();
                foreach (var h in holidays)
                {
                    if (h.HolidayDate < monthStart || h.HolidayDate > monthEnd) continue;
                    calendarMonth.AddBoldedDate(h.HolidayDate.Date);
                }
                foreach (var record in AttendanceService.ListForRange(monthStart, monthEnd))
                    calendarMonth.AddBoldedDate(record.AttendanceDate.Date);
                foreach (var leave in monthLeaveRequests.Where(item => item.Status == "Approved" && item.Paid))
                {
                    DateTime leaveStart = leave.StartDate.Date < monthStart ? monthStart : leave.StartDate.Date;
                    DateTime leaveEnd = leave.EndDate.Date > monthEnd ? monthEnd : leave.EndDate.Date;
                    for (DateTime date = leaveStart; date <= leaveEnd; date = date.AddDays(1))
                        calendarMonth.AddBoldedDate(date);
                }
                calendarMonth.UpdateBoldedDates();
                LoadCalendarDepartments();
                RefreshMyAttendanceStatus();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load calendar: " + ex.Message, "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void UpdateDepartmentFilter(List<Department> departments)
        {
            if (calendarDepartmentFilter == null) return;
            bool allowAllDepartments = !attendanceOnly || !attendanceDepartmentScopeId.HasValue;
            int? requestedDepartmentId = selectedCalendarDepartmentId;
            loadingDepartmentFilter = true;
            try
            {
                calendarDepartmentFilter.BeginUpdate();
                calendarDepartmentFilter.Items.Clear();
                if (allowAllDepartments)
                    calendarDepartmentFilter.Items.Add(new DepartmentFilterOption(null, "All Departments"));
                foreach (var department in departments)
                    calendarDepartmentFilter.Items.Add(new DepartmentFilterOption(
                        department.DepartmentId, department.DepartmentName));

                int selectedIndex = 0;
                if (requestedDepartmentId.HasValue)
                {
                    for (int i = 0; i < calendarDepartmentFilter.Items.Count; i++)
                    {
                        if (calendarDepartmentFilter.Items[i] is DepartmentFilterOption option &&
                            option.DepartmentId == requestedDepartmentId)
                        {
                            selectedIndex = i;
                            break;
                        }
                    }
                }
                if (calendarDepartmentFilter.Items.Count > 0)
                    calendarDepartmentFilter.SelectedIndex = selectedIndex;
            }
            finally
            {
                calendarDepartmentFilter.EndUpdate();
                loadingDepartmentFilter = false;
            }

            if (!allowAllDepartments && departments.Count > 0 && !requestedDepartmentId.HasValue)
                selectedCalendarDepartmentId = departments[0].DepartmentId;
        }

        private void LoadCalendarDepartments()
        {
            loadingCalendar = true;
            var departments = CompanyService.ListDepartments();
            if (attendanceOnly && attendanceDepartmentScopeId.HasValue)
            {
                departments = departments.Where(department =>
                    department.DepartmentId == attendanceDepartmentScopeId.Value).ToList();
            }
            UpdateDepartmentFilter(departments);
            if (selectedCalendarDepartmentId.HasValue &&
                !departments.Any(department => department.DepartmentId == selectedCalendarDepartmentId.Value))
                selectedCalendarDepartmentId = null;
            var checkInCounts = CompanyService.CountDepartmentCheckIns(calendarMonth.SelectionStart.Date);
            calendarDepartmentCards.SuspendLayout();
            calendarDepartmentCards.Controls.Clear();
            if (departments.Count == 0)
            {
                calendarDepartmentCards.Controls.Add(new Label
                {
                    Text = attendanceOnly
                        ? "Your employee profile is not assigned to a department. Ask HR / Cash Manager to update it."
                        : "No departments have been added yet.", AutoSize = true,
                    ForeColor = Theme.TextGray, Font = CompanyBody, Margin = new Padding(8, 10, 8, 8)
                });
            }
            else
            {
                foreach (var department in departments)
                {
                    int departmentId = department.DepartmentId;
                    int checkedInCount = checkInCounts.TryGetValue(departmentId, out int count) ? count : 0;
                    bool selected = selectedCalendarDepartmentId == departmentId;
                    var card = new RoundedPanel
                    {
                         Size = new Size(240, 76), Margin = new Padding(4),
                        BackColor = selected ? Color.FromArgb(239, 246, 255) : Color.White,
                        BorderColor = selected ? Theme.Accent : Theme.CardBorder,
                        SurroundColor = Color.White,
                        CornerRadius = 10, Shadow = false,
                        Cursor = Cursors.Hand, Tag = departmentId
                    };
                    var name = new Label
                    {
                        Text = department.DepartmentName, Location = new Point(10, 9),
                        Size = new Size(220, 25), AutoEllipsis = false,
                        Font = CompanySmallBold, ForeColor = selected ? Theme.Accent : Theme.TextDark,
                        Cursor = Cursors.Hand, BackColor = Color.Transparent
                    };
                    var countLabel = new Label
                    {
                        Text = $"{checkedInCount} checked in", Location = new Point(10, 39),
                        Size = new Size(220, 20), Font = CompanySmall,
                        ForeColor = selected ? Theme.Accent : Theme.TextGray,
                        Cursor = Cursors.Hand, BackColor = Color.Transparent
                    };
                    card.Click += (s, e) => SelectCalendarDepartment(departmentId);
                    name.Click += (s, e) => SelectCalendarDepartment(departmentId);
                    countLabel.Click += (s, e) => SelectCalendarDepartment(departmentId);
                    card.Controls.Add(name);
                    card.Controls.Add(countLabel);
                    calendarDepartmentCards.Controls.Add(card);
                }
            }
            calendarDepartmentCards.ResumeLayout();
            loadingCalendar = false;
            if (selectedCalendarDepartmentId.HasValue)
                LoadCalendarDepartmentAttendance();
            else
                LoadCalendarDepartmentAttendance();
        }

        private void FitCalendarDepartmentSection()
        {
            if (calendarDetails == null || calendarDepartmentCards == null ||
                calendarDetails.RowStyles.Count < 3 || calendarDepartmentCards.ClientSize.Width <= 0)
                return;

            int cardCount = calendarDepartmentCards.Controls.OfType<RoundedPanel>().Count();
            int targetHeight;
            if (cardCount == 0)
            {
                targetHeight = 54;
            }
            else
            {
                const int cardWidthWithMargin = 248;
                int availableWidth = Math.Max(1,
                    calendarDepartmentCards.ClientSize.Width - calendarDepartmentCards.Padding.Horizontal);
                int columns = Math.Max(1, (availableWidth + 8) / cardWidthWithMargin);
                int rows = (int)Math.Ceiling(cardCount / (double)columns);
                // Each 76px card has 4px top/bottom margins. Keep only a
                // compact 12px breathing room beneath the final row.
                targetHeight = rows * 84 + calendarDepartmentCards.Padding.Top + 12;
            }

            RowStyle row = calendarDetails.RowStyles[2];
            if (row.SizeType != SizeType.Absolute || Math.Abs(row.Height - targetHeight) > 0.5f)
            {
                row.SizeType = SizeType.Absolute;
                row.Height = targetHeight;
                calendarDetails.PerformLayout();
            }
        }

        private void SelectCalendarDepartment(int departmentId)
        {
            if (selectedCalendarDepartmentId == departmentId) return;
            if (calendarDepartmentFilter != null)
            {
                for (int i = 0; i < calendarDepartmentFilter.Items.Count; i++)
                {
                    if (calendarDepartmentFilter.Items[i] is DepartmentFilterOption option &&
                        option.DepartmentId == departmentId)
                    {
                        calendarDepartmentFilter.SelectedIndex = i;
                        return;
                    }
                }
            }
            selectedCalendarDepartmentId = departmentId;
            foreach (Control control in calendarDepartmentCards.Controls)
            {
                if (control is not Panel card || card.Tag is not int cardDepartmentId) continue;
                bool selected = cardDepartmentId == departmentId;
                card.BackColor = selected ? Color.FromArgb(239, 246, 255) : Color.White;
                if (card is RoundedPanel rounded)
                {
                    rounded.BorderColor = selected ? Theme.Accent : Theme.CardBorder;
                    rounded.Invalidate();
                }
                foreach (Control child in card.Controls)
                {
                    child.ForeColor = selected ? Theme.Accent
                        : child is Label label && label.Text.EndsWith("checked in", StringComparison.Ordinal)
                            ? Theme.TextGray : Theme.TextDark;
                }
            }
            LoadCalendarDepartmentAttendance();
        }

        private void LoadCalendarDepartmentAttendance()
        {
            if (loadingCalendar) return;
            DateTime selected = calendarMonth.SelectionStart.Date;
            var departments = CompanyService.ListDepartments();
            if (attendanceOnly && attendanceDepartmentScopeId.HasValue)
                departments = departments.Where(department =>
                    department.DepartmentId == attendanceDepartmentScopeId.Value).ToList();
            if (selectedCalendarDepartmentId is int departmentId)
                departments = departments.Where(department => department.DepartmentId == departmentId).ToList();

            var attendanceRows = new List<(string DepartmentName, AttendanceRecord Record)>();
            foreach (var department in departments)
                foreach (var record in CompanyService.ListDepartmentAttendance(department.DepartmentId, selected))
                    attendanceRows.Add((department.DepartmentName, record));

            var leaveByEmployee = LeaveService.ListForRange(selected, selected)
                .GroupBy(leave => leave.EmployeeId)
                .ToDictionary(group => group.Key, group => string.Join(", ", group.Select(leave =>
                    leave.Status == "Approved" && leave.Paid ? "Approved (Paid)" : leave.Status)));
            var table = new DataTable();
            table.Columns.Add("EmployeeID", typeof(int));
            table.Columns.Add("AttendanceDate", typeof(DateTime));
            table.Columns.Add("Employee");
            table.Columns.Add("Department");
            table.Columns.Add("Time In");
            table.Columns.Add("Time Out");
            table.Columns.Add("Total Hrs");
            table.Columns.Add("OT Hrs");
            table.Columns.Add("Status");
            table.Columns.Add("OvertimeMinutes", typeof(int));
            table.Columns.Add("OvertimeApproved", typeof(bool));
            table.Columns.Add("Undertime");
            foreach (var row in attendanceRows)
            {
                var record = row.Record;
                int overtimeMinutes = record.TimeOut.HasValue ? AttendanceService.GetOvertimeMinutes(record) : 0;
                decimal totalHours = 0m;
                if (record.TimeIn.HasValue && record.TimeOut.HasValue)
                {
                    TimeSpan worked = record.TimeOut.Value - record.TimeIn.Value;
                    if (record.BreakOut.HasValue && record.BreakIn.HasValue)
                        worked -= record.BreakIn.Value - record.BreakOut.Value;
                    totalHours = Math.Max(0, (decimal)worked.TotalHours);
                }
                string status = record.Status;
                if (leaveByEmployee.TryGetValue(record.EmployeeId, out var leaveStatus) &&
                    !string.IsNullOrWhiteSpace(leaveStatus) && status == "Absent")
                    status = leaveStatus;
                table.Rows.Add(record.EmployeeId, record.AttendanceDate.Date, record.EmployeeName,
                    row.DepartmentName,
                    record.TimeIn?.ToString(@"hh\:mm") ?? "—",
                    record.TimeOut?.ToString(@"hh\:mm") ?? "—",
                    totalHours.ToString("0.##"),
                    (overtimeMinutes / 60m).ToString("0.##"), status,
                    overtimeMinutes, record.OvertimeApproved, UndertimeText(record));
            }
            calendarEventsGrid.SuspendLayout();
            try
            {
                calendarEventsGrid.DataSource = table;
                if (calendarEventsGrid.Columns["EmployeeID"] is DataGridViewColumn employeeIdColumn &&
                    employeeIdColumn.DataGridView != null)
                    employeeIdColumn.Visible = false;
                if (calendarEventsGrid.Columns["AttendanceDate"] is DataGridViewColumn attendanceDateColumn &&
                    attendanceDateColumn.DataGridView != null)
                    attendanceDateColumn.Visible = false;
                if (calendarEventsGrid.Columns["OvertimeMinutes"] is DataGridViewColumn overtimeMinutesColumn &&
                    overtimeMinutesColumn.DataGridView != null)
                    overtimeMinutesColumn.Visible = false;
                if (calendarEventsGrid.Columns["OvertimeApproved"] is DataGridViewColumn overtimeApprovedColumn &&
                    overtimeApprovedColumn.DataGridView != null)
                    overtimeApprovedColumn.Visible = false;
                if (calendarEventsGrid.Columns["Undertime"] is DataGridViewColumn undertimeDataColumn &&
                    undertimeDataColumn.DataGridView != null)
                    undertimeDataColumn.Visible = true;
                if (attendanceOnly && calendarEventsGrid.Columns["RecordAttendance"] is not DataGridViewColumn)
                {
                    var recordColumn = new DataGridViewButtonColumn
                    {
                        Name = "RecordAttendance",
                        HeaderText = "Action",
                        Text = "Record",
                        UseColumnTextForButtonValue = true,
                        Width = 86,
                        FlatStyle = FlatStyle.Flat
                    };
                    calendarEventsGrid.Columns.Add(recordColumn);
                }
                ConfigureCalendarEventsColumns();
                calendarEventsGrid.EmptyMessage = "No attendance records for the selected date";
                calendarEventsGrid.Invalidate();
            }
            finally
            {
                calendarEventsGrid.ResumeLayout(true);
            }
        }

        private void ConfigureCalendarEventsColumns()
        {
            if (calendarEventsGrid == null || calendarEventsGrid.IsDisposed ||
                !calendarEventsGrid.IsHandleCreated)
                return;

            try
            {
                calendarEventsGrid.SuspendLayout();
                SetCalendarColumnWidth("Employee", 120);
                SetCalendarColumnWidth("Department", 145);
                SetCalendarColumnWidth("Time In", 82);
                SetCalendarColumnWidth("Time Out", 82);
                SetCalendarColumnWidth("Total Hrs", 90);
                SetCalendarColumnWidth("OT Hrs", 72);
                SetCalendarColumnWidth("Status", 90);
                SetCalendarColumnWidth("Undertime", 150);
                SetCalendarColumnWidth("RecordAttendance", 90);
            }
            catch
            {
                // Data binding can temporarily detach generated columns. A
                // visual resize failure must never interrupt attendance loading.
            }
            finally
            {
                calendarEventsGrid.ResumeLayout(true);
            }
        }

        private void SetCalendarColumnWidth(string columnName, int width)
        {
            if (calendarEventsGrid.Columns[columnName] is not DataGridViewColumn column ||
                column.DataGridView == null || column.DataGridView != calendarEventsGrid)
                return;

            column.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            if (column.DataGridView != null)
                column.Width = width;
        }

        // e.g. "1h 20m (Needs follow-up)" until management has talked to the employee.
        private static string UndertimeText(AttendanceRecord record)
        {
            int minutes = AttendanceService.GetUndertimeMinutes(record);
            if (minutes == 0) return "—";
            string state = record.UndertimeStatus == "Open" ? " (Needs follow-up)"
                         : record.UndertimeStatus == "Resolved" ? " (Discussed)" : "";
            return AttendanceService.FormatDuration(minutes) + state;
        }

        private void ApproveSelectedOvertime()
        {
            if (calendarEventsGrid.CurrentRow == null ||
                calendarEventsGrid.CurrentRow.Cells["EmployeeID"].Value is not int employeeId ||
                calendarEventsGrid.CurrentRow.Cells["OvertimeMinutes"].Value is not int overtimeMinutes ||
                overtimeMinutes <= 0)
            {
                MessageBox.Show("Select a completed attendance row with overtime.", "Overtime Approval",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (Convert.ToBoolean(calendarEventsGrid.CurrentRow.Cells["OvertimeApproved"].Value))
            {
                MessageBox.Show("This overtime has already been approved.", "Overtime Approval",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            DateTime attendanceDate = Convert.ToDateTime(calendarEventsGrid.CurrentRow.Cells["AttendanceDate"].Value);
            try
            {
                AttendanceService.SetOvertimeApproval(employeeId, attendanceDate, true);
                LoadCalendar();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not approve overtime: " + ex.Message, "Overtime Approval",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OpenSelectedSupervisorAttendance()
        {
            if (!attendanceOnly) return;
            if (calendarEventsGrid.CurrentRow?.Cells["EmployeeID"].Value is not int employeeId ||
                string.IsNullOrWhiteSpace(calendarEventsGrid.CurrentRow.Cells["Employee"].Value?.ToString()))
            {
                MessageBox.Show(this, "Select an employee from the attendance list first.",
                    "Team Attendance", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string employeeName = calendarEventsGrid.CurrentRow.Cells["Employee"].Value?.ToString() ?? "Employee";
            OpenSupervisorAttendance(employeeId, employeeName);
        }

        private void OpenMyAttendance()
        {
            if (!attendanceOnly || !signedInEmployeeId.HasValue) return;
            if (calendarMonth.SelectionStart.Date != DateTime.Today)
            {
                MessageBox.Show(this, "Attendance can only be recorded for today. Select today's date in the calendar.",
                    "My Attendance", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var entry = new SupervisorAttendanceEntryForm(
                "My attendance", signedInEmployeeId.Value, LoadCalendar);
            entry.ShowDialog(this);
            LoadCalendar();
        }

        private void OpenSupervisorAttendance(int employeeId, string employeeName)
        {
            if (calendarMonth.SelectionStart.Date != DateTime.Today)
            {
                MessageBox.Show(this, "Attendance can only be recorded for today. Select today's date in the calendar.",
                    "Team Attendance", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using var entry = new SupervisorAttendanceEntryForm(employeeName, employeeId, LoadCalendar);
            entry.ShowDialog(this);
        }

        // ------------------------------------------------------------------
        // DEPARTMENTS
        // ------------------------------------------------------------------
        private TabPage BuildDepartmentsTab()
        {
            var page = new TabPage("Departments") { BackColor = Theme.Bg, Padding = Padding.Empty, AutoScroll = true };
            var setupCard = BuildCard(102);
            setupCard.Padding = new Padding(18, 13, 18, 12);
            var toolbar = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            var departmentField = InputField.Create("DEPARTMENT NAME", false, new Size(320, 36), Point.Empty);
            departmentName = departmentField.box;
            departmentName.PlaceholderText = "e.g., Site Operations";
            departmentField.container.Location = new Point(0, 0);
            departmentField.container.Size = new Size(340, 68);
            var addBtn = new ModernButton
            {
                Text = "Add Department", Location = new Point(350, 22), Size = new Size(150, 36),
                SurroundColor = Color.White, ShowPlus = true
            };
            addBtn.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(departmentName.Text))
                {
                    MessageBox.Show("Enter a department name.", "Missing Info", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                try
                {
                    CompanyService.AddDepartment(departmentName.Text.Trim());
                    departmentName.Clear();
                    LoadDepartments();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Could not add department: " + ex.Message, "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            toolbar.Resize += (s, e) =>
            {
                bool stackToolbar = toolbar.ClientSize.Width < 520;
                if (stackToolbar)
                {
                    setupCard.Height = 150;
                    departmentField.container.Location = new Point(0, 0);
                    departmentField.container.Size = new Size(Math.Max(0, toolbar.ClientSize.Width), 68);
                    addBtn.Location = new Point(0, 78);
                    addBtn.Width = Math.Min(150, Math.Max(0, toolbar.ClientSize.Width));
                }
                else
                {
                    setupCard.Height = 102;
                    departmentField.container.Location = new Point(0, 0);
                    departmentField.container.Size = new Size(340, 68);
                    addBtn.Location = new Point(350, 22);
                    addBtn.Width = 150;
                }
            };
            toolbar.Controls.Add(departmentField.container);
            toolbar.Controls.Add(addBtn);

            var gridCard = BuildCard();
            gridCard.Padding = new Padding(1);
            var gridHeader = new Panel { Dock = DockStyle.Top, Height = 62, BackColor = Color.White };
            var departmentTitle = new Label
            {
                Text = "Company departments", Location = new Point(18, 10), Size = new Size(280, 22), AutoEllipsis = true,
                Font = CompanyBodyBold, ForeColor = Theme.TextDark, BackColor = Color.White
            };
            var departmentDescription = new Label
            {
                Text = "Use departments to organize attendance, employee records, and payroll reporting.",
                Location = new Point(18, 32), Size = new Size(620, 18), AutoEllipsis = true, Font = CompanySmall,
                ForeColor = Theme.TextGray, BackColor = Color.White
            };
            gridHeader.Controls.Add(departmentTitle);
            gridHeader.Controls.Add(departmentDescription);
            var deleteBtn = BuildDangerButton("Remove Selected");
            deleteBtn.Size = new Size(154, 36);
            deleteBtn.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            deleteBtn.Click += (s, e) =>
            {
                if (departmentsGrid.CurrentRow?.Cells["DepartmentID"].Value is not int id) return;
                if (MessageBox.Show(this, "Remove this department? Employees remain in the system, but should be reassigned to another department.",
                        "Remove Department", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return;
                try { CompanyService.DeleteDepartment(id); LoadDepartments(); }
                catch (Exception ex) { MessageBox.Show(ex.Message, "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            };
            var departmentsFooter = new Panel
            {
                Dock = DockStyle.Bottom, Height = 50, BackColor = Color.White,
                Padding = new Padding(14, 6, 14, 8)
            };
            departmentsFooter.Controls.Add(deleteBtn);
            departmentsFooter.Resize += (s, e) =>
                deleteBtn.Location = new Point(
                    Math.Max(0, departmentsFooter.ClientSize.Width - deleteBtn.Width - departmentsFooter.Padding.Right),
                    Math.Max(0, departmentsFooter.ClientSize.Height - deleteBtn.Height - departmentsFooter.Padding.Bottom));
            gridHeader.Resize += (s, e) =>
            {
                int textWidth = Math.Max(0, gridHeader.ClientSize.Width - 36);
                departmentTitle.Width = textWidth;
                departmentDescription.Width = textWidth;
            };
            departmentsGrid = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true };
            GridStyle.Apply(departmentsGrid);
            departmentsGrid.DefaultCellStyle.Font = CompanyBody;
            departmentsGrid.ColumnHeadersDefaultCellStyle.Font = CompanyBodyBold;

            gridCard.Controls.Add(departmentsGrid);
            gridCard.Controls.Add(departmentsFooter);
            gridCard.Controls.Add(gridHeader);
            setupCard.Controls.Add(toolbar);
            page.Controls.Add(gridCard);
            page.Controls.Add(setupCard);
            page.Controls.Add(BuildPageHeader("Departments", "Create the departments used across your employee directory, attendance monitoring, and payroll reports."));
            return page;
        }

        private void LoadDepartments()
        {
            try
            {
                var departments = CompanyService.ListDepartments();
                var table = new DataTable();
                table.Columns.Add("DepartmentID", typeof(int));
                table.Columns.Add("Name");
                foreach (var d in departments)
                    table.Rows.Add(d.DepartmentId, d.DepartmentName);
                departmentsGrid.DataSource = table;
                departmentsGrid.Columns["DepartmentID"]!.Visible = false;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load departments: " + ex.Message, "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private sealed class AttendanceDataGridView : DataGridView
        {
            [System.ComponentModel.DesignerSerializationVisibility(
                System.ComponentModel.DesignerSerializationVisibility.Hidden)]
            public string EmptyMessage { get; set; } = "No attendance records for the selected date";

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (Rows.Count != 0 || !ColumnHeadersVisible || ClientSize.Height <= ColumnHeadersHeight)
                    return;

                var body = new Rectangle(0, ColumnHeadersHeight, ClientSize.Width,
                    ClientSize.Height - ColumnHeadersHeight);
                using (var brush = new SolidBrush(BackColor))
                    e.Graphics.FillRectangle(brush, body);
                TextRenderer.DrawText(e.Graphics, EmptyMessage, Theme.Body,
                    new Rectangle(body.X + 12, body.Y + 12, Math.Max(1, body.Width - 24), Math.Max(1, body.Height - 24)),
                    Theme.TextGray, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPrefix);
            }
        }
    }
}
