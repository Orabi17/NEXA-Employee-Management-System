using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace NEXA
{
    /// <summary>
    /// Shared ADO.NET helpers (Lab 9 / Lab 10):
    /// one connection string, shared data loading, audit log for transactions,
    /// and SqlException error-number checks.
    /// </summary>
    internal static class Database
    {
        // SQL Server error numbers
        public const int UniqueKeyViolation = 2627;
        public const int UniqueIndexViolation = 2601;
        public const int ForeignKeyViolation = 547;

        public static string ConnectionString
        {
            get
            {
                ConnectionStringSettings settings =
                    ConfigurationManager.ConnectionStrings["NEXAConnection"];

                if (settings == null ||
                    string.IsNullOrWhiteSpace(settings.ConnectionString))
                {
                    throw new InvalidOperationException(
                        "Connection string 'NEXAConnection' was not found in App.config.");
                }

                return settings.ConnectionString;
            }
        }

        public static bool IsDuplicateError(SqlException ex)
        {
            return ex.Number == UniqueKeyViolation ||
                   ex.Number == UniqueIndexViolation;
        }

        public static bool IsForeignKeyError(SqlException ex)
        {
            return ex.Number == ForeignKeyViolation;
        }

        /// <summary>
        /// Second command of every transaction: writes one row to AuditLog
        /// using the SAME connection and the SAME transaction.
        /// </summary>
        public static void WriteAuditLog(
            SqlConnection connection,
            SqlTransaction transaction,
            string actionType,
            string actionText)
        {
            const string sql = @"
                INSERT INTO AuditLog (ActionType, ActionText, UserName)
                VALUES (@ActionType, @ActionText, @UserName);";

            using (SqlCommand command =
                new SqlCommand(sql, connection, transaction))
            {
                command.Parameters.Add("@ActionType", SqlDbType.NVarChar, 20).Value = actionType;
                command.Parameters.Add("@ActionText", SqlDbType.NVarChar, 400).Value = actionText;
                command.Parameters.Add("@UserName", SqlDbType.NVarChar, 50).Value = Session.UserName;

                command.ExecuteNonQuery();
            }
        }

        private static bool schemaChecked = false;

        /// <summary>
        /// Makes sure the AuditLog table exists (creates it if missing),
        /// so the app works even if NEXA_Database.sql was never run.
        /// Runs only once per app session.
        /// </summary>
        public static bool EnsureSchema()
        {
            if (schemaChecked)
                return true;

            const string sql = @"
                IF OBJECT_ID(N'dbo.AuditLog', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.AuditLog
                    (
                        LogID      INT IDENTITY(1,1) NOT NULL
                            CONSTRAINT PK_AuditLog PRIMARY KEY,
                        ActionType NVARCHAR(20)  NOT NULL,
                        ActionText NVARCHAR(400) NOT NULL,
                        UserName   NVARCHAR(50)  NULL,
                        LogDate    DATETIME2     NOT NULL
                            CONSTRAINT DF_AuditLog_LogDate DEFAULT SYSDATETIME()
                    );
                END";

            try
            {
                using (SqlConnection connection = new SqlConnection(ConnectionString))
                using (SqlCommand command = new SqlCommand(sql, connection))
                {
                    connection.Open();
                    command.ExecuteNonQuery();
                }

                schemaChecked = true;
                return true;
            }
            catch (SqlException ex)
            {
                MessageBox.Show(
                    "Could not prepare the AuditLog table.\n\n" + ex.Message,
                    "Database Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);

                return false;
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message, "Configuration Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);

                return false;
            }
        }

        /// <summary>
        /// Reloads the shared Employees and Departments lists from the database,
        /// so the Dashboard and Search pages show real data right after login.
        /// </summary>
        public static bool LoadSharedData()
        {
            EnsureSchema();

            List<Employee> employees = new List<Employee>();
            List<EmployeeData.Department> departments = new List<EmployeeData.Department>();

            const string employeesSql = @"
                SELECT e.EmployeeID, e.FirstName, e.LastName, e.Email,
                       e.Phone, e.Salary, d.DepartmentName
                FROM Employees e
                LEFT JOIN Departments d ON e.DepartmentID = d.DepartmentID
                ORDER BY e.EmployeeID DESC;";

            const string departmentsSql = @"
                SELECT DepartmentID, DepartmentName, Description
                FROM Departments
                ORDER BY DepartmentID;";

            try
            {
                using (SqlConnection connection = new SqlConnection(ConnectionString))
                {
                    connection.Open();

                    using (SqlCommand command = new SqlCommand(employeesSql, connection))
                    using (SqlDataReader reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            string firstName = reader["FirstName"] == DBNull.Value ? "" : reader["FirstName"].ToString();
                            string lastName = reader["LastName"] == DBNull.Value ? "" : reader["LastName"].ToString();

                            employees.Add(new Employee
                            {
                                ID = Convert.ToInt32(reader["EmployeeID"]),
                                FullName = (firstName + " " + lastName).Trim(),
                                Department = reader["DepartmentName"] == DBNull.Value ? "" : reader["DepartmentName"].ToString(),
                                Email = reader["Email"] == DBNull.Value ? "" : reader["Email"].ToString(),
                                Phone = reader["Phone"] == DBNull.Value ? "" : reader["Phone"].ToString(),
                                Salary = reader["Salary"] == DBNull.Value ? 0 : Convert.ToDecimal(reader["Salary"])
                            });
                        }
                    }

                    using (SqlCommand command = new SqlCommand(departmentsSql, connection))
                    using (SqlDataReader reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            departments.Add(new EmployeeData.Department
                            {
                                ID = Convert.ToInt32(reader["DepartmentID"]),
                                Name = reader["DepartmentName"].ToString(),
                                Description = reader["Description"] == DBNull.Value ? "" : reader["Description"].ToString()
                            });
                        }
                    }
                }

                EmployeeData.Employees.Clear();
                EmployeeData.Employees.AddRange(employees);

                EmployeeData.DepartmentData.Departments.Clear();
                EmployeeData.DepartmentData.Departments.AddRange(departments);

                return true;
            }
            catch (SqlException ex)
            {
                MessageBox.Show(
                    "Could not load data from the database.\n\n" + ex.Message,
                    "Database Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);

                return false;
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message, "Configuration Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);

                return false;
            }
        }

        /// <summary>
        /// Network request handler (Lab 13): answers a department terminal's
        /// LOOKUP request with real data from the Employees table. Fully async
        /// (OpenAsync / ExecuteReaderAsync / ReadAsync) so the server never
        /// blocks a thread while waiting for SQL Server.
        /// </summary>
        public static async Task<string> LookupEmployeeAsync(
            string query,
            CancellationToken cancellationToken)
        {
            query = (query ?? "").Trim();
            int employeeId;
            bool byId = int.TryParse(query, out employeeId);

            string sql = byId
                ? @"SELECT TOP 1 e.EmployeeID, e.FirstName, e.LastName, e.Email, e.Phone, d.DepartmentName
                    FROM Employees e
                    LEFT JOIN Departments d ON e.DepartmentID = d.DepartmentID
                    WHERE e.EmployeeID = @ID;"
                : @"SELECT TOP 5 e.EmployeeID, e.FirstName, e.LastName, e.Email, e.Phone, d.DepartmentName
                    FROM Employees e
                    LEFT JOIN Departments d ON e.DepartmentID = d.DepartmentID
                    WHERE e.FirstName + ' ' + e.LastName LIKE @Search
                       OR e.Email LIKE @Search
                    ORDER BY e.EmployeeID;";

            StringBuilder result = new StringBuilder();
            int found = 0;

            using (SqlConnection connection = new SqlConnection(ConnectionString))
            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                if (byId)
                    command.Parameters.Add("@ID", SqlDbType.Int).Value = employeeId;
                else
                    command.Parameters.Add("@Search", SqlDbType.NVarChar, 120).Value = "%" + query + "%";

                await connection.OpenAsync(cancellationToken);
                using (SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken))
                {
                    while (await reader.ReadAsync(cancellationToken))
                    {
                        found++;
                        string name = ((reader["FirstName"] == DBNull.Value ? "" : reader["FirstName"].ToString()) + " " +
                                       (reader["LastName"] == DBNull.Value ? "" : reader["LastName"].ToString())).Trim();

                        result.AppendLine(
                            "  #" + reader["EmployeeID"] + "  " + name +
                            "  |  " + (reader["DepartmentName"] == DBNull.Value ? "No department" : reader["DepartmentName"].ToString()) +
                            "  |  " + (reader["Email"] == DBNull.Value ? "-" : reader["Email"].ToString()) +
                            "  |  " + (reader["Phone"] == DBNull.Value ? "-" : reader["Phone"].ToString()));
                    }
                }
            }

            if (found == 0)
                return "No employee matches \"" + query + "\".";

            return found + " employee(s) found:" + Environment.NewLine + result.ToString().TrimEnd();
        }
    }

    /// <summary>
    /// The user who is currently logged in. Shown in the header of every page.
    /// </summary>
    internal static class Session
    {
        public static string UserName { get; private set; } = "";
        public static string DisplayName { get; private set; } = "";
        public static string Role { get; private set; } = "";

        public static void Start(string userName, string displayName, string role)
        {
            UserName = userName;
            DisplayName = displayName;
            Role = role;
        }

        public static void End()
        {
            UserName = "";
            DisplayName = "";
            Role = "";
        }
    }
}
