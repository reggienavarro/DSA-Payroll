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

        private TextBox hourlyRateBox = null!, benefitNameBox = null!, benefitAmountBox = null!;
        private ComboBox payrollFrequencyCombo = null!;
        private ComboBox payrollModeCombo = null!;
        private Label payrollPolicyStatus = null!;
        private DataGridView benefitsGrid = null!;
        private DataGridView calendarEventsGrid = null!;
        private FlowLayoutPanel calendarDepartmentCards = null!;
        private MonthCalendar calendarMonth = null!;
        private Label calendarDateLabel = null!, calendarHolidayLabel = null!;
        private int? selectedCalendarDepartmentId;
        private bool loadingCalendar;
        private DataGridView departmentsGrid = null!;
        private TextBox departmentName = null!;
        private readonly System.Windows.Forms.Timer calendarRefreshTimer = new() { Interval = 30000 };
        private TabControl companyTabs = null!;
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
            Padding = new Padding(24);
            Font = CompanyBody;

            companyTabs = new TabControl { Dock = DockStyle.Fill, Font = CompanyBody };
            if (!attendanceOnly)
            {
                companyTabs.TabPages.Add(BuildBenefitsTab());
                companyTabs.TabPages.Add(BuildPayslipFormatTab());
                companyTabs.TabPages.Add(BuildPayrollPolicyTab());
            }
            companyTabs.TabPages.Add(BuildCalendarTab());
            if (!attendanceOnly)
                companyTabs.TabPages.Add(BuildDepartmentsTab());
            Controls.Add(companyTabs);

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

        private TabPage BuildPayslipFormatTab()
        {
            var page = new TabPage("Payslip Format") { BackColor = Theme.Bg, Padding = new Padding(20) };
            var heading = new Label
            {
                Text = "Payslip format", Font = Theme.H2, ForeColor = Theme.TextDark,
                Dock = DockStyle.Top, Height = 38, BackColor = Theme.Bg
            };
            var note = new Label
            {
                Text = "Choose the optional items your company uses. Basic pay and statutory deductions remain included for accurate payroll records.",
                Font = CompanySmall, ForeColor = Theme.TextGray, Dock = DockStyle.Top, Height = 38, BackColor = Theme.Bg
            };
            var checklist = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, Height = 210, FlowDirection = FlowDirection.TopDown,
                WrapContents = true, BackColor = Color.White, Padding = new Padding(16)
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
            AddFormatCheck(checklist, "individualEarning", "Individual employee earning / incentive");

            var individualNote = new Label
            {
                Text = "Individual earning is for one employee only, such as a site incentive or performance incentive. It does not become a company-wide default.",
                Font = CompanySmall, ForeColor = Theme.TextGray, Dock = DockStyle.Top, Height = 42,
                Padding = new Padding(0, 10, 0, 0), BackColor = Theme.Bg
            };
            var save = new ModernButton
            {
                Text = "Save Payslip Format", Dock = DockStyle.Top, Height = 38,
                Size = new Size(190, 38), SurroundColor = Theme.Bg
            };
            save.Click += (s, e) => SavePayslipFormat();
            var actionBar = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = Theme.Bg };
            save.Location = new Point(0, 5);
            actionBar.Controls.Add(save);

            page.Controls.Add(actionBar);
            page.Controls.Add(individualNote);
            page.Controls.Add(checklist);
            page.Controls.Add(note);
            page.Controls.Add(heading);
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
                payslipFormatChecks["individualEarning"].Checked = format.IncludeIndividualEarning;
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
                    IncludeInternalCommission = payslipFormatChecks["commission"].Checked,
                    IncludeIndividualEarning = payslipFormatChecks["individualEarning"].Checked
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
            var page = new TabPage("Payroll Release") { BackColor = Theme.Bg, Padding = new Padding(24) };
            var heading = new Label
            {
                Text = "Default payroll release", Font = Theme.H2, ForeColor = Theme.TextDark,
                Dock = DockStyle.Top, Height = 42, BackColor = Theme.Bg
            };
            var explanation = new Label
            {
                Text = "Choose the regular payroll frequency and whether payslips release automatically after each cutoff or wait for manual review.",
                Font = CompanySmall, ForeColor = Theme.TextGray, Dock = DockStyle.Top,
                Height = 42, BackColor = Theme.Bg
            };
            var choices = new Panel { Dock = DockStyle.Top, Height = 138, BackColor = Theme.Bg };
            choices.Controls.Add(new Label
            {
                Text = "Company release frequency", Font = CompanyBodyBold, ForeColor = Theme.TextDark,
                Location = new Point(0, 5), Size = new Size(250, 24), BackColor = Theme.Bg
            });
            payrollFrequencyCombo = new ComboBox
            {
                Location = new Point(0, 34), Width = 340, DropDownStyle = ComboBoxStyle.DropDownList,
                Font = CompanyBody
            };
            payrollFrequencyCombo.Items.Add(new PayrollPeriodOption(7, "Every 7 days (weekly)"));
            payrollFrequencyCombo.Items.Add(new PayrollPeriodOption(15, "Every 15 days (semi-monthly: 1–15 / 16–end)"));
            payrollFrequencyCombo.Items.Add(new PayrollPeriodOption(30, "Every 1 month (calendar month)"));
            choices.Controls.Add(new Label
            {
                Text = "Payroll processing mode", Font = CompanyBodyBold, ForeColor = Theme.TextDark,
                Location = new Point(0, 70), Size = new Size(260, 24), BackColor = Theme.Bg
            });
            payrollModeCombo = new ComboBox
            {
                Location = new Point(0, 99), Width = 340, DropDownStyle = ComboBoxStyle.DropDownList,
                Font = CompanyBody
            };
            payrollModeCombo.Items.Add(new PayrollModeOption(true, "Automatic release after cutoff"));
            payrollModeCombo.Items.Add(new PayrollModeOption(false, "Manual review and release"));
            var save = new ModernButton
            {
                Text = "Save Payroll Policy", Location = new Point(355, 96), Size = new Size(190, 38),
                SurroundColor = Theme.Bg
            };
            save.Click += (s, e) => SavePayrollPolicy();
            payrollPolicyStatus = new Label
            {
                Text = "", Font = CompanySmall, ForeColor = Theme.TextGray, Dock = DockStyle.Top,
                Height = 48, BackColor = Theme.Bg
            };
            choices.Controls.Add(payrollFrequencyCombo);
            choices.Controls.Add(payrollModeCombo);
            choices.Controls.Add(save);
            page.Controls.Add(payrollPolicyStatus);
            page.Controls.Add(choices);
            page.Controls.Add(explanation);
            page.Controls.Add(heading);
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

        // ------------------------------------------------------------------
        // COMPANY BENEFITS
        // ------------------------------------------------------------------
        private TabPage BuildBenefitsTab()
        {
            var page = new TabPage("Company Benefits") { BackColor = Theme.Bg, Padding = new Padding(20) };
            var info = new Label
            {
                Text = "Add company benefits and their default amounts. Each new payslip includes these benefits by default.",
                Font = CompanySmall, ForeColor = Theme.TextGray, Dock = DockStyle.Top,
                Height = 34, BackColor = Theme.Bg
            };
            var entryBar = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = Theme.Bg };
            benefitNameBox = new TextBox { Location = new Point(0, 7), Width = 280, PlaceholderText = "Benefit name" };
            benefitAmountBox = new TextBox { Location = new Point(290, 7), Width = 130, PlaceholderText = "Default amount" };
            var addBenefit = new ModernButton
            {
                Text = "Add Benefit", Location = new Point(430, 4), Size = new Size(140, 36), SurroundColor = Theme.Bg
            };
            addBenefit.Click += (s, e) => AddBenefit();
            entryBar.Controls.Add(benefitNameBox);
            entryBar.Controls.Add(benefitAmountBox);
            entryBar.Controls.Add(addBenefit);

            var settingsBar = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = Theme.Bg };
            var rateLabel = new Label
            {
                Text = "Default hourly rate for new employees",
                Location = new Point(0, 11), Size = new Size(260, 24),
                Font = CompanyBody, ForeColor = Theme.TextDark
            };
            hourlyRateBox = new TextBox { Location = new Point(270, 7), Width = 130, TextAlign = HorizontalAlignment.Right };
            var saveRate = new ModernButton
            {
                Text = "Save Rate", Location = new Point(410, 4), Size = new Size(120, 36), SurroundColor = Theme.Bg
            };
            saveRate.Click += (s, e) => SaveDefaultHourlyRate();
            settingsBar.Controls.Add(rateLabel);
            settingsBar.Controls.Add(hourlyRateBox);
            settingsBar.Controls.Add(saveRate);

            var deleteBar = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Theme.Bg };
            var deleteBenefit = new ModernButton
            {
                Text = "Delete Selected Benefit", Location = new Point(0, 4), Size = new Size(205, 34),
                SurroundColor = Theme.Bg,
                FillColor = Color.FromArgb(229, 231, 235)
            };
            deleteBenefit.ForeColor = Theme.TextDark;
            deleteBenefit.Click += (s, e) => DeleteSelectedBenefit();
            deleteBar.Controls.Add(deleteBenefit);

            benefitsGrid = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true };
            GridStyle.Apply(benefitsGrid);
            benefitsGrid.DefaultCellStyle.Font = CompanyBody;
            benefitsGrid.ColumnHeadersDefaultCellStyle.Font = CompanyBodyBold;
            page.Controls.Add(benefitsGrid);
            page.Controls.Add(deleteBar);
            page.Controls.Add(settingsBar);
            page.Controls.Add(entryBar);
            page.Controls.Add(info);
            return page;
        }

        private void LoadBenefits()
        {
            try
            {
                var benefits = CompanyService.ListBenefits();
                var table = new DataTable();
                table.Columns.Add("BenefitID", typeof(int));
                table.Columns.Add("Benefit");
                table.Columns.Add("Default Amount", typeof(decimal));
                foreach (var benefit in benefits)
                    table.Rows.Add(benefit.BenefitId, benefit.BenefitName, benefit.DefaultAmount);
                benefitsGrid.DataSource = table;
                if (benefitsGrid.Columns["BenefitID"] is DataGridViewColumn idColumn)
                    idColumn.Visible = false;
                if (benefitsGrid.Columns["Default Amount"] is DataGridViewColumn amountColumn)
                    amountColumn.DefaultCellStyle.Format = "N2";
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
            if (name.Length == 0 || !decimal.TryParse(benefitAmountBox.Text, out decimal amount) || amount < 0)
            {
                MessageBox.Show("Enter a benefit name and a non-negative amount.", "Check benefit details",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                CompanyService.AddBenefit(name, amount);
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
            var page = new TabPage("Calendar") { BackColor = Theme.Bg, Padding = new Padding(20) };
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
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 72));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var title = new Label
            {
                Text = "Calendar & Attendance",
                Font = Theme.H2,
                ForeColor = Theme.TextDark,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Theme.Bg
            };
            calendarDateLabel = new Label
            {
                Font = CompanyBodyBold,
                ForeColor = Theme.TextGray,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Theme.Bg
            };
            calendarMonth = new MonthCalendar
            {
                Dock = DockStyle.Top,
                MaxSelectionCount = 1,
                CalendarDimensions = new Size(1, 1),
                FirstDayOfWeek = Day.Sunday,
                BackColor = Color.White
            };
            calendarMonth.DateChanged += (s, e) => LoadCalendar();

            var calendarColumn = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = attendanceOnly ? 1 : 2,
                BackColor = Theme.Bg, Margin = Padding.Empty, Padding = Padding.Empty
            };
            calendarColumn.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            calendarColumn.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            calendarMonth.Dock = DockStyle.Top;
            calendarColumn.Controls.Add(calendarMonth, 0, 0);
            if (!attendanceOnly)
            {
                calendarColumn.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                calendarColumn.Controls.Add(BuildMyAttendancePanel(), 0, 1);
            }

            calendarEventsGrid = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true };
            GridStyle.Apply(calendarEventsGrid);
            calendarEventsGrid.DefaultCellStyle.Font = CompanyBody;
            calendarEventsGrid.ColumnHeadersDefaultCellStyle.Font = CompanyBodyBold;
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
                Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight, BackColor = Color.White,
                Padding = new Padding(6)
            };

            var details = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5,
                BackColor = Theme.Bg, Padding = new Padding(0)
            };
            details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            details.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            details.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            details.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
            details.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            details.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            calendarHolidayLabel = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
                Font = CompanyBodyBold, ForeColor = Theme.TextDark,
                BackColor = Color.White, Padding = new Padding(12, 0, 8, 0),
                AutoEllipsis = true
            };
            var departmentHeading = new Label
            {
                Text = "CHOOSE A DEPARTMENT  ·  CHECKED IN ON THIS DATE", Dock = DockStyle.Fill,
                Font = CompanySmallBold, ForeColor = Theme.TextGray,
                TextAlign = ContentAlignment.MiddleLeft, BackColor = Theme.Bg
            };
            var attendanceToolbar = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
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
            details.Controls.Add(calendarHolidayLabel, 0, 0);
            details.Controls.Add(departmentHeading, 0, 1);
            details.Controls.Add(calendarDepartmentCards, 0, 2);
            details.Controls.Add(attendanceToolbar, 0, 3);
            details.Controls.Add(calendarEventsGrid, 0, 4);

            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(calendarDateLabel, 1, 0);
            layout.Controls.Add(details, 0, 1);
            layout.Controls.Add(calendarColumn, 1, 1);
            page.Controls.Add(layout);
            return page;
        }

        private Panel BuildMyAttendancePanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill, BackColor = Color.White,
                Padding = new Padding(16), Margin = new Padding(0, 8, 0, 0)
            };
            panel.Paint += (s, e) =>
            {
                using var border = new Pen(Theme.CardBorder);
                e.Graphics.DrawRectangle(border, 0, 0, panel.Width - 1, panel.Height - 1);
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
            var recordCard = new Panel
            {
                Location = new Point(16, 70), Size = new Size(440, 68), BackColor = Theme.AccentSoft,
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

        private void LoadCalendarDepartments()
        {
            loadingCalendar = true;
            var departments = CompanyService.ListDepartments();
            if (attendanceOnly)
            {
                departments = attendanceDepartmentScopeId.HasValue
                    ? departments.Where(department => department.DepartmentId == attendanceDepartmentScopeId.Value).ToList()
                    : new List<Department>();
            }
            var checkInCounts = CompanyService.CountDepartmentCheckIns(calendarMonth.SelectionStart.Date);
            int targetDepartmentId = selectedCalendarDepartmentId ?? departments.FirstOrDefault()?.DepartmentId ?? 0;
            int targetIndex = departments.FindIndex(department => department.DepartmentId == targetDepartmentId);
            if (targetIndex < 0 && departments.Count > 0) targetIndex = 0;
            selectedCalendarDepartmentId = targetIndex >= 0 ? departments[targetIndex].DepartmentId : null;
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
                    var card = new Panel
                    {
                        Size = new Size(205, 76), Margin = new Padding(4),
                        BackColor = selected ? Color.FromArgb(239, 246, 255) : Color.White,
                        BorderStyle = BorderStyle.FixedSingle, Cursor = Cursors.Hand, Tag = departmentId
                    };
                    var name = new Label
                    {
                        Text = department.DepartmentName, Location = new Point(10, 9),
                        Size = new Size(181, 25), AutoEllipsis = true,
                        Font = CompanyBodyBold, ForeColor = selected ? Theme.Accent : Theme.TextDark,
                        Cursor = Cursors.Hand, BackColor = Color.Transparent
                    };
                    var countLabel = new Label
                    {
                        Text = $"{checkedInCount} checked in", Location = new Point(10, 39),
                        Size = new Size(181, 20), Font = CompanySmall,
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
                calendarEventsGrid.DataSource = null;
        }

        private void SelectCalendarDepartment(int departmentId)
        {
            if (selectedCalendarDepartmentId == departmentId) return;
            selectedCalendarDepartmentId = departmentId;
            foreach (Control control in calendarDepartmentCards.Controls)
            {
                if (control is not Panel card || card.Tag is not int cardDepartmentId) continue;
                bool selected = cardDepartmentId == departmentId;
                card.BackColor = selected ? Color.FromArgb(239, 246, 255) : Color.White;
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
            if (loadingCalendar || selectedCalendarDepartmentId is not int departmentId) return;
            if (attendanceOnly && departmentId != attendanceDepartmentScopeId)
            {
                calendarEventsGrid.DataSource = null;
                return;
            }
            DateTime selected = calendarMonth.SelectionStart.Date;
            var attendance = CompanyService.ListDepartmentAttendance(departmentId, selected);
            var leaveByEmployee = LeaveService.ListForRange(selected, selected)
                .GroupBy(leave => leave.EmployeeId)
                .ToDictionary(group => group.Key, group => string.Join(", ", group.Select(leave =>
                    leave.Status == "Approved" && leave.Paid ? "Approved (Paid)" : leave.Status)));
            var table = new DataTable();
            table.Columns.Add("EmployeeID", typeof(int));
            table.Columns.Add("AttendanceDate", typeof(DateTime));
            table.Columns.Add("Employee");
            table.Columns.Add("Status");
            table.Columns.Add("Time In");
            table.Columns.Add("Break Out");
            table.Columns.Add("Break In");
            table.Columns.Add("Time Out");
            table.Columns.Add("Overtime Hours");
            table.Columns.Add("Overtime Approval");
            table.Columns.Add("Leave");
            table.Columns.Add("OvertimeMinutes", typeof(int));
            table.Columns.Add("OvertimeApproved", typeof(bool));
            table.Columns.Add("Undertime");
            foreach (var record in attendance)
            {
                int overtimeMinutes = record.TimeOut.HasValue ? AttendanceService.GetOvertimeMinutes(record) : 0;
                table.Rows.Add(record.EmployeeId, record.AttendanceDate.Date, record.EmployeeName,
                    record.Status,
                    record.TimeIn?.ToString(@"hh\:mm") ?? "—",
                    record.BreakOut?.ToString(@"hh\:mm") ?? "—",
                    record.BreakIn?.ToString(@"hh\:mm") ?? "—",
                    record.TimeOut?.ToString(@"hh\:mm") ?? "—",
                    (overtimeMinutes / 60m).ToString("0.##"),
                    overtimeMinutes == 0 ? "—" : record.OvertimeApproved ? "Approved" : "Pending",
                    leaveByEmployee.TryGetValue(record.EmployeeId, out var leaveStatus) ? leaveStatus : "—",
                    overtimeMinutes, record.OvertimeApproved, UndertimeText(record));
            }
            calendarEventsGrid.DataSource = table;
            calendarEventsGrid.Columns["EmployeeID"]!.Visible = false;
            calendarEventsGrid.Columns["AttendanceDate"]!.Visible = false;
            calendarEventsGrid.Columns["OvertimeMinutes"]!.Visible = false;
            calendarEventsGrid.Columns["OvertimeApproved"]!.Visible = false;
            if (attendanceOnly && calendarEventsGrid.Columns["RecordAttendance"] == null)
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
            if (calendarEventsGrid.Columns["Employee"] is DataGridViewColumn employeeColumn)
                employeeColumn.AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
            foreach (string columnName in new[] { "Time In", "Break Out", "Break In", "Time Out", "Overtime Hours" })
                if (calendarEventsGrid.Columns[columnName] is DataGridViewColumn timeColumn)
                    timeColumn.MinimumWidth = 78;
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
            var page = new TabPage("Departments") { BackColor = Theme.Bg, Padding = new Padding(20) };
            var toolbar = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Theme.Bg };
            departmentName = new TextBox { Location = new Point(0, 6), Width = 260, PlaceholderText = "Department name" };
            var addBtn = new ModernButton
            {
                Text = "Add", Location = new Point(270, 3), Size = new Size(90, 32), SurroundColor = Theme.Bg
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
            toolbar.Controls.Add(departmentName);
            toolbar.Controls.Add(addBtn);

            var deleteBtn = new ModernButton
            {
                Text = "Delete Selected", Dock = DockStyle.Top, Height = 32, SurroundColor = Theme.Bg,
                FillColor = Color.FromArgb(229, 231, 235)
            };
            deleteBtn.ForeColor = Theme.TextDark;
            deleteBtn.Click += (s, e) =>
            {
                if (departmentsGrid.CurrentRow?.Cells["DepartmentID"].Value is not int id) return;
                try { CompanyService.DeleteDepartment(id); LoadDepartments(); }
                catch (Exception ex) { MessageBox.Show(ex.Message, "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            };
            departmentsGrid = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true };
            GridStyle.Apply(departmentsGrid);
            departmentsGrid.DefaultCellStyle.Font = CompanyBody;
            departmentsGrid.ColumnHeadersDefaultCellStyle.Font = CompanyBodyBold;

            page.Controls.Add(departmentsGrid);
            page.Controls.Add(deleteBtn);
            page.Controls.Add(toolbar);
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
    }
}
