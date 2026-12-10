
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Configuration;
using Microsoft.Data.SqlClient;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using static NEXA.EmployeeData;

namespace NEXA
{
    public partial class DepartmentsForm : Form
    {
        private int selectedDepartmentID = -1;
        private ContextMenuStrip profileMenu;

        public DepartmentsForm()
        {
            InitializeComponent();
            Database.EnsureSchema();
            CreateProfileMenu();

            lblUserName.Text = Session.DisplayName;
            lblUserRole.Text = Session.Role;

            LoadDepartments();

            btnAddDepartment.Click += (s, e) => AddDepartment();
            btnClear.Click += (s, e) => ClearDepartmentFields();

            btnUpdateDepartment.Click += (s, e) => UpdateDepartment();
            btnDeleteDepartment.Click += (s, e) => DeleteDepartment();

            dataGridView1.CellClick += dataGridView1_CellClick;

            button3.Click += (s, e) => SearchDepartments();
            picAvatar.Click += ShowProfileMenu;
            picUserArrow.Click += ShowProfileMenu;
            lblUserName.Click += ShowProfileMenu;
            lblUserRole.Click += ShowProfileMenu;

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

        // Shared navigation keeps transitions consistent with the other pages.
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

        private void panel1_Paint(object sender, PaintEventArgs e)
        {
        }

        private void dgvDepartments_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
        }

        private void lblHeaderTitle_Click(object sender, EventArgs e)
        {
        }

        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
        }

        private void label2_Click(object sender, EventArgs e)
        {
        }

        // Select Department
        private void dataGridView1_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
                return;

            DataGridViewRow row = dataGridView1.Rows[e.RowIndex];

            if (row.Cells[0].Value == null)
                return;

            selectedDepartmentID = Convert.ToInt32(row.Cells[0].Value);

            txtDepartmentName.Text =
                row.Cells[1].Value == null ? "" : row.Cells[1].Value.ToString();

            txtDescription.Text =
                row.Cells[2].Value == null ? "" : row.Cells[2].Value.ToString();
        }

        // Add Department  (Transaction: INSERT + AuditLog)
        private void AddDepartment()
        {
            string name = txtDepartmentName.Text.Trim();
            string description = txtDescription.Text.Trim();

            if (string.IsNullOrWhiteSpace(name))
            {
                MessageBox.Show("Please enter department name.");
                txtDepartmentName.Focus();
                return;
            }

            try
            {
                using (SqlConnection connection = new SqlConnection(Database.ConnectionString))
                {
                    connection.Open();

                    using (SqlCommand checkCommand = new SqlCommand(
                        "SELECT COUNT(*) FROM Departments WHERE DepartmentName = @Name",
                        connection))
                    {
                        checkCommand.Parameters.Add("@Name", SqlDbType.NVarChar, 100).Value = name;

                        if (Convert.ToInt32(checkCommand.ExecuteScalar()) > 0)
                        {
                            MessageBox.Show("Department already exists.");
                            return;
                        }
                    }

                    using (SqlTransaction transaction = connection.BeginTransaction())
                    {
                        try
                        {
                            // Command 1: insert the department
                            using (SqlCommand command = new SqlCommand(@"
                                INSERT INTO Departments (DepartmentName, Description)
                                VALUES (@Name, @Description)",
                                connection, transaction))
                            {
                                command.Parameters.Add("@Name", SqlDbType.NVarChar, 100).Value = name;
                                command.Parameters.Add("@Description", SqlDbType.NVarChar, 255).Value = description;
                                command.ExecuteNonQuery();
                            }

                            // Command 2: write the audit log row
                            Database.WriteAuditLog(connection, transaction, "INSERT",
                                "Added department '" + name + "'");

                            transaction.Commit();

                            // Push the committed change to connected department terminals
                            NetworkServerForm.NotifyClients("New department \"" + name + "\" was created.");
                        }
                        catch
                        {
                            transaction.Rollback();
                            throw;
                        }
                    }
                }

                LoadDepartments();
                ClearDepartmentFields();

                MessageBox.Show("Department added successfully!");
            }
            catch (SqlException ex)
            {
                MessageBox.Show(
                    Database.IsDuplicateError(ex)
                        ? "Department already exists."
                        : "Database Error: " + ex.Message,
                    "Add Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message);
            }
        }

        // Update Department  (Transaction: UPDATE + AuditLog)
        private void UpdateDepartment()
        {
            if (selectedDepartmentID == -1)
            {
                MessageBox.Show("Please select a department first.");
                return;
            }

            string name = txtDepartmentName.Text.Trim();
            string description = txtDescription.Text.Trim();

            if (string.IsNullOrWhiteSpace(name))
            {
                MessageBox.Show("Please enter department name.");
                return;
            }

            try
            {
                using (SqlConnection connection = new SqlConnection(Database.ConnectionString))
                {
                    connection.Open();

                    using (SqlCommand checkCommand = new SqlCommand(@"
                        SELECT COUNT(*)
                        FROM Departments
                        WHERE DepartmentName = @Name
                          AND DepartmentID <> @ID",
                        connection))
                    {
                        checkCommand.Parameters.Add("@Name", SqlDbType.NVarChar, 100).Value = name;
                        checkCommand.Parameters.Add("@ID", SqlDbType.Int).Value = selectedDepartmentID;

                        if (Convert.ToInt32(checkCommand.ExecuteScalar()) > 0)
                        {
                            MessageBox.Show("Another department already has this name.");
                            return;
                        }
                    }

                    using (SqlTransaction transaction = connection.BeginTransaction())
                    {
                        try
                        {
                            int rows;

                            // Command 1: update the department
                            using (SqlCommand command = new SqlCommand(@"
                                UPDATE Departments
                                SET DepartmentName = @Name,
                                    Description = @Description
                                WHERE DepartmentID = @ID",
                                connection, transaction))
                            {
                                command.Parameters.Add("@Name", SqlDbType.NVarChar, 100).Value = name;
                                command.Parameters.Add("@Description", SqlDbType.NVarChar, 255).Value = description;
                                command.Parameters.Add("@ID", SqlDbType.Int).Value = selectedDepartmentID;
                                rows = command.ExecuteNonQuery();
                            }

                            if (rows == 0)
                            {
                                transaction.Rollback();
                                MessageBox.Show("Department not found.");
                                return;
                            }

                            // Command 2: write the audit log row
                            Database.WriteAuditLog(connection, transaction, "UPDATE",
                                "Updated department #" + selectedDepartmentID + " to '" + name + "'");

                            transaction.Commit();

                            NetworkServerForm.NotifyClients("Department #" + selectedDepartmentID + " was renamed/updated to \"" + name + "\".");
                        }
                        catch
                        {
                            transaction.Rollback();
                            throw;
                        }
                    }
                }

                LoadDepartments();
                ClearDepartmentFields();

                MessageBox.Show("Department updated successfully!");
            }
            catch (SqlException ex)
            {
                MessageBox.Show(
                    Database.IsDuplicateError(ex)
                        ? "Another department already has this name."
                        : "Database Error: " + ex.Message,
                    "Update Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Update Error: " + ex.Message);
            }
        }

        // Delete Department  (Transaction: AuditLog + DELETE)
        // The audit row is written FIRST. If the department still has employees,
        // the DELETE fails (foreign key) and Rollback() removes the audit row too.
        // This is the Rollback demonstration required in Lab 10.
        private void DeleteDepartment()
        {
            if (selectedDepartmentID == -1)
            {
                MessageBox.Show("Please select a department first.");
                return;
            }

            DialogResult result = MessageBox.Show(
                "Are you sure you want to delete this department?",
                "Confirm Delete",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning
            );

            if (result != DialogResult.Yes)
                return;

            try
            {
                using (SqlConnection connection = new SqlConnection(Database.ConnectionString))
                {
                    connection.Open();

                    using (SqlTransaction transaction = connection.BeginTransaction())
                    {
                        try
                        {
                            // Command 1: write the audit log row
                            Database.WriteAuditLog(connection, transaction, "DELETE",
                                "Deleted department #" + selectedDepartmentID);

                            // Command 2: delete the department
                            int rows;

                            using (SqlCommand command = new SqlCommand(
                                "DELETE FROM Departments WHERE DepartmentID = @ID",
                                connection, transaction))
                            {
                                command.Parameters.Add("@ID", SqlDbType.Int).Value = selectedDepartmentID;
                                rows = command.ExecuteNonQuery();
                            }

                            if (rows == 0)
                            {
                                transaction.Rollback();
                                MessageBox.Show("Department not found.");
                                return;
                            }

                            transaction.Commit();

                            NetworkServerForm.NotifyClients("Department #" + selectedDepartmentID + " was removed.");
                        }
                        catch
                        {
                            transaction.Rollback();
                            throw;
                        }
                    }
                }

                LoadDepartments();
                ClearDepartmentFields();

                MessageBox.Show("Department deleted successfully!");
            }
            catch (SqlException ex)
            {
                if (Database.IsForeignKeyError(ex))
                {
                    MessageBox.Show(
                        "Cannot delete this department because it still has employees.\n" +
                        "The transaction was rolled back, so nothing was changed.",
                        "Delete Rolled Back",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
                else
                {
                    MessageBox.Show("Database Error: " + ex.Message,
                        "Delete Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Delete Error: " + ex.Message);
            }
        }

        // Clear Fields
        private void ClearDepartmentFields()
        {
            selectedDepartmentID = -1;

            txtDepartmentName.Clear();
            txtDescription.Clear();
            textBox6.Clear();

            foreach (DataGridViewRow row in dataGridView1.Rows)
            {
                if (!row.IsNewRow)
                    row.Visible = true;
            }

            dataGridView1.ClearSelection();
            txtDepartmentName.Focus();
        }

        // Search Departments
        private void SearchDepartments()
        {
            string search = textBox6.Text.Trim().ToLower();
            int foundCount = 0;

            foreach (DataGridViewRow row in dataGridView1.Rows)
            {
                if (row.IsNewRow)
                    continue;

                bool found = string.IsNullOrWhiteSpace(search);

                if (!found)
                {
                    foreach (DataGridViewCell cell in row.Cells)
                    {
                        if (cell.Value != null &&
                            cell.Value.ToString().ToLower().Contains(search))
                        {
                            found = true;
                            break;
                        }
                    }
                }

                row.Visible = found;

                if (found)
                    foundCount++;
            }

            if (!string.IsNullOrWhiteSpace(search) && foundCount == 0)
            {
                MessageBox.Show(
                    "The department you are looking for was not found.",
                    "Department Not Found",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
        }

        // Load Departments
        private void LoadDepartments()
        {
            dataGridView1.Rows.Clear();

            // Temporary list to hold departments loaded from database
            List<EmployeeData.Department> loadedDepartments =
                new List<EmployeeData.Department>();

            try
            {
                string cs = Database.ConnectionString;

                using (SqlConnection connection = new SqlConnection(cs))
                {
                    connection.Open();

                    string query = @"
                        SELECT DepartmentID, DepartmentName, Description
                        FROM Departments
                        ORDER BY DepartmentID";

                    using (SqlCommand command = new SqlCommand(query, connection))
                    using (SqlDataReader reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            int departmentID =
                                Convert.ToInt32(reader["DepartmentID"]);

                            string departmentName =
                                reader["DepartmentName"].ToString();

                            string description =
                                reader["Description"] == DBNull.Value
                                ? ""
                                : reader["Description"].ToString();

                            // Update Departments Grid
                            dataGridView1.Rows.Add(
                                departmentID,
                                departmentName,
                                description
                            );

                            // Prepare Shared Department Data
                            loadedDepartments.Add(
                                new EmployeeData.Department
                                {
                                    ID = departmentID,
                                    Name = departmentName,
                                    Description = description
                                }
                            );
                        }
                    }
                }

                // Update Shared Departments List
                EmployeeData.DepartmentData.Departments.Clear();

                EmployeeData.DepartmentData.Departments.AddRange(
                    loadedDepartments
                );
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

        // Profile Menu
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
                    "Name: " + lblUserName.Text +
                    "\nRole: " + lblUserRole.Text,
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

        private void ShowProfileMenu(object sender, EventArgs e)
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

        private void btnAddDepartment_Click(object sender, EventArgs e)
        {
        }
    }
}
