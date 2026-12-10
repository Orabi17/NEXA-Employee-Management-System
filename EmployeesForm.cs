
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Configuration;
using Microsoft.Data.SqlClient;
using System.Globalization;
using System.Net.Mail;

namespace NEXA
{
    public partial class EmployeesForm : Form
    {
        private ContextMenuStrip profileMenu;
        private int selectedEmployeeID = -1;

        public EmployeesForm()
        {
            InitializeComponent();
            Database.EnsureSchema();

            lblSara.Text = Session.DisplayName;
            lblAdmin.Text = Session.Role;

            // Phone restrictions
            textBox2.MaxLength = 11;
            textBox2.KeyPress += textBox2_KeyPress;
            textBox2.TextChanged += textBox2_TextChanged;

            // Salary restriction
            textBox5.KeyPress += textBox5_KeyPress;

            LoadDepartmentsIntoComboBox();

            AddEmployeeColumn();
            LoadEmployeesToGrid();
            CreateProfileMenu();

            picprofile.Click += ShowProfileMenu;
            lblSara.Click += ShowProfileMenu;

            this.Resize += EmployeesForm_Resize;
            ResponsiveLayout();

            // Employee buttons
            button1.Click += (sender, e) => AddEmployee();
            button2.Click += (sender, e) => ClearAndRefresh();
            button3.Click += (sender, e) => SearchEmployees();

            btnUpdateEmployee.Click += (sender, e) => UpdateEmployee();
            btnDeleteEmployee.Click += (sender, e) => DeleteEmployee();

            dataGridView1.CellClick += dataGridView1_CellClick;

            btnDashboard.Click += (sender, e) => NavigateTo(new MainForm());
            picdashboard.Click += (sender, e) => NavigateTo(new MainForm());

            btnEmployees.Click += (sender, e) => NavigateTo(new EmployeesForm());
            picemployees.Click += (sender, e) => NavigateTo(new EmployeesForm());

            btndepartments.Click += (sender, e) => NavigateTo(new DepartmentsForm());
            picdepartments.Click += (sender, e) => NavigateTo(new DepartmentsForm());

            btnsearch.Click += (sender, e) => NavigateTo(new formSearchFilter());
            picsearch.Click += (sender, e) => NavigateTo(new formSearchFilter());

            piclogout.Click += (sender, e) => PageNavigation.Logout();
        }

        public bool LogoutRequested { get; private set; }

        // =========================================
        // CONNECTION STRING
        // =========================================

        private string GetConnectionString()
        {
            return Database.ConnectionString;
        }

        // =========================================
        // LOAD DEPARTMENTS
        // =========================================

        private void LoadDepartmentsIntoComboBox()
        {
            try
            {
                string cs = GetConnectionString();

                using (SqlConnection connection = new SqlConnection(cs))
                {
                    connection.Open();

                    string query = @"
                        SELECT DepartmentID, DepartmentName
                        FROM Departments
                        ORDER BY DepartmentName";

                    using (SqlDataAdapter adapter =
                        new SqlDataAdapter(query, connection))
                    {
                        DataTable departments = new DataTable();
                        adapter.Fill(departments);

                        comboBoxDepartment.DataSource = departments;
                        comboBoxDepartment.DisplayMember = "DepartmentName";
                        comboBoxDepartment.ValueMember = "DepartmentID";
                        comboBoxDepartment.SelectedIndex = -1;

                        comboBoxDepartment.DropDownStyle =
                            ComboBoxStyle.DropDownList;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Error loading departments: " + ex.Message,
                    "Database Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        // =========================================
        // EMPLOYEE VALIDATION
        // =========================================

        private bool ValidateEmployeeInput(
            out string firstName,
            out string lastName,
            out string email,
            out string phone,
            out decimal salary,
            out int departmentID)
        {
            firstName = "";
            lastName = "";
            email = textBox3.Text.Trim();
            phone = textBox2.Text.Trim();
            salary = 0;
            departmentID = -1;

            string fullName = textBox1.Text.Trim();

            // 1. Employee Name
            if (string.IsNullOrWhiteSpace(fullName) ||
                !Regex.IsMatch(
                    fullName,
                    @"^[A-Za-z\u0621-\u064A\u066E-\u06D3\u06FA-\u06FC ]+$"))
            {
                ShowValidationError(
                    "Name must contain Arabic or English letters and spaces only.",
                    textBox1
                );
                return false;
            }

            string[] nameParts = fullName.Split(
                new char[] { ' ' },
                StringSplitOptions.RemoveEmptyEntries
            );

            if (nameParts.Length == 0)
            {
                ShowValidationError(
                    "Please enter a valid employee name.",
                    textBox1
                );
                return false;
            }

            firstName = nameParts[0];

            lastName = nameParts.Length > 1
                ? string.Join(" ", nameParts.Skip(1))
                : "";

            // 2. Phone
            if (!Regex.IsMatch(phone, @"^01[0125][0-9]{8}$"))
            {
                ShowValidationError(
                    "Phone must contain exactly 11 digits and start with 010, 011, 012, or 015.",
                    textBox2
                );
                return false;
            }

            // 3. Email
            if (!IsValidEmail(email))
            {
                ShowValidationError(
                    "Please enter a valid email address.\nExample: name@gmail.com",
                    textBox3
                );
                return false;
            }

            // 4. Salary
            string salaryText = textBox5.Text.Trim();

            if (string.IsNullOrWhiteSpace(salaryText))
            {
                ShowValidationError(
                    "Salary must be a valid positive number.",
                    textBox5
                );
                return false;
            }

            string normalizedSalary = salaryText.Replace(',', '.');

            if (!decimal.TryParse(
                normalizedSalary,
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out salary) ||
                salary <= 0)
            {
                ShowValidationError(
                    "Salary must be a valid positive number.",
                    textBox5
                );
                return false;
            }

            // 5. Department selection
            if (comboBoxDepartment.SelectedIndex == -1 ||
                comboBoxDepartment.SelectedValue == null ||
                !int.TryParse(
                    comboBoxDepartment.SelectedValue.ToString(),
                    out departmentID))
            {
                ShowValidationError(
                    "Please select a valid department.",
                    comboBoxDepartment
                );
                return false;
            }

            if (!DepartmentExists(departmentID))
            {
                LoadDepartmentsIntoComboBox();

                ShowValidationError(
                    "The selected department does not exist. Please select another department.",
                    comboBoxDepartment
                );
                return false;
            }

            return true;
        }

        // =========================================
        // EMAIL VALIDATION
        // =========================================

        private bool IsValidEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return false;

            // Require a valid-looking address and a domain extension
            string pattern =
                @"^[A-Za-z0-9.!#$%&'*+/=?^_`{|}~-]+@" +
                @"[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?" +
                @"(?:\.[A-Za-z]{2,})+$";

            if (!Regex.IsMatch(email, pattern))
                return false;

            try
            {
                MailAddress address = new MailAddress(email);

                return address.Address.Equals(
                    email,
                    StringComparison.OrdinalIgnoreCase
                );
            }
            catch
            {
                return false;
            }
        }

        // =========================================
        // CHECK DEPARTMENT EXISTS
        // =========================================

        private bool DepartmentExists(int departmentID)
        {
            try
            {
                string cs = GetConnectionString();

                using (SqlConnection connection =
                    new SqlConnection(cs))
                {
                    connection.Open();

                    string query = @"
                        SELECT COUNT(*)
                        FROM Departments
                        WHERE DepartmentID = @DepartmentID";

                    using (SqlCommand command =
                        new SqlCommand(query, connection))
                    {
                        command.Parameters.Add(
                            "@DepartmentID",
                            SqlDbType.Int
                        ).Value = departmentID;

                        return Convert.ToInt32(
                            command.ExecuteScalar()
                        ) > 0;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Could not verify the selected department.\n\n" +
                    ex.Message,
                    "Database Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );

                return false;
            }
        }

        // =========================================
        // VALIDATION ERROR MESSAGE
        // =========================================

        private void ShowValidationError(
            string message,
            Control control)
        {
            MessageBox.Show(
                message,
                "Invalid Input",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );

            control.Focus();

            if (control is TextBox)
            {
                ((TextBox)control).SelectAll();
            }
            else if (control is ComboBox)
            {
                ((ComboBox)control).DroppedDown = true;
            }
        }

        // =========================================
        // NAVIGATION
        // =========================================

        private void NavigateTo(Form next)
        {
            bool logout = PageNavigation.Open(this, next);

            if (logout)
                PageNavigation.Logout();
        }

        private void MainForm_Load(object sender, EventArgs e)
        {
        }

        private void btnReports_Click(object sender, EventArgs e)
        {
            NavigateTo(new ReportsForm());
        }

        private void picreports_Click(object sender, EventArgs e)
        {
            NavigateTo(new ReportsForm());
        }

        private void btnlogout_Click(object sender, EventArgs e)
        {
            PageNavigation.Logout();
        }

        // =========================================
        // EMPTY EVENT HANDLERS
        // =========================================

        private void pnlheader_Paint(object sender, PaintEventArgs e)
        {
        }

        private void lblAdmin_Click(object sender, EventArgs e)
        {
            ShowProfileMenu(sender, e);
        }

        private void lblheader_Click(object sender, EventArgs e)
        {
        }

        private void picHome_Click(object sender, EventArgs e)
        {
        }

        private void panel2_Paint(object sender, PaintEventArgs e)
        {
        }

        private void panel4_Paint(object sender, PaintEventArgs e)
        {
        }

        private void label3_Click(object sender, EventArgs e)
        {
        }

        private void textBox3_TextChanged(object sender, EventArgs e)
        {
        }

        private void textBox1_TextChanged(object sender, EventArgs e)
        {
        }

        private void dataGridView1_CellContentClick(
            object sender,
            DataGridViewCellEventArgs e)
        {
        }

        private void textBox4_TextChanged(object sender, EventArgs e)
        {
        }

        private void label2_Click(object sender, EventArgs e)
        {
        }

        private void textBox2_TextChanged(object sender, EventArgs e)
        {
            // MaxLength also restricts pasted text.
            // This is an additional safety check.
            if (textBox2.Text.Length > 11)
            {
                int cursorPosition = textBox2.SelectionStart;

                textBox2.Text = textBox2.Text.Substring(0, 11);

                textBox2.SelectionStart =
                    Math.Min(cursorPosition, textBox2.Text.Length);
            }
        }

        // =========================================
        // EMPLOYEE GRID
        // =========================================

        // Grid columns are bound to the DataTable columns by name.
        private void AddEmployeeColumn()
        {
            dataGridView1.AutoGenerateColumns = false;

            if (!dataGridView1.Columns.Contains("Phone"))
            {
                dataGridView1.Columns.Add("Phone", "Phone");
            }

            colID.DataPropertyName = "EmployeeID";
            Column1.DataPropertyName = "FullName";
            Column2.DataPropertyName = "DepartmentName";
            Column3.DataPropertyName = "Email";
            Column4.DataPropertyName = "Salary";
            Column4.DefaultCellStyle.Format = "N2";
            dataGridView1.Columns["Phone"].DataPropertyName = "Phone";

            dataGridView1.SelectionMode =
                DataGridViewSelectionMode.FullRowSelect;
            dataGridView1.MultiSelect = false;
            dataGridView1.ReadOnly = true;
            dataGridView1.AllowUserToAddRows = false;
        }

        // =========================================
        // SELECT EMPLOYEE FROM GRID
        // =========================================

        private void dataGridView1_CellClick(
            object sender,
            DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
                return;

            DataRowView view =
                dataGridView1.Rows[e.RowIndex].DataBoundItem as DataRowView;

            if (view == null)
                return;

            selectedEmployeeID = Convert.ToInt32(view["EmployeeID"]);

            textBox1.Text = view["FullName"].ToString();
            textBox3.Text = view["Email"].ToString();
            textBox2.Text = view["Phone"].ToString();

            textBox5.Text = view["Salary"] == DBNull.Value
                ? ""
                : Convert.ToDecimal(view["Salary"])
                    .ToString("0.##", CultureInfo.InvariantCulture);

            if (view["DepartmentID"] != DBNull.Value)
                comboBoxDepartment.SelectedValue =
                    Convert.ToInt32(view["DepartmentID"]);
            else
                comboBoxDepartment.SelectedIndex = -1;
        }

        // =========================================
        // CHECK DUPLICATE EMAIL (ExecuteScalar)
        // =========================================

        private bool EmailExists(string email, int excludeEmployeeID)
        {
            const string query = @"
                SELECT COUNT(*)
                FROM Employees
                WHERE Email = @Email
                  AND EmployeeID <> @EmployeeID";

            using (SqlConnection connection =
                new SqlConnection(GetConnectionString()))
            using (SqlCommand command =
                new SqlCommand(query, connection))
            {
                command.Parameters.Add("@Email", SqlDbType.NVarChar, 100).Value = email;
                command.Parameters.Add("@EmployeeID", SqlDbType.Int).Value = excludeEmployeeID;

                connection.Open();

                return Convert.ToInt32(command.ExecuteScalar()) > 0;
            }
        }

        private void AddEmployeeParameters(
            SqlCommand command,
            string firstName,
            string lastName,
            string email,
            string phone,
            decimal salary,
            int departmentID)
        {
            command.Parameters.Add("@FirstName", SqlDbType.NVarChar, 50).Value = firstName;
            command.Parameters.Add("@LastName", SqlDbType.NVarChar, 50).Value = lastName;
            command.Parameters.Add("@Email", SqlDbType.NVarChar, 100).Value = email;
            command.Parameters.Add("@Phone", SqlDbType.NVarChar, 20).Value = phone;

            SqlParameter salaryParameter =
                command.Parameters.Add("@Salary", SqlDbType.Decimal);
            salaryParameter.Precision = 18;
            salaryParameter.Scale = 2;
            salaryParameter.Value = salary;

            command.Parameters.Add("@DepartmentID", SqlDbType.Int).Value = departmentID;
        }

        private void ShowSqlError(SqlException ex, string title)
        {
            string message;

            if (Database.IsDuplicateError(ex))
                message = "This email is already used by another employee.";
            else if (Database.IsForeignKeyError(ex))
                message = "The selected department does not exist.";
            else
                message = "Database error:\n" + ex.Message;

            MessageBox.Show(message, title,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        // =========================================
        // ADD EMPLOYEE  (Transaction: INSERT + AuditLog)
        // =========================================

        private void AddEmployee()
        {
            string firstName;
            string lastName;
            string email;
            string phone;
            decimal salary;
            int departmentID;

            if (!ValidateEmployeeInput(
                out firstName,
                out lastName,
                out email,
                out phone,
                out salary,
                out departmentID))
            {
                return;
            }

            try
            {
                if (EmailExists(email, -1))
                {
                    ShowValidationError(
                        "This email is already used by another employee.",
                        textBox3);
                    return;
                }

                using (SqlConnection connection =
                    new SqlConnection(GetConnectionString()))
                {
                    connection.Open();

                    using (SqlTransaction transaction =
                        connection.BeginTransaction())
                    {
                        try
                        {
                            const string insertSql = @"
                                INSERT INTO Employees
                                    (FirstName, LastName, Email, Phone, Salary, DepartmentID)
                                VALUES
                                    (@FirstName, @LastName, @Email, @Phone, @Salary, @DepartmentID);

                                SELECT CAST(SCOPE_IDENTITY() AS INT);";

                            int newID;

                            // Command 1: insert the employee
                            using (SqlCommand command =
                                new SqlCommand(insertSql, connection, transaction))
                            {
                                AddEmployeeParameters(command, firstName, lastName,
                                    email, phone, salary, departmentID);

                                newID = Convert.ToInt32(command.ExecuteScalar());
                            }

                            // Command 2: write the audit log row
                            Database.WriteAuditLog(connection, transaction, "INSERT",
                                "Added employee #" + newID + " (" + (firstName + " " + lastName).Trim() + ")");

                            transaction.Commit();

                            // Push the committed change to connected department terminals
                            NetworkServerForm.NotifyClients("New employee #" + newID + " " +
                                (firstName + " " + lastName).Trim() + " was added.");
                        }
                        catch
                        {
                            transaction.Rollback();
                            throw;
                        }
                    }
                }

                ClearEmployeeFields();
                LoadEmployeesToGrid();

                MessageBox.Show(
                    "Employee saved to database successfully!",
                    "Success",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
            }
            catch (SqlException ex)
            {
                ShowSqlError(ex, "Save Failed");
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Error saving employee: " + ex.Message,
                    "Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        // =========================================
        // UPDATE EMPLOYEE  (Transaction: UPDATE + AuditLog)
        // =========================================

        private void UpdateEmployee()
        {
            if (selectedEmployeeID == -1)
            {
                MessageBox.Show(
                    "Please select an employee from the table first.",
                    "Select Employee",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
                return;
            }

            string firstName;
            string lastName;
            string email;
            string phone;
            decimal salary;
            int departmentID;

            if (!ValidateEmployeeInput(
                out firstName,
                out lastName,
                out email,
                out phone,
                out salary,
                out departmentID))
            {
                return;
            }

            DialogResult result = MessageBox.Show(
                "Are you sure you want to update this employee?",
                "Confirm Update",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (result != DialogResult.Yes)
                return;

            try
            {
                if (EmailExists(email, selectedEmployeeID))
                {
                    ShowValidationError(
                        "This email is already used by another employee.",
                        textBox3);
                    return;
                }

                using (SqlConnection connection =
                    new SqlConnection(GetConnectionString()))
                {
                    connection.Open();

                    using (SqlTransaction transaction =
                        connection.BeginTransaction())
                    {
                        try
                        {
                            const string updateSql = @"
                                UPDATE Employees
                                SET FirstName = @FirstName,
                                    LastName = @LastName,
                                    Email = @Email,
                                    Phone = @Phone,
                                    Salary = @Salary,
                                    DepartmentID = @DepartmentID
                                WHERE EmployeeID = @EmployeeID;";

                            int affectedRows;

                            // Command 1: update the employee
                            using (SqlCommand command =
                                new SqlCommand(updateSql, connection, transaction))
                            {
                                AddEmployeeParameters(command, firstName, lastName,
                                    email, phone, salary, departmentID);

                                command.Parameters.Add("@EmployeeID", SqlDbType.Int)
                                    .Value = selectedEmployeeID;

                                affectedRows = command.ExecuteNonQuery();
                            }

                            if (affectedRows == 0)
                            {
                                transaction.Rollback();

                                MessageBox.Show(
                                    "Employee was not found.",
                                    "Update Failed",
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Warning
                                );
                                return;
                            }

                            // Command 2: write the audit log row
                            Database.WriteAuditLog(connection, transaction, "UPDATE",
                                "Updated employee #" + selectedEmployeeID);

                            transaction.Commit();

                            NetworkServerForm.NotifyClients("Employee #" + selectedEmployeeID + " " +
                                (firstName + " " + lastName).Trim() + " was updated.");
                        }
                        catch
                        {
                            transaction.Rollback();
                            throw;
                        }
                    }
                }

                ClearEmployeeFields();
                LoadEmployeesToGrid();

                MessageBox.Show(
                    "Employee updated successfully!",
                    "Success",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
            }
            catch (SqlException ex)
            {
                ShowSqlError(ex, "Update Failed");
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Error updating employee: " + ex.Message,
                    "Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        // =========================================
        // DELETE EMPLOYEE  (Transaction: DELETE + AuditLog)
        // =========================================

        private void DeleteEmployee()
        {
            if (selectedEmployeeID == -1)
            {
                MessageBox.Show(
                    "Please select an employee from the table first.",
                    "Select Employee",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
                return;
            }

            DialogResult result = MessageBox.Show(
                "Are you sure you want to delete this employee?",
                "Confirm Delete",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning
            );

            if (result != DialogResult.Yes)
                return;

            try
            {
                using (SqlConnection connection =
                    new SqlConnection(GetConnectionString()))
                {
                    connection.Open();

                    using (SqlTransaction transaction =
                        connection.BeginTransaction())
                    {
                        try
                        {
                            int affectedRows;

                            // Command 1: delete the employee
                            using (SqlCommand command = new SqlCommand(
                                "DELETE FROM Employees WHERE EmployeeID = @EmployeeID;",
                                connection,
                                transaction))
                            {
                                command.Parameters.Add("@EmployeeID", SqlDbType.Int)
                                    .Value = selectedEmployeeID;

                                affectedRows = command.ExecuteNonQuery();
                            }

                            if (affectedRows == 0)
                            {
                                transaction.Rollback();

                                MessageBox.Show(
                                    "Employee was not found.",
                                    "Delete Failed",
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Warning
                                );
                                return;
                            }

                            // Command 2: write the audit log row
                            Database.WriteAuditLog(connection, transaction, "DELETE",
                                "Deleted employee #" + selectedEmployeeID);

                            transaction.Commit();

                            NetworkServerForm.NotifyClients("Employee #" + selectedEmployeeID + " was removed from NEXA.");
                        }
                        catch
                        {
                            transaction.Rollback();
                            throw;
                        }
                    }
                }

                ClearEmployeeFields();
                LoadEmployeesToGrid();

                MessageBox.Show(
                    "Employee deleted successfully!",
                    "Success",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
            }
            catch (SqlException ex)
            {
                ShowSqlError(ex, "Delete Failed");
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Error deleting employee: " + ex.Message,
                    "Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        // =========================================
        // CLEAR FIELDS
        // =========================================

        // Clears the input boxes only.
        private void ClearEmployeeFields()
        {
            selectedEmployeeID = -1;

            textBox1.Clear();
            textBox2.Clear();
            textBox3.Clear();
            textBox5.Clear();
            textBox6.Clear();

            comboBoxDepartment.SelectedIndex = -1;

            dataGridView1.ClearSelection();
            textBox1.Focus();
        }

        // Clear button: empty the inputs and refresh the grid from the database.
        private void ClearAndRefresh()
        {
            ClearEmployeeFields();
            LoadEmployeesToGrid();
        }

        // =========================================
        // SEARCH EMPLOYEES
        // =========================================

        // Parameterized search in the database (no SQL concatenation).
        private void SearchEmployees()
        {
            string searchValue = textBox6.Text.Trim();

            LoadEmployeesToGrid(searchValue);

            if (!string.IsNullOrWhiteSpace(searchValue) &&
                dataGridView1.Rows.Count == 0)
            {
                MessageBox.Show(
                    "The employee you are looking for was not found.",
                    "Employee Not Found",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
            }
        }

        // =========================================
        // RESPONSIVE LAYOUT
        // =========================================

        private void EmployeesForm_Resize(
            object sender,
            EventArgs e)
        {
            ResponsiveLayout();
        }

        private void ResponsiveLayout()
        {
            int left = pnlSidebar.Width + 6;
            int top = pnlheader.Bottom + 10;

            int availableWidth =
                ClientSize.Width - left - 15;

            int availableHeight =
                ClientSize.Height - top - 15;

            if (availableWidth < 400 ||
                availableHeight < 200)
                return;

            textBox1.Anchor =
                AnchorStyles.Top |
                AnchorStyles.Left |
                AnchorStyles.Right;

            textBox2.Anchor =
                AnchorStyles.Top |
                AnchorStyles.Left |
                AnchorStyles.Right;

            textBox3.Anchor =
                AnchorStyles.Top |
                AnchorStyles.Left |
                AnchorStyles.Right;

            comboBoxDepartment.Anchor =
                AnchorStyles.Top |
                AnchorStyles.Left |
                AnchorStyles.Right;

            textBox5.Anchor =
                AnchorStyles.Top |
                AnchorStyles.Left |
                AnchorStyles.Right;

            button1.Anchor =
                AnchorStyles.Bottom |
                AnchorStyles.Left;

            button2.Anchor =
                AnchorStyles.Bottom |
                AnchorStyles.Right;

            btnUpdateEmployee.Anchor =
                AnchorStyles.Bottom |
                AnchorStyles.Left;

            btnDeleteEmployee.Anchor =
                AnchorStyles.Bottom |
                AnchorStyles.Right;

            if (availableWidth >= 1050)
            {
                AutoScroll = false;

                int gap = 20;

                int leftWidth =
                    (int)(availableWidth * 0.34);

                leftWidth =
                    Math.Max(380, Math.Min(leftWidth, 440));

                panel5.SetBounds(
                    left,
                    top,
                    leftWidth,
                    availableHeight
                );

                panel3.SetBounds(
                    left + leftWidth + gap,
                    top,
                    availableWidth - leftWidth - gap,
                    availableHeight
                );
            }
            else
            {
                AutoScroll = true;

                int panelHeight = 590;
                int gap = 15;

                panel5.SetBounds(
                    left,
                    top,
                    availableWidth,
                    panelHeight
                );

                panel3.SetBounds(
                    left,
                    top + panelHeight + gap,
                    availableWidth,
                    Math.Max(
                        350,
                        availableHeight - panelHeight - gap
                    )
                );
            }
        }

        // =========================================
        // PROFILE MENU
        // =========================================

        private void CreateProfileMenu()
        {
            profileMenu = new ContextMenuStrip();

            ToolStripMenuItem myProfile =
                new ToolStripMenuItem("My Profile");

            ToolStripMenuItem logout =
                new ToolStripMenuItem("Logout");

            myProfile.Click += (sender, e) =>
            {
                MessageBox.Show(
                    "Name: " + lblSara.Text +
                    "\nRole: " + lblAdmin.Text,
                    "My Profile",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
            };

            logout.Click += (sender, e) => PageNavigation.Logout();

            profileMenu.Items.Add(myProfile);
            profileMenu.Items.Add(new ToolStripSeparator());
            profileMenu.Items.Add(logout);
        }

        private void ShowProfileMenu(
            object sender,
            EventArgs e)
        {
            Control clickedControl = sender as Control;

            if (clickedControl != null && profileMenu != null)
            {
                profileMenu.Show(
                    clickedControl,
                    new Point(0, clickedControl.Height)
                );
            }
        }

        // =========================================
        // LOAD EMPLOYEES FROM DATABASE
        // =========================================

        // Lab 10: SqlDataAdapter -> DataTable -> DataGridView (data binding).
        // searchText is optional; when given, a parameterized LIKE search is used.
        private void LoadEmployeesToGrid(string searchText = "")
        {
            try
            {
                string query = @"
                    SELECT
                        e.EmployeeID,
                        LTRIM(RTRIM(e.FirstName + ' ' + ISNULL(e.LastName, ''))) AS FullName,
                        ISNULL(d.DepartmentName, '') AS DepartmentName,
                        e.Email,
                        e.Salary,
                        e.Phone,
                        e.DepartmentID
                    FROM Employees e
                    LEFT JOIN Departments d
                        ON e.DepartmentID = d.DepartmentID
                    WHERE @Search = ''
                       OR CAST(e.EmployeeID AS NVARCHAR(20)) = @Search
                       OR e.FirstName + ' ' + ISNULL(e.LastName, '') LIKE '%' + @Search + '%'
                       OR e.Email LIKE '%' + @Search + '%'
                       OR e.Phone LIKE '%' + @Search + '%'
                       OR d.DepartmentName LIKE '%' + @Search + '%'
                    ORDER BY e.EmployeeID ASC;";

                DataTable table = new DataTable();

                using (SqlConnection connection =
                    new SqlConnection(GetConnectionString()))
                using (SqlCommand command =
                    new SqlCommand(query, connection))
                using (SqlDataAdapter adapter =
                    new SqlDataAdapter(command))
                {
                    command.Parameters.Add(
                        "@Search",
                        SqlDbType.NVarChar,
                        100
                    ).Value = searchText.Trim();

                    adapter.Fill(table);
                }

                dataGridView1.DataSource = table;
                dataGridView1.ClearSelection();

                // When the full list is loaded, refresh the shared list
                // used by Dashboard, Search and Reports.
                if (string.IsNullOrWhiteSpace(searchText))
                {
                    EmployeeData.Employees.Clear();

                    foreach (DataRow row in table.Rows)
                    {
                        EmployeeData.Employees.Add(new Employee
                        {
                            ID = Convert.ToInt32(row["EmployeeID"]),
                            FullName = row["FullName"].ToString(),
                            Department = row["DepartmentName"].ToString(),
                            Email = row["Email"].ToString(),
                            Phone = row["Phone"].ToString(),
                            Salary = row["Salary"] == DBNull.Value
                                ? 0
                                : Convert.ToDecimal(row["Salary"])
                        });
                    }
                }
            }
            catch (SqlException ex)
            {
                MessageBox.Show(
                    "Error loading employees: " + ex.Message,
                    "Database Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        // =========================================
        // PHONE INPUT RESTRICTION
        // =========================================

        private void textBox2_KeyPress(
            object sender,
            KeyPressEventArgs e)
        {
            // Allow Backspace and other control keys
            if (char.IsControl(e.KeyChar))
                return;

            // Digits only
            if (e.KeyChar < '0' || e.KeyChar > '9')
            {
                e.Handled = true;
                return;
            }

            // Do not allow more than 11 digits.
            // SelectionLength is considered when replacing text.
            int resultingLength =
                textBox2.Text.Length -
                textBox2.SelectionLength + 1;

            if (resultingLength > 11)
                e.Handled = true;
        }

        // =========================================
        // SALARY INPUT RESTRICTION
        // =========================================

        private void textBox5_KeyPress(
            object sender,
            KeyPressEventArgs e)
        {
            if (char.IsControl(e.KeyChar))
                return;

            // Allow digits only
            if (e.KeyChar >= '0' && e.KeyChar <= '9')
                return;

            // Allow one decimal separator
            if ((e.KeyChar == '.' || e.KeyChar == ',') &&
                !textBox5.Text.Contains(".") &&
                !textBox5.Text.Contains(","))
            {
                return;
            }

            e.Handled = true;
        }

        // =========================================
        // BUTTON EVENT
        // =========================================

        private void button1_Click(object sender, EventArgs e)
        {
            // AddEmployee is connected in the constructor.
        }
    }
}
