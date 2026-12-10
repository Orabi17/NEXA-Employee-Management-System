using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NEXA
{
    /// <summary>
    /// MULTITHREADING (Lab 11) – the "Export Department Report" button.
    ///
    /// All the multithreading of NEXA is in this file:
    ///   1. Task.Run + async/await : read the employees without freezing the window
    ///   2. Two Tasks + lock       : calculate the department totals at the same time
    ///   3. Progress&lt;int&gt;          : move the ProgressBar from the worker threads
    ///   4. CancellationToken      : the Cancel button stops the work
    ///   5. try/catch/finally      : handle cancel and errors, then restore the buttons
    ///
    /// The Export / Cancel buttons, the ProgressBar and the status label are
    /// created in ReportsForm.cs (BuildReportWorkspace).
    /// </summary>
    public partial class ReportsForm
    {
        // ===================== Fields =====================

        // Lets the Cancel button stop the running export
        private CancellationTokenSource _exportCts;

        // Shared by the two worker Tasks → only used inside lock (_totalsLock)
        private readonly object _totalsLock = new object();
        private Dictionary<string, DepartmentReport> _exportTotals;
        private int _processedEmployees;

        // Small pause per employee so the progress bar and the Cancel button
        // can be seen during the demo. Set it to 0 to export at full speed.
        private const int ExportDelayMs = 80;

        // ===================== Export button =====================

        private async void ExportDepartmentReport(object sender, EventArgs e)
        {
            // Ask where to save the file
            string filePath;
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Filter = "CSV file (*.csv)|*.csv";
                dialog.FileName = "NEXA_Department_Report.csv";

                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                filePath = dialog.FileName;
            }

            // A new token for every export
            _exportCts = new CancellationTokenSource();
            CancellationToken token = _exportCts.Token;

            // Created on the UI thread → its code always runs on the UI thread,
            // so the worker threads can report progress safely.
            IProgress<int> progress = new Progress<int>(percent =>
            {
                exportProgressBar.Value = percent;
                exportStatus.Text = "Processing employees… " + percent + "%";
            });

            SetExportControls(true);
            exportProgressBar.Value = 0;
            exportStatus.Text = "Loading employees from the database…";

            try
            {
                // 1) Read the employees on a background thread
                List<Employee> employees = await Task.Run(() => LoadEmployeesFromDatabase(), token);

                // 2) Calculate the department totals with two Tasks
                List<DepartmentReport> departments =
                    await CalculateDepartmentsAsync(employees, progress, token);

                // 3) Save the CSV file without blocking the window
                exportStatus.Text = "Saving the file…";
                using (StreamWriter writer = new StreamWriter(filePath, false, Encoding.UTF8))
                {
                    await writer.WriteAsync(BuildCsv(departments, employees.Count));
                }

                exportProgressBar.Value = 100;
                exportStatus.Text = "Completed – report saved.";
            }
            catch (OperationCanceledException)
            {
                // The user pressed Cancel (this is not an error)
                exportProgressBar.Value = 0;
                exportStatus.Text = "Cancelled – no file was saved.";
            }
            catch (Exception ex)
            {
                // A real error (database, file…)
                exportStatus.Text = "Failed.";
                MessageBox.Show("Unable to export the report.\n\n" + ex.Message,
                    "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                // Always runs: after success, cancel or error
                SetExportControls(false);
                _exportCts.Dispose();
                _exportCts = null;
            }
        }

        // ===================== Cancel button =====================

        private void CancelExport_Click(object sender, EventArgs e)
        {
            if (_exportCts != null)
            {
                _exportCts.Cancel(); // the Tasks stop at their next check
                exportStatus.Text = "Cancelling…";
            }
        }

        private void SetExportControls(bool running)
        {
            btnExport.Enabled = !running;       // cannot start two exports at once
            btnCancelExport.Enabled = running;  // Cancel only while running
        }

        // ===================== Two Tasks at the same time =====================

        private async Task<List<DepartmentReport>> CalculateDepartmentsAsync(
            List<Employee> employees,
            IProgress<int> progress,
            CancellationToken token)
        {
            _exportTotals = new Dictionary<string, DepartmentReport>();
            _processedEmployees = 0;

            // Split the employees in two halves
            int half = employees.Count / 2;
            List<Employee> firstHalf = employees.GetRange(0, half);
            List<Employee> secondHalf = employees.GetRange(half, employees.Count - half);

            // Both halves are processed at the same time
            Task task1 = Task.Run(() => AddEmployees(firstHalf, employees.Count, progress, token), token);
            Task task2 = Task.Run(() => AddEmployees(secondHalf, employees.Count, progress, token), token);

            await Task.WhenAll(task1, task2); // wait for both (never .Wait() on the UI thread)

            foreach (DepartmentReport department in _exportTotals.Values)
                department.AverageSalary = department.Payroll / department.EmployeeCount;

            return _exportTotals.Values.OrderBy(d => d.Department).ToList();
        }

        // Runs on a worker thread (inside Task.Run). It never touches a control.
        private void AddEmployees(
            List<Employee> part,
            int totalEmployees,
            IProgress<int> progress,
            CancellationToken token)
        {
            foreach (Employee employee in part)
            {
                token.ThrowIfCancellationRequested(); // stop here if Cancel was pressed
                Thread.Sleep(ExportDelayMs);          // allowed: this is a worker thread, not the UI thread

                int done;
                lock (_totalsLock) // both Tasks change the same dictionary and counter
                {
                    DepartmentReport report;
                    if (!_exportTotals.TryGetValue(employee.Department, out report))
                    {
                        report = new DepartmentReport { Department = employee.Department };
                        _exportTotals.Add(employee.Department, report);
                    }

                    report.EmployeeCount++;
                    report.Payroll += employee.Salary;

                    _processedEmployees++;
                    done = _processedEmployees;
                }

                progress.Report(done * 100 / totalEmployees);
            }
        }

        // ===================== CSV text (no threading here) =====================

        private string BuildCsv(List<DepartmentReport> departments, int totalEmployees)
        {
            StringBuilder csv = new StringBuilder();
            csv.AppendLine("Department,Employees,Average Salary,Monthly Payroll,Headcount Share");

            foreach (DepartmentReport department in departments)
            {
                double share = totalEmployees == 0 ? 0 : department.EmployeeCount * 100.0 / totalEmployees;

                csv.AppendLine(
                    "\"" + department.Department.Replace("\"", "\"\"") + "\"," +
                    department.EmployeeCount + "," +
                    department.AverageSalary.ToString("0.00", CultureInfo.InvariantCulture) + "," +
                    department.Payroll.ToString("0.00", CultureInfo.InvariantCulture) + "," +
                    share.ToString("0.0", CultureInfo.InvariantCulture) + "%");
            }

            return csv.ToString();
        }
    }
}
