using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using MySqlConnector;
using PAYROLL.UI;

namespace PAYROLL
{
    public partial class EmployeeManagementForm : Form
    {
        private readonly string connectionString = AppConfig.ConnectionString;
        private readonly string currentUser;
        private ComboBox departmentCombo = null!;
        private DateTimePicker hireDatePicker = null!;
        private CheckBox activeCheck = null!;
        private TextBox searchBox = null!;
        private DataView employeeView = null!;
        private int? selectedEmployeeId;

        public EmployeeManagementForm(string currentUser = "Admin")
        {
            this.currentUser = string.IsNullOrWhiteSpace(currentUser) ? "Admin" : currentUser;
            InitializeComponent();
            CompanyService.EnsureDepartmentSchema();
            BuildEmployeeManagementUi();
            LoadDepartments();
            LoadEmployees();
        }

        private void BuildEmployeeManagementUi()
        {
            SuspendLayout();
            Controls.Clear();
            BackColor = Theme.Bg;
            Padding = new Padding(24);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Theme.Bg,
                Margin = Padding.Empty
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31f));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 69f));

            var formCard = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                BorderColor = Theme.CardBorder,
                CornerRadius = 12,
                Shadow = false,
                Padding = new Padding(22),
                Margin = new Padding(0, 0, 14, 0)
            };
            var formFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Color.White,
                Padding = new Padding(0, 0, 2, 8)
            };
            formCard.Controls.Add(formFlow);

            AddText(formFlow, "Employee profile", Theme.H2, Theme.TextDark, 32);
            AddText(formFlow, "Create a staff record or select a row to update an existing employee.", Theme.Small, Theme.TextGray, 42);
            AddField(formFlow, "Employee ID", txtEmployeeID);
            AddField(formFlow, "Full name", txtEmployeeName);
            AddField(formFlow, "Position", txtPosition);
            AddField(formFlow, "Hourly rate", txtBasicSalary);

            departmentCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 310,
                Height = 32,
                Font = Theme.Body,
                Margin = new Padding(0, 2, 0, 10)
            };
            AddField(formFlow, "Department", departmentCombo);

            hireDatePicker = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                ShowCheckBox = true,
                Width = 310,
                Height = 32,
                Font = Theme.Body,
                Value = DateTime.Today,
                Margin = new Padding(0, 2, 0, 10)
            };
            AddField(formFlow, "Date hired", hireDatePicker);

            activeCheck = new CheckBox
            {
                Text = "Active employee (may register an account)",
                Checked = true,
                AutoSize = true,
                Font = Theme.Body,
                ForeColor = Theme.TextDark,
                BackColor = Color.White,
                Margin = new Padding(0, 8, 0, 14)
            };
            formFlow.Controls.Add(activeCheck);

            var actions = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.White,
                Margin = Padding.Empty
            };
            StyleActionButton(btnAdd, "Add employee", Theme.Accent);
            StyleActionButton(btnUpdate, "Save changes", Theme.AccentDark);
            StyleActionButton(btnClear, "Clear", Color.FromArgb(238, 241, 245));
            btnDelete.Visible = false;
            actions.Controls.Add(btnAdd);
            actions.Controls.Add(btnUpdate);
            actions.Controls.Add(btnClear);
            formFlow.Controls.Add(actions);

            var listCard = new RoundedPanel
            {
                Dock = DockStyle.Fill, BackColor = Color.White, BorderColor = Theme.CardBorder,
                CornerRadius = 12, Shadow = false, Padding = new Padding(1)
            };
            var listLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Color.White,
                Margin = Padding.Empty
            };
            listLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            listLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
            listLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            listCard.Controls.Add(listLayout);

            var directoryHeader = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(20, 10, 20, 8) };
            var listTitle = new Label
            {
                Text = "Employee directory",
                Location = new Point(20, 9), Size = new Size(300, 24),
                Font = Theme.H2,
                ForeColor = Theme.TextDark,
                BackColor = Color.White
            };
            var listNote = new Label
            {
                Text = "Select an employee to view or update their profile.",
                Location = new Point(20, 34), Size = new Size(470, 18), Font = Theme.Small,
                ForeColor = Theme.TextGray, BackColor = Color.White, AutoEllipsis = true
            };
            directoryHeader.Controls.Add(listTitle);
            directoryHeader.Controls.Add(listNote);
            listLayout.Controls.Add(directoryHeader, 0, 0);

            searchBox = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = Theme.Body,
                PlaceholderText = "Search by employee name, ID, department, or position...",
                BackColor = Color.White,
                Location = new Point(14, 9),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            searchBox.TextChanged += (s, e) => ApplyEmployeeSearch();
            var searchHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(20, 6, 20, 8) };
            var searchShell = new RoundedPanel
            {
                Dock = DockStyle.Fill, BackColor = Color.White, BorderColor = Theme.CardBorder,
                SurroundColor = Color.White, CornerRadius = 8, Shadow = false
            };
            searchShell.Controls.Add(searchBox);
            searchShell.Resize += (s, e) => searchBox.Width = Math.Max(0, searchShell.ClientSize.Width - 28);
            searchHost.Controls.Add(searchShell);
            listLayout.Controls.Add(searchHost, 0, 1);

            dgvPayroll.Dock = DockStyle.Fill;
            dgvPayroll.ReadOnly = true;
            dgvPayroll.AutoGenerateColumns = true;
            dgvPayroll.CellClick -= dgvPayroll_CellClick;
            dgvPayroll.CellClick += EmployeeGrid_CellClick;
            dgvPayroll.CellDoubleClick -= dgvPayroll_CellClick;
            GridStyle.Apply(dgvPayroll);
            dgvPayroll.ScrollBars = ScrollBars.Vertical;
            dgvPayroll.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgvPayroll.GridColor = Color.FromArgb(220, 224, 231);
            dgvPayroll.RowTemplate.Height = 44;
            dgvPayroll.ColumnHeadersHeight = 42;
            dgvPayroll.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            dgvPayroll.Columns.Clear();
            dgvPayroll.AutoGenerateColumns = false;
            dgvPayroll.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "EmployeeName", HeaderText = "Employee", Name = "EmployeeName", FillWeight = 125 });
            dgvPayroll.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Position", HeaderText = "Position", Name = "Position", FillWeight = 75 });
            dgvPayroll.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "DepartmentName", HeaderText = "Department", Name = "DepartmentName", FillWeight = 85 });
            dgvPayroll.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "HireDate", HeaderText = "Date hired", Name = "HireDate", FillWeight = 75 });
            dgvPayroll.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "EmploymentStatus", HeaderText = "Status", Name = "EmploymentStatus", FillWeight = 65 });
            dgvPayroll.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "AccountStatus", HeaderText = "Account", Name = "AccountStatus", FillWeight = 85 });
            dgvPayroll.Columns.Add(new DataGridViewButtonColumn
            {
                HeaderText = "",
                Name = "Actions",
                Text = "⋯",
                UseColumnTextForButtonValue = true,
                FillWeight = 38,
                FlatStyle = FlatStyle.Flat,
                MinimumWidth = 42
            });
            dgvPayroll.CellPainting += PaintEmployeeStatusCell;
            dgvPayroll.CellPainting += PaintActionCell;
            dgvPayroll.CellContentClick += EmployeeGrid_ActionClick;
            dgvPayroll.DataError += (s, e) => e.ThrowException = false;
            listLayout.Controls.Add(dgvPayroll, 0, 2);

            layout.Controls.Add(formCard, 0, 0);
            layout.Controls.Add(listCard, 1, 0);
            Controls.Add(layout);
            ResumeLayout(true);

            TextBoxStyle(txtEmployeeID);
            TextBoxStyle(txtEmployeeName);
            TextBoxStyle(txtPosition);
            TextBoxStyle(txtBasicSalary);
            txtEmployeeID.ReadOnly = false;
            txtBasicSalary.ReadOnly = false;

            // Let the form fields use the available width instead of leaving a
            // large, accidental blank area in the editor card.
            formFlow.Resize += (s, e) =>
            {
                int contentWidth = Math.Max(260, formFlow.ClientSize.Width - formFlow.Padding.Horizontal - 4);
                foreach (Control control in formFlow.Controls)
                {
                    if (control is FlowLayoutPanel) continue;
                    control.Width = contentWidth;
                }
            };
        }

        private static void AddText(Control parent, string text, Font font, Color color, int height)
        {
            parent.Controls.Add(new Label
            {
                Text = text,
                Font = font,
                ForeColor = color,
                AutoSize = false,
                Width = 330,
                Height = height,
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.White,
                Margin = new Padding(0)
            });
        }

        private static void AddField(FlowLayoutPanel parent, string caption, Control input)
        {
            var group = new Panel
            {
                Width = 330,
                Height = 72,
                BackColor = Color.White,
                Margin = new Padding(0, 0, 0, 6)
            };
            group.Controls.Add(new Label
            {
                Text = caption,
                Location = new Point(0, 0),
                Size = new Size(320, 20),
                Font = Theme.SmallBold,
                ForeColor = Theme.TextGray,
                BackColor = Color.White
            });
            var shell = new RoundedPanel
            {
                Location = new Point(0, 24), Size = new Size(310, 38),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.White, BorderColor = Theme.CardBorder,
                SurroundColor = Color.White, CornerRadius = 8, Shadow = false
            };
            if (input is TextBox textBox)
            {
                textBox.BorderStyle = BorderStyle.None;
                textBox.BackColor = Color.White;
                textBox.Location = new Point(12, (shell.Height - textBox.PreferredHeight) / 2);
                textBox.Width = shell.Width - 24;
                textBox.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
                textBox.Enter += (s, e) => { shell.BorderColor = Theme.Accent; shell.Invalidate(); };
                textBox.Leave += (s, e) => { shell.BorderColor = Theme.CardBorder; shell.Invalidate(); };
            }
            else if (input is ComboBox combo)
            {
                combo.FlatStyle = FlatStyle.Flat;
                combo.BackColor = Color.White;
                combo.Location = new Point(8, 4);
                combo.Width = shell.Width - 16;
                combo.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                combo.Enter += (s, e) => { shell.BorderColor = Theme.Accent; shell.Invalidate(); };
                combo.Leave += (s, e) => { shell.BorderColor = Theme.CardBorder; shell.Invalidate(); };
            }
            else if (input is DateTimePicker picker)
            {
                picker.CalendarForeColor = Theme.TextDark;
                picker.CalendarMonthBackground = Color.White;
                picker.Location = new Point(8, 5);
                picker.Width = shell.Width - 16;
                picker.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            }
            shell.Controls.Add(input);
            group.Controls.Add(shell);
            parent.Controls.Add(group);
        }

        private static void TextBoxStyle(TextBox box)
        {
            box.Font = Theme.Body;
            box.BorderStyle = BorderStyle.None;
            box.Margin = Padding.Empty;
        }

        private static void StyleActionButton(Button button, string text, Color color)
        {
            button.Text = text;
            button.Size = new Size(132, 38);
            button.Margin = new Padding(0, 0, 8, 0);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = color == Color.FromArgb(238, 241, 245) ? 1 : 0;
            button.FlatAppearance.BorderColor = Theme.CardBorder;
            button.FlatAppearance.MouseOverBackColor = color == Color.FromArgb(238, 241, 245)
                ? Color.White : Gfx.Lighten(color, 0.08f);
            button.FlatAppearance.MouseDownBackColor = color == Color.FromArgb(238, 241, 245)
                ? Theme.AccentSoft : Theme.AccentDark;
            button.BackColor = color;
            button.ForeColor = color == Color.FromArgb(238, 241, 245) ? Theme.TextDark : Color.White;
            button.Font = Theme.SmallBold;
            void RoundButton()
            {
                using var path = Gfx.Round(new RectangleF(0, 0, Math.Max(1, button.Width - 1), Math.Max(1, button.Height - 1)), 8);
                button.Region = new Region(path);
            }
            button.Resize += (s, e) => RoundButton();
            RoundButton();
        }

        private void LoadDepartments()
        {
            var table = new DataTable();
            using var con = new MySqlConnection(connectionString);
            using var da = new MySqlDataAdapter("SELECT DepartmentID, DepartmentName FROM Departments ORDER BY DepartmentName", con);
            da.Fill(table);
            var unassigned = table.NewRow();
            unassigned["DepartmentID"] = DBNull.Value;
            unassigned["DepartmentName"] = "Unassigned";
            table.Rows.InsertAt(unassigned, 0);
            departmentCombo.DisplayMember = "DepartmentName";
            departmentCombo.ValueMember = "DepartmentID";
            departmentCombo.DataSource = table;
            departmentCombo.SelectedIndex = 0;
        }

        private void LoadEmployees()
        {
            try
            {
                using var connection = new MySqlConnection(connectionString);
                using var adapter = new MySqlDataAdapter(@"
                    SELECT e.EmployeeID, e.EmployeeName, e.Position, e.HourlyRate, e.DepartmentID,
                           COALESCE(d.DepartmentName, 'Unassigned') AS DepartmentName,
                           e.HireDate, e.IsActive,
                           CASE WHEN e.IsActive = 1 THEN 'Active' ELSE 'Inactive' END AS EmploymentStatus,
                           CASE WHEN accountInfo.EmployeeID IS NULL THEN 'No account yet'
                                WHEN accountInfo.Role = 'Admin' THEN 'Admin account'
                                ELSE 'Registered' END AS AccountStatus,
                           COALESCE(accountInfo.Role, '') AS AccountRole
                    FROM Employees e
                    LEFT JOIN Departments d ON d.DepartmentID = e.DepartmentID
                    LEFT JOIN (
                        SELECT EmployeeID, MIN(Role) AS Role
                        FROM Accounts
                        GROUP BY EmployeeID
                    ) accountInfo ON accountInfo.EmployeeID = e.EmployeeID
                    ORDER BY e.EmployeeName", connection);
                var table = new DataTable();
                adapter.Fill(table);
                table.Columns.Add("HireDateDisplay", typeof(string));
                foreach (DataRow row in table.Rows)
                {
                    row["HireDateDisplay"] = row["HireDate"] is DBNull ? "—" : Convert.ToDateTime(row["HireDate"]).ToString("MMM d, yyyy");
                    string role = row["AccountRole"]?.ToString() ?? "";
                    row["AccountStatus"] = string.IsNullOrWhiteSpace(role)
                        ? "No account yet"
                        : AccountRoles.DisplayName(role) + " account";
                }
                dgvPayroll.DataSource = null;
                employeeView = table.DefaultView;
                dgvPayroll.DataSource = employeeView;
                if (dgvPayroll.Columns["HireDate"] is DataGridViewColumn hireDateColumn)
                    hireDateColumn.DataPropertyName = "HireDateDisplay";
                ApplyEmployeeSearch();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load employees: " + ex.Message, "Database Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void FocusEmployee(int employeeId)
        {
            if (searchBox != null && searchBox.Text.Length > 0)
                searchBox.Clear();
            else
                ApplyEmployeeSearch();

            foreach (DataGridViewRow gridRow in dgvPayroll.Rows)
            {
                if (gridRow.DataBoundItem is not DataRowView row ||
                    Convert.ToInt32(row["EmployeeID"]) != employeeId)
                    continue;

                dgvPayroll.ClearSelection();
                gridRow.Selected = true;
                dgvPayroll.CurrentCell = gridRow.Cells[0];
                if (gridRow.Index >= 0 && gridRow.Index < dgvPayroll.RowCount)
                    dgvPayroll.FirstDisplayedScrollingRowIndex = gridRow.Index;
                PopulateEmployeeForm(row);
                return;
            }
        }

        private void ApplyEmployeeSearch()
        {
            if (employeeView == null) return;
            string value = searchBox.Text.Trim().Replace("'", "''").Replace("[", "[[]").Replace("%", "[%]").Replace("*", "[*]");
            employeeView.RowFilter = value.Length == 0 ? string.Empty :
                $"Convert(EmployeeID, 'System.String') LIKE '%{value}%' OR EmployeeName LIKE '%{value}%' OR " +
                $"Position LIKE '%{value}%' OR DepartmentName LIKE '%{value}%' OR EmploymentStatus LIKE '%{value}%' OR " +
                $"AccountStatus LIKE '%{value}%' OR AccountRole LIKE '%{value}%'";
        }

        private void EmployeeGrid_CellClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (dgvPayroll.Rows[e.RowIndex].DataBoundItem is not DataRowView row) return;
            if (dgvPayroll.Columns[e.ColumnIndex].Name == "Actions") return;
            PopulateEmployeeForm(row);
        }

        private void EmployeeGrid_ActionClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.ColumnIndex >= dgvPayroll.Columns.Count ||
                dgvPayroll.Columns[e.ColumnIndex].Name != "Actions") return;
            if (dgvPayroll.Rows[e.RowIndex].DataBoundItem is not DataRowView row) return;
            int employeeId = Convert.ToInt32(row["EmployeeID"]);
            string employeeName = row["EmployeeName"]?.ToString() ?? "this employee";
            bool canAssignRole = Convert.ToBoolean(row["IsActive"]) &&
                !string.IsNullOrWhiteSpace(row["AccountRole"]?.ToString());
            var menu = new ContextMenuStrip();
            menu.Items.Add("Generate payslip", null, (s, args) => GeneratePayslip(employeeId));
            var roleMenu = new ToolStripMenuItem("Assign account role") { Enabled = canAssignRole };
            string currentRole = row["AccountRole"]?.ToString() ?? "";
            foreach (var option in new[]
            {
                (Value: AccountRoles.HrCashManager, Label: "HR / Cash Manager"),
                (Value: AccountRoles.TeamLeaderSupervisor, Label: "Team Leader / Supervisor"),
                (Value: AccountRoles.Employee, Label: "Employee")
            })
            {
                var item = new ToolStripMenuItem(option.Label)
                {
                    Enabled = canAssignRole && !string.Equals(
                        AccountRoles.DisplayName(currentRole), option.Label, StringComparison.OrdinalIgnoreCase)
                };
                item.Click += (s, args) => AssignEmployeeRole(employeeId, employeeName, option.Value);
                roleMenu.DropDownItems.Add(item);
            }
            roleMenu.ToolTipText = canAssignRole
                ? "Changing an account role requires the owner passcode."
                : "Only active employees with a registered account can be assigned a role.";
            menu.Items.Add(roleMenu);
            menu.Items.Add("Delete employee", null, (s, args) => DeleteEmployee(employeeId));
            var cell = dgvPayroll.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, true);
            menu.Show(dgvPayroll, new Point(cell.Right, cell.Bottom));
        }

        private void AssignEmployeeRole(int employeeId, string employeeName, string targetRole)
        {
            string roleDisplay = AccountRoles.DisplayName(targetRole);
            try
            {
                bool passcodeJustConfigured = false;
                if (!OwnerPasscodeService.IsConfigured(connectionString))
                {
                    passcodeJustConfigured = OwnerPasscodeDialog.Configure(
                        this,
                        employeeName,
                        roleDisplay,
                        currentUser,
                        passcode => OwnerPasscodeService.Configure(connectionString, passcode, currentUser));
                    if (!passcodeJustConfigured) return;
                }
                else
                {
                    if (OwnerPasscodeService.IsLockedOut(connectionString))
                    {
                        MessageBox.Show(this, "Owner verification is temporarily locked after repeated incorrect passcodes. Please wait before trying again.",
                            "Owner verification locked", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (!OwnerPasscodeDialog.Verify(this, employeeName, roleDisplay,
                        passcode => OwnerPasscodeService.Verify(connectionString, passcode))) return;
                }

                AccountRoles.EnsureRoleColumnSupportsAssignments(connectionString);
                using var connection = new MySqlConnection(connectionString);
                connection.Open();
                using var transaction = connection.BeginTransaction();
                try
                {
                    bool isActive;
                    using (var employeeCheck = new MySqlCommand(
                        "SELECT IsActive FROM Employees WHERE EmployeeID=@ID FOR UPDATE", connection, transaction))
                    {
                        employeeCheck.Parameters.AddWithValue("@ID", employeeId);
                        var activeResult = employeeCheck.ExecuteScalar();
                        if (activeResult is null || activeResult is DBNull)
                            throw new InvalidOperationException("This employee no longer exists.");
                        isActive = Convert.ToBoolean(activeResult);
                    }
                    if (!isActive)
                        throw new InvalidOperationException("Inactive employees cannot be assigned a management role.");

                    var accountRoles = new List<string>();
                    using (var accountQuery = new MySqlCommand(
                        "SELECT Role FROM Accounts WHERE EmployeeID=@ID FOR UPDATE", connection, transaction))
                    {
                        accountQuery.Parameters.AddWithValue("@ID", employeeId);
                        using var reader = accountQuery.ExecuteReader();
                        while (reader.Read()) accountRoles.Add(reader["Role"]?.ToString() ?? "");
                    }
                    if (accountRoles.Count != 1)
                        throw new InvalidOperationException(accountRoles.Count == 0
                            ? "This employee must register an account before an account role can be assigned."
                            : "More than one account is linked to this employee. Resolve the duplicate accounts before assigning a role.");
                    string previousRole = accountRoles[0];
                    if (string.Equals(AccountRoles.DisplayName(previousRole), roleDisplay, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException($"This account already has the {roleDisplay} role.");

                    if (AccountRoles.IsHrCashManager(previousRole) && !AccountRoles.IsHrCashManager(targetRole))
                    {
                        using var managers = new MySqlCommand(@"
                            SELECT COUNT(*) FROM Accounts
                            WHERE EmployeeID<>@ID
                              AND Role IN ('Admin','HR','HR/Cash Manager','Cash Management','Cash Manager')", connection, transaction);
                        managers.Parameters.AddWithValue("@ID", employeeId);
                        if (Convert.ToInt32(managers.ExecuteScalar()) == 0)
                            throw new InvalidOperationException("At least one HR / Cash Manager account must remain in the system.");
                    }

                    using (var update = new MySqlCommand(
                        "UPDATE Accounts SET Role=@Role WHERE EmployeeID=@ID", connection, transaction))
                    {
                        update.Parameters.AddWithValue("@Role", targetRole);
                        update.Parameters.AddWithValue("@ID", employeeId);
                        if (update.ExecuteNonQuery() != 1)
                            throw new InvalidOperationException("The employee account could not be updated.");
                    }

                    OwnerPasscodeService.AddRoleAudit(connection, transaction, employeeId, previousRole, targetRole, currentUser);
                    transaction.Commit();
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }

                MessageBox.Show(this, $"{employeeName} is now assigned as {roleDisplay}.", "Role updated",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                LoadEmployees();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not update this account role: " + ex.Message, "Role assignment",
                    MessageBoxButtons.OK, ex is MySqlException ? MessageBoxIcon.Error : MessageBoxIcon.Warning);
            }
        }

        private static void PaintActionCell(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (sender is not DataGridView grid || e.RowIndex < 0 || e.ColumnIndex < 0 ||
                grid.Columns[e.ColumnIndex].Name != "Actions") return;

            e.Paint(e.CellBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground |
                DataGridViewPaintParts.ContentBackground);

            var button = new Rectangle(
                e.CellBounds.X + (e.CellBounds.Width - 30) / 2,
                e.CellBounds.Y + (e.CellBounds.Height - 26) / 2,
                30, 26);
            using var path = Gfx.Round(button, 5);
            using var fill = new SolidBrush(Color.FromArgb(248, 250, 252));
            using var border = new Pen(Color.FromArgb(214, 219, 227));
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(border, path);
            using (var rowLine = new Pen(Color.FromArgb(220, 224, 231)))
                e.Graphics.DrawLine(rowLine, e.CellBounds.Left, e.CellBounds.Bottom - 1,
                    e.CellBounds.Right - 1, e.CellBounds.Bottom - 1);
            TextRenderer.DrawText(e.Graphics, "•••", Theme.SmallBold, button, Theme.TextGray,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            e.Handled = true;
        }

        private static void PaintEmployeeStatusCell(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (sender is not DataGridView grid || e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string column = grid.Columns[e.ColumnIndex].Name;
            if (column != "EmploymentStatus") return;

            e.Paint(e.CellBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground |
                DataGridViewPaintParts.ContentBackground);
            string text = e.FormattedValue?.ToString() ?? string.Empty;
            if (text.Length > 0)
            {
                var (background, foreground) = GridStyle.BadgeColors(text);
                var size = TextRenderer.MeasureText(text, Theme.SmallBold);
                var badge = new Rectangle(e.CellBounds.X + 10,
                    e.CellBounds.Y + (e.CellBounds.Height - 20) / 2,
                    Math.Max(size.Width + 18, 46), 20);
                using var path = Gfx.Round(badge, 9);
                using var fill = new SolidBrush(background);
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.FillPath(fill, path);
                TextRenderer.DrawText(e.Graphics, text, Theme.SmallBold, badge, foreground,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
            using var rowLine = new Pen(Color.FromArgb(220, 224, 231));
            e.Graphics.DrawLine(rowLine, e.CellBounds.Left, e.CellBounds.Bottom - 1,
                e.CellBounds.Right - 1, e.CellBounds.Bottom - 1);
            e.Handled = true;
        }

        private void PopulateEmployeeForm(DataRowView row)
        {
            selectedEmployeeId = Convert.ToInt32(row["EmployeeID"]);
            txtEmployeeID.Text = row["EmployeeID"].ToString();
            txtEmployeeName.Text = row["EmployeeName"].ToString();
            txtPosition.Text = row["Position"].ToString();
            txtBasicSalary.Text = row["HourlyRate"].ToString();
            hireDatePicker.Value = row["HireDate"] is DBNull ? DateTime.Today : Convert.ToDateTime(row["HireDate"]);
            hireDatePicker.Checked = row["HireDate"] is not DBNull;
            activeCheck.Checked = Convert.ToBoolean(row["IsActive"]);
            if (row["DepartmentID"] is DBNull)
                departmentCombo.SelectedIndex = 0;
            else
                departmentCombo.SelectedValue = row["DepartmentID"];
            btnAdd.Enabled = false;
            btnUpdate.Enabled = true;
        }

        private void btnAdd_Click(object? sender, EventArgs e)
        {
            if (!TryGetEmployeeProfile(out int employeeId, out string employeeName, out string position, out decimal hourlyRate))
            {
                MessageBox.Show("Enter a numeric employee ID, employee name, position, and positive hourly rate.",
                    "Check employee information", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                using var connection = new MySqlConnection(connectionString);
                using var command = new MySqlCommand(@"
                    INSERT INTO Employees
                    (EmployeeID, EmployeeName, Position, DepartmentID, HireDate, IsActive, HourlyRate,
                     BasicSalary, HoursWorked, OvertimeHours, Deductions, OvertimePay, GrossPay, NetPay)
                    VALUES (@ID, @Name, @Position, @Department, @HireDate, @IsActive, @Rate, 0, 0, 0, 0, 0, 0, 0)", connection);
                AddEmployeeParameters(command, employeeId, employeeName, position, hourlyRate);
                connection.Open();
                command.ExecuteNonQuery();
                LoadEmployees();
                ClearFields();
            }
            catch (MySqlException ex)
            {
                MessageBox.Show(ex.Number == 1062 ? "That Employee ID already exists." : "Could not add employee: " + ex.Message,
                    "Employee", MessageBoxButtons.OK, ex.Number == 1062 ? MessageBoxIcon.Warning : MessageBoxIcon.Error);
            }
        }

        private void btnUpdate_Click(object? sender, EventArgs e)
        {
            if (!selectedEmployeeId.HasValue)
            {
                MessageBox.Show("Select an employee from the list first.", "No employee selected",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!TryGetEmployeeProfile(out int employeeId, out string employeeName, out string position, out decimal hourlyRate) || employeeId != selectedEmployeeId.Value)
            {
                MessageBox.Show("Employee ID cannot be changed. Enter a name, position, and positive hourly rate.",
                    "Check employee information", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                using var connection = new MySqlConnection(connectionString);
                using var command = new MySqlCommand(@"
                    UPDATE Employees SET EmployeeName=@Name, Position=@Position, DepartmentID=@Department,
                        HireDate=@HireDate, IsActive=@IsActive, HourlyRate=@Rate
                    WHERE EmployeeID=@ID", connection);
                AddEmployeeParameters(command, employeeId, employeeName, position, hourlyRate);
                connection.Open();
                command.ExecuteNonQuery();
                LoadEmployees();
                ClearFields();
            }
            catch (MySqlException ex)
            {
                MessageBox.Show("Could not update employee: " + ex.Message, "Database Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void AddEmployeeParameters(MySqlCommand command, int employeeId, string employeeName, string position, decimal hourlyRate)
        {
            command.Parameters.AddWithValue("@ID", employeeId);
            command.Parameters.AddWithValue("@Name", employeeName);
            command.Parameters.AddWithValue("@Position", position);
            command.Parameters.AddWithValue("@Department", departmentCombo.SelectedValue is int departmentId ? departmentId : DBNull.Value);
            command.Parameters.AddWithValue("@HireDate", hireDatePicker.Checked ? hireDatePicker.Value.Date : DBNull.Value);
            command.Parameters.AddWithValue("@IsActive", activeCheck.Checked);
            command.Parameters.AddWithValue("@Rate", hourlyRate);
        }

        private bool TryGetEmployeeProfile(out int employeeId, out string employeeName, out string position, out decimal hourlyRate)
        {
            hourlyRate = 0m;
            employeeName = txtEmployeeName.Text.Trim();
            position = txtPosition.Text.Trim();
            return int.TryParse(txtEmployeeID.Text, out employeeId) && employeeName.Length > 0 && position.Length > 0 &&
                decimal.TryParse(txtBasicSalary.Text, out hourlyRate) && hourlyRate > 0;
        }

        private void GeneratePayslip(int employeeId)
        {
            using var form = new PayslipForm(employeeId);
            if (form.ShowDialog(this) == DialogResult.OK) LoadEmployees();
        }

        private void DeleteEmployee(int employeeId)
        {
            var confirm = MessageBox.Show(
                "Delete this employee? Their account, payslips, tickets, attendance, and leave records will also be permanently deleted.",
                "Confirm employee deletion", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes) return;
            try
            {
                using var connection = new MySqlConnection(connectionString);
                connection.Open();
                using var transaction = connection.BeginTransaction();
                try
                {
                    foreach (string table in new[] { "Attendance", "LeaveRequests", "EmployeeLeaveBalances", "SalaryTickets", "Payslips", "Accounts" })
                    {
                        try
                        {
                            using var deleteChild = new MySqlCommand($"DELETE FROM {table} WHERE EmployeeID=@ID", connection, transaction);
                            deleteChild.Parameters.AddWithValue("@ID", employeeId);
                            deleteChild.ExecuteNonQuery();
                        }
                        catch (MySqlException ex) when (ex.Number == 1146) { }
                    }
                    using (var deleteEmployee = new MySqlCommand("DELETE FROM Employees WHERE EmployeeID=@ID", connection, transaction))
                    {
                        deleteEmployee.Parameters.AddWithValue("@ID", employeeId);
                        deleteEmployee.ExecuteNonQuery();
                    }
                    transaction.Commit();
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
                if (selectedEmployeeId == employeeId) ClearFields();
                LoadEmployees();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not delete employee: " + ex.Message, "Database Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnClear_Click(object? sender, EventArgs e) => ClearFields();

        private void ClearFields()
        {
            selectedEmployeeId = null;
            txtEmployeeID.Clear();
            txtEmployeeName.Clear();
            txtPosition.Clear();
            txtBasicSalary.Text = GetDefaultHourlyRate().ToString("0.00");
            hireDatePicker.Value = DateTime.Today;
            hireDatePicker.Checked = true;
            activeCheck.Checked = true;
            if (departmentCombo.Items.Count > 0) departmentCombo.SelectedIndex = 0;
            btnAdd.Enabled = true;
            btnUpdate.Enabled = false;
            txtEmployeeID.Focus();
        }

        private static decimal GetDefaultHourlyRate()
        {
            try { return CompanyService.GetPayrollDefaults().DefaultHourlyRate; }
            catch { return PayrollDefaults.DefaultHourlyRate; }
        }

        // Legacy designer event hooks are retained for compatibility with the generated form.
        private void dgvPayroll_CellClick(object? sender, DataGridViewCellEventArgs e) => EmployeeGrid_CellClick(sender, e);
        private void btnDelete_Click(object? sender, EventArgs e)
        {
            if (selectedEmployeeId.HasValue) DeleteEmployee(selectedEmployeeId.Value);
        }
        private void btnCalculate_Click(object? sender, EventArgs e) { }
        private void EmployeePayrollInput_TextChanged(object? sender, EventArgs e) { }
    }
}
