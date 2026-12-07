using System;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PAYROLL.UI;

namespace PAYROLL
{
    public sealed class LeaveRequestsPanel : Panel
    {
        private static readonly Font LeaveBody = new Font("Segoe UI", 12.5f);
        private static readonly Font LeaveBodyBold = new Font("Segoe UI Semibold", 12.5f);
        private static readonly Font LeaveSmall = new Font("Segoe UI", 11f);

        private readonly string reviewer;
        private readonly Action? afterReview;
        private readonly DataGridView requestsGrid = new() { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ComboBox statusFilter = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
        private readonly Label pendingSummary = new();
        private readonly ModernButton approve = new() { Text = "Approve as Paid", Size = new Size(155, 38) };
        private readonly ModernButton reject = new() { Text = "Reject", Size = new Size(110, 38), FillColor = Color.FromArgb(229, 231, 235), ForeColor = Theme.TextDark };
        private readonly ModernButton manageCredits = new() { Text = "Manage Credits", Size = new Size(140, 34) };

        public LeaveRequestsPanel(string reviewer, Action? afterReview = null)
        {
            this.reviewer = reviewer;
            this.afterReview = afterReview;
            BackColor = Theme.Bg;
            Padding = new Padding(20);
            Font = LeaveBody;

            var heading = new RoundedPanel
            {
                Dock = DockStyle.Top, Height = 84, BackColor = Color.White,
                SurroundColor = Theme.Bg, BorderColor = Theme.CardBorder,
                CornerRadius = 10, Shadow = false, Padding = new Padding(10)
            };
            var title = new Label { Text = "Leave Requests", Font = Theme.H2, ForeColor = Theme.TextDark,
                AutoSize = true, Location = new Point(14, 8), BackColor = Color.White };
            pendingSummary.Font = LeaveSmall;
            pendingSummary.ForeColor = Theme.TextGray;
            pendingSummary.AutoSize = true;
            pendingSummary.Location = new Point(14, 48);
            pendingSummary.BackColor = Color.White;
            statusFilter.Font = LeaveBody;
            statusFilter.Items.AddRange(new object[] { "Pending", "All requests", "Approved", "Rejected" });
            statusFilter.SelectedIndex = 0;
            var refresh = new ModernButton { Text = "Refresh", Size = new Size(100, 34), Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Font = LeaveBodyBold, SurroundColor = Color.White, Location = new Point(0, 0) };
            manageCredits.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            manageCredits.Font = LeaveBodyBold;
            manageCredits.SurroundColor = Color.White;
            heading.Resize += (s, e) =>
            {
                refresh.Location = new Point(heading.ClientSize.Width - refresh.Width - 12, 22);
                manageCredits.Location = new Point(refresh.Left - manageCredits.Width - 8, 22);
                statusFilter.Location = new Point(manageCredits.Left - statusFilter.Width - 12, 24);
            };
            heading.Controls.Add(title);
            heading.Controls.Add(pendingSummary);
            heading.Controls.Add(statusFilter);
            heading.Controls.Add(refresh);
            heading.Controls.Add(manageCredits);

            var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 62, BackColor = Theme.Bg,
                FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(0, 7, 0, 0) };
            approve.SurroundColor = Theme.Bg;
            reject.SurroundColor = Theme.Bg;
            approve.Font = LeaveBodyBold;
            reject.Font = LeaveBodyBold;
            reject.Margin = new Padding(10, 0, 0, 0);
            footer.Controls.Add(approve);
            footer.Controls.Add(reject);

            GridStyle.Apply(requestsGrid);
            requestsGrid.DefaultCellStyle.Font = LeaveBody;
            requestsGrid.ColumnHeadersDefaultCellStyle.Font = LeaveBodyBold;
            requestsGrid.RowTemplate.Height = 52;
            requestsGrid.ColumnHeadersHeight = 52;
            requestsGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            requestsGrid.MultiSelect = false;
            requestsGrid.SelectionChanged += (s, e) => UpdateActionState();
            statusFilter.SelectedIndexChanged += (s, e) => RefreshRequests();
            refresh.Click += (s, e) => RefreshRequests();
            manageCredits.Click += (s, e) =>
            {
                using var form = new LeaveCreditsForm(reviewer);
                form.ShowDialog(FindForm());
                RefreshRequests();
            };
            approve.Click += (s, e) => ReviewSelected(true);
            reject.Click += (s, e) => ReviewSelected(false);

            var tableCard = new RoundedPanel
            {
                Dock = DockStyle.Fill, BackColor = Color.White, SurroundColor = Theme.Bg,
                BorderColor = Theme.CardBorder, CornerRadius = 12, Shadow = false,
                Padding = new Padding(2)
            };
            tableCard.Controls.Add(requestsGrid);
            Controls.Add(tableCard);
            Controls.Add(footer);
            Controls.Add(heading);
        }

        public void RefreshRequests()
        {
            try
            {
                var all = LeaveService.ListForRange(new DateTime(2000, 1, 1), new DateTime(2100, 12, 31));
                int pendingCount = all.Count(item => item.Status == "Pending");
                pendingSummary.Text = $"{pendingCount} request(s) awaiting review  ·  {all.Count} total";
                string selectedStatus = statusFilter.SelectedItem?.ToString() ?? "Pending";
                var visible = all.Where(item => selectedStatus == "All requests" || item.Status == selectedStatus)
                    .OrderBy(item => item.Status == "Pending" ? 0 : 1)
                    .ThenByDescending(item => item.StartDate).ToList();
                var table = new DataTable();
                table.Columns.Add("RequestID", typeof(int));
                table.Columns.Add("Employee");
                table.Columns.Add("Start Date");
                table.Columns.Add("End Date");
                table.Columns.Add("Workdays", typeof(decimal));
                table.Columns.Add("Reason");
                table.Columns.Add("Status");
                table.Columns.Add("Paid", typeof(bool));
                foreach (var request in visible)
                    table.Rows.Add(request.LeaveRequestId, request.EmployeeName,
                        request.StartDate.ToString("MMM d, yyyy"), request.EndDate.ToString("MMM d, yyyy"),
                        LeaveService.GetRequestedWorkdays(request.StartDate, request.EndDate),
                        request.Reason, request.Status, request.Paid);
                requestsGrid.DataSource = table;
                if (requestsGrid.Columns["RequestID"] is DataGridViewColumn idColumn) idColumn.Visible = false;
                UpdateActionState();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not load leave requests: " + ex.Message, "Leave Requests",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void UpdateActionState()
        {
            bool selectedPending = requestsGrid.CurrentRow?.Cells["Status"].Value?.ToString() == "Pending";
            approve.Enabled = selectedPending;
            reject.Enabled = selectedPending;
        }

        private void ReviewSelected(bool approved)
        {
            if (!approve.Enabled && !reject.Enabled)
            {
                MessageBox.Show(this, "Select a pending leave request first.", "Leave Requests",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (requestsGrid.CurrentRow?.Cells["RequestID"].Value is not int requestId) return;
            try
            {
                LeaveService.Review(requestId, approved, reviewer);
                RefreshRequests();
                afterReview?.Invoke();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not review leave request: " + ex.Message, "Leave Requests",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
