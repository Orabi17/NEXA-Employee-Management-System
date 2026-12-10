
using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;
using System.Configuration;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;

namespace NEXA
{
    public partial class ReportsForm : Form
    {
        private ContextMenuStrip profileMenu;
        private Panel reportBody;

        private Label pageTitle, pageSubtitle;
        private Label departmentTitle, hiringTitle;
        private Label salaryTitle, reportNote;

        private DataGridView departmentGrid;
        private Chart hiringChart;
        private Panel gdiSalaryPanel;
        private Button btnExport;
        private Button btnCancelExport;
        private ProgressBar exportProgressBar;
        private Label exportStatus;

        public bool LogoutRequested { get; private set; }

        private readonly Color navy = Color.FromArgb(6, 40, 62);
        private readonly Color blue = Color.FromArgb(35, 105, 145);
        private readonly Color muted = Color.FromArgb(105, 119, 132);

        private List<Employee> reportEmployees =
            new List<Employee>();

        // Department report data
        private class DepartmentReport
        {
            public string Department { get; set; }

            public int EmployeeCount { get; set; }

            public decimal AverageSalary { get; set; }

            public decimal Payroll { get; set; }
        }

        private List<DepartmentReport> reportDepartments =
            new List<DepartmentReport>();

        public ReportsForm()
        {
            InitializeComponent();

            lblSara.Text = Session.DisplayName;
            lblAdmin.Text = Session.Role;

            WindowState = FormWindowState.Maximized;
            MinimumSize = new Size(1100, 700);
            StartPosition = FormStartPosition.CenterScreen;

            HideOldDashboardWidgets();
            BuildReportWorkspace();
            CreateProfileMenu();

            picprofile.Click += ShowProfileMenu;
            lblSara.Click += ShowProfileMenu;
            lblAdmin.Click += ShowProfileMenu;
            label1.Click += ShowProfileMenu;

            btnDashboard.Click += (s, e) =>
                NavigateTo(new MainForm());

            picdashboard.Click += (s, e) =>
                NavigateTo(new MainForm());

            btnEmployees.Click += (s, e) =>
                NavigateTo(new EmployeesForm());

            picemployees.Click += (s, e) =>
                NavigateTo(new EmployeesForm());

            btndepartments.Click += (s, e) =>
                NavigateTo(new DepartmentsForm());

            picdepartments.Click += (s, e) =>
                NavigateTo(new DepartmentsForm());

            btnsearch.Click += (s, e) =>
                NavigateTo(new formSearchFilter());

            picsearch.Click += (s, e) =>
                NavigateTo(new formSearchFilter());

            piclogout.Click += (s, e) => Logout();

            Resize += (s, e) => LayoutReportWorkspace();

            RefreshReports();
            LayoutReportWorkspace();
        }

        // ================= DATABASE =================

        private string GetConnectionString()
        {
            ConnectionStringSettings settings =
                ConfigurationManager.ConnectionStrings["NEXAConnection"];

            if (settings == null ||
                string.IsNullOrWhiteSpace(settings.ConnectionString))
            {
                throw new InvalidOperationException(
                    "NEXAConnection was not found in App.config.");
            }

            return settings.ConnectionString;
        }

        private List<Employee> LoadEmployeesFromDatabase()
        {
            List<Employee> employees = new List<Employee>();

            string query = @"
                SELECT
                    e.EmployeeID,
                    e.FirstName,
                    e.LastName,
                    e.Email,
                    e.Phone,
                    e.Salary,
                    e.DepartmentID,
                    d.DepartmentName
                FROM Employees e
                LEFT JOIN Departments d
                    ON e.DepartmentID = d.DepartmentID
                ORDER BY e.EmployeeID DESC;";

            using (SqlConnection connection =
                new SqlConnection(GetConnectionString()))
            using (SqlCommand command =
                new SqlCommand(query, connection))
            {
                connection.Open();

                using (SqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        string firstName =
                            reader["FirstName"] == DBNull.Value
                            ? ""
                            : reader["FirstName"].ToString();

                        string lastName =
                            reader["LastName"] == DBNull.Value
                            ? ""
                            : reader["LastName"].ToString();

                        string department =
                            reader["DepartmentName"] == DBNull.Value
                            ? "Unassigned"
                            : reader["DepartmentName"].ToString();

                        decimal salary = 0;

                        if (reader["Salary"] != DBNull.Value)
                        {
                            salary = Convert.ToDecimal(
                                reader["Salary"]);
                        }

                        employees.Add(new Employee
                        {
                            ID = Convert.ToInt32(reader["EmployeeID"]),

                            FullName =
                                (firstName + " " + lastName).Trim(),

                            Department = department,

                            Email = reader["Email"] == DBNull.Value
                                ? ""
                                : reader["Email"].ToString(),

                            Phone = reader["Phone"] == DBNull.Value
                                ? ""
                                : reader["Phone"].ToString(),

                            Salary = salary
                        });
                    }
                }
            }

            return employees;
        }

        // Loads ALL departments, including departments
        // that currently have zero employees.
        private List<DepartmentReport> LoadDepartmentReportsFromDatabase()
        {
            List<DepartmentReport> departments =
                new List<DepartmentReport>();

            string query = @"
                SELECT
                    d.DepartmentName,
                    COUNT(e.EmployeeID) AS EmployeeCount,
                    ISNULL(AVG(e.Salary), 0) AS AverageSalary,
                    ISNULL(SUM(e.Salary), 0) AS Payroll
                FROM Departments d
                LEFT JOIN Employees e
                    ON d.DepartmentID = e.DepartmentID
                GROUP BY
                    d.DepartmentID,
                    d.DepartmentName
                ORDER BY
                    d.DepartmentName;";

            using (SqlConnection connection =
                new SqlConnection(GetConnectionString()))
            using (SqlCommand command =
                new SqlCommand(query, connection))
            {
                connection.Open();

                using (SqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        departments.Add(new DepartmentReport
                        {
                            Department =
                                reader["DepartmentName"] == DBNull.Value
                                ? "Unnamed Department"
                                : reader["DepartmentName"].ToString(),

                            EmployeeCount =
                                Convert.ToInt32(reader["EmployeeCount"]),

                            AverageSalary =
                                Convert.ToDecimal(reader["AverageSalary"]),

                            Payroll =
                                Convert.ToDecimal(reader["Payroll"])
                        });
                    }
                }
            }

            return departments;
        }

        // ================= OLD DASHBOARD =================

        private void HideOldDashboardWidgets()
        {
            pnlTotalEmployees.Visible = false;
            pnlTotalDepartments.Visible = false;
            pnlAverageSalary.Visible = false;

            chartSalary.Visible = false;
            chartEmployees.Visible = false;

            lblSalaryChartTitle.Visible = false;
            lblEmployeesChartTitle.Visible = false;
        }

        // ================= REPORT WORKSPACE =================

        private void BuildReportWorkspace()
        {
            reportBody = new Panel
            {
                BackColor = Color.FromArgb(245, 247, 250),
                Location = new Point(pnlSidebar.Width, 107),
                Anchor = AnchorStyles.Top |
                         AnchorStyles.Bottom |
                         AnchorStyles.Left |
                         AnchorStyles.Right
            };

            Controls.Add(reportBody);

            reportBody.BringToFront();
            pnlSidebar.BringToFront();
            pnlheader.BringToFront();

            pageTitle = new Label
            {
                Text = "Workforce Reports",
                Font = new Font("Segoe UI", 21, FontStyle.Bold),
                ForeColor = navy,
                AutoSize = true
            };

            pageSubtitle = new Label
            {
                Text = "Department-level payroll and salary analysis based on current employee records",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = muted,
                AutoSize = true
            };

            btnExport = new Button
            {
                Text = "Export Department Report",
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                BackColor = navy,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Size = new Size(205, 38),
                Cursor = Cursors.Hand
            };

            btnExport.FlatAppearance.BorderSize = 0;
            btnExport.Click += ExportDepartmentReport;

            btnCancelExport = new Button
            {
                Text = "Cancel",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                BackColor = Color.FromArgb(105, 119, 132),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Size = new Size(88, 38),
                Cursor = Cursors.Hand,
                Enabled = false
            };
            btnCancelExport.FlatAppearance.BorderSize = 0;
            btnCancelExport.Click += CancelExport_Click;

            exportProgressBar = new ProgressBar
            {
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Style = ProgressBarStyle.Continuous
            };

            exportStatus = new Label
            {
                Text = "Ready to export.",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = muted,
                AutoSize = true
            };

            departmentTitle =
                SectionTitle("Department Performance");

            departmentGrid = new DataGridView
            {
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,

                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,

                ReadOnly = true,
                RowHeadersVisible = false,

                AutoSizeColumnsMode =
                    DataGridViewAutoSizeColumnsMode.Fill,

                SelectionMode =
                    DataGridViewSelectionMode.FullRowSelect,

                MultiSelect = false,
                EnableHeadersVisualStyles = false,

                GridColor = Color.FromArgb(232, 236, 240),

                Font = new Font("Segoe UI", 9),

                ColumnHeadersHeight = 40,

                RowTemplate = { Height = 34 }
            };

            departmentGrid.ColumnHeadersDefaultCellStyle.BackColor =
                navy;

            departmentGrid.ColumnHeadersDefaultCellStyle.ForeColor =
                Color.White;

            departmentGrid.ColumnHeadersDefaultCellStyle.Font =
                new Font("Segoe UI", 9, FontStyle.Bold);

            departmentGrid.DefaultCellStyle.SelectionBackColor =
                Color.FromArgb(224, 237, 245);

            departmentGrid.DefaultCellStyle.SelectionForeColor =
                navy;

            departmentGrid.Columns.Add("Department", "Department");
            departmentGrid.Columns.Add("Employees", "Employees");
            departmentGrid.Columns.Add("AverageSalary", "Average Salary");
            departmentGrid.Columns.Add("Payroll", "Monthly Payroll");
            departmentGrid.Columns.Add("Share", "Headcount Share");

            hiringTitle =
                SectionTitle("Monthly Payroll by Department");

            hiringChart = CreateReportChart();

            salaryTitle = SectionTitle(
                "Average Salary by Department - GDI+ Graphics");

            gdiSalaryPanel = new Panel
            {
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            gdiSalaryPanel.Paint += DrawGdiSalaryChart;

            reportNote = new Label
            {
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = muted,
                AutoSize = true
            };

            reportBody.Controls.AddRange(new Control[]
            {
                pageTitle,
                pageSubtitle,
                btnExport,
                btnCancelExport,
                exportStatus,
                exportProgressBar,
                departmentTitle,
                departmentGrid,
                hiringTitle,
                hiringChart,
                salaryTitle,
                gdiSalaryPanel,
                reportNote
            });
        }

        private Label SectionTitle(string text)
        {
            return new Label
            {
                Text = text,
                Font = new Font("Segoe UI", 11, FontStyle.Bold),
                ForeColor = navy,
                AutoSize = true
            };
        }

        // ================= CHART =================

        private Chart CreateReportChart()
        {
            Chart chart = new Chart
            {
                BackColor = Color.White,

                BorderlineColor =
                    Color.FromArgb(230, 234, 238),

                BorderlineDashStyle =
                    ChartDashStyle.Solid,

                BorderlineWidth = 1
            };

            ChartArea area = new ChartArea("Main");

            area.BackColor = Color.White;

            area.AxisX.MajorGrid.Enabled = false;
            area.AxisX.Interval = 1;

            area.AxisY.IntervalAutoMode =
                IntervalAutoMode.VariableCount;

            area.AxisX.LineColor = Color.Gainsboro;

            area.AxisY.MajorGrid.LineColor =
                Color.FromArgb(235, 238, 241);

            area.AxisY.LineColor = Color.Transparent;

            area.AxisY.LabelStyle.ForeColor = muted;
            area.AxisX.LabelStyle.ForeColor = muted;

            area.AxisX.LabelStyle.Font =
                new Font("Segoe UI", 8);

            area.AxisY.LabelStyle.Font =
                new Font("Segoe UI", 8);

            chart.ChartAreas.Add(area);

            chart.Legends.Add(new Legend("Legend")
            {
                Docking = Docking.Bottom,
                Font = new Font("Segoe UI", 8),
                BackColor = Color.White
            });

            return chart;
        }

        // ================= REFRESH REPORTS =================

        private void RefreshReports()
        {
            try
            {
                // Load employees for total headcount.
                reportEmployees = LoadEmployeesFromDatabase();

                // Load every department directly from Departments table.
                reportDepartments =
                    LoadDepartmentReportsFromDatabase();

                int totalEmployees = reportEmployees.Count;

                departmentGrid.Rows.Clear();

                foreach (DepartmentReport department in reportDepartments)
                {
                    double share = totalEmployees == 0
                        ? 0
                        : department.EmployeeCount * 100.0 /
                          totalEmployees;

                    departmentGrid.Rows.Add(
                        department.Department,
                        department.EmployeeCount,
                        "EGP " + department.AverageSalary.ToString("N0"),
                        "EGP " + department.Payroll.ToString("N0"),
                        share.ToString("N1") + "%"
                    );
                }

                if (departmentGrid.Rows.Count == 0)
                {
                    departmentGrid.Rows.Add(
                        "No departments found",
                        0,
                        "EGP 0",
                        "EGP 0",
                        "0%"
                    );
                }

                // ================= PAYROLL CHART =================

                hiringChart.Series.Clear();

                hiringChart.Legends[0].Enabled = false;

                hiringChart.ChartAreas[0].AxisY.Minimum = 0;

                hiringChart.ChartAreas[0].AxisY.Title =
                    "Monthly payroll (EGP)";

                hiringChart.ChartAreas[0].AxisX.Title =
                    "Department";

                hiringChart.ChartAreas[0].AxisY.LabelStyle.Format =
                    "N0";

                Series payrollSeries =
                    new Series("Monthly Payroll")
                    {
                        ChartType = SeriesChartType.Column,

                        IsValueShownAsLabel = true,

                        LabelFormat = "N0",

                        Font = new Font(
                            "Segoe UI", 8, FontStyle.Bold),

                        Color = blue,

                        ChartArea = "Main"
                    };

                foreach (DepartmentReport department in reportDepartments)
                {
                    payrollSeries.Points.AddXY(
                        department.Department,
                        department.Payroll
                    );
                }

                if (payrollSeries.Points.Count == 0)
                {
                    payrollSeries.Points.AddXY("No data", 0);
                }

                hiringChart.Series.Add(payrollSeries);

                gdiSalaryPanel.Invalidate();

                reportNote.Text =
                    "Report generated: " +
                    DateTime.Now.ToString(
                        "dd MMM yyyy, hh:mm tt") +
                    " | Figures are calculated from current database records.";
            }
            catch (Exception ex)
            {
                reportEmployees = new List<Employee>();
                reportDepartments = new List<DepartmentReport>();

                departmentGrid.Rows.Clear();

                departmentGrid.Rows.Add(
                    "Unable to load database data",
                    0,
                    "EGP 0",
                    "EGP 0",
                    "0%"
                );

                hiringChart.Series.Clear();

                gdiSalaryPanel.Invalidate();

                reportNote.Text =
                    "Reports could not be loaded.";

                MessageBox.Show(
                    "Unable to load report data from the database.\n\n" +
                    ex.Message,
                    "NEXA Database Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        // ================= RESPONSIVE LAYOUT =================

        private void LayoutReportWorkspace()
        {
            if (reportBody == null)
                return;

            int left = pnlSidebar.Width;

            int bodyWidth =
                Math.Max(500, ClientSize.Width - left);

            reportBody.SetBounds(
                left,
                107,
                bodyWidth,
                Math.Max(400, ClientSize.Height - 107)
            );

            int pad = 24;
            int gap = 18;

            int inner = bodyWidth - pad * 2;

            pageTitle.SetBounds(
                pad, 20, inner, 34);

            pageSubtitle.SetBounds(
                pad + 2, 58, Math.Max(180, inner - 320), 24);

            int exportControlsWidth = btnExport.Width + 8 + btnCancelExport.Width;
            btnExport.SetBounds(
                Math.Max(pad, inner + pad - exportControlsWidth),
                24,
                btnExport.Width,
                btnExport.Height
            );

            btnCancelExport.SetBounds(
                btnExport.Right + 8,
                24,
                btnCancelExport.Width,
                btnCancelExport.Height
            );

            exportStatus.SetBounds(pad, 82, inner, 18);
            exportProgressBar.SetBounds(pad, 101, inner, 8);

            int tableTop = 120;

            departmentTitle.SetBounds(
                pad, tableTop, inner, 25);

            int tableHeight = Math.Max(
                150,
                Math.Min(
                    235,
                    (int)(ClientSize.Height * 0.25)
                )
            );

            departmentGrid.SetBounds(
                pad,
                tableTop + 30,
                inner,
                tableHeight
            );

            int chartsTop =
                tableTop + 30 + tableHeight + 24;

            int chartAreaWidth =
                (inner - gap) / 2;

            int chartHeight = Math.Max(
                190,
                reportBody.Height - chartsTop - 60
            );

            if (inner < 760)
            {
                chartAreaWidth = inner;
                chartHeight = 230;
            }

            hiringTitle.SetBounds(
                pad,
                chartsTop,
                chartAreaWidth,
                24
            );

            hiringChart.SetBounds(
                pad,
                chartsTop + 28,
                chartAreaWidth,
                chartHeight
            );

            salaryTitle.SetBounds(
                pad + chartAreaWidth + gap,
                chartsTop,
                chartAreaWidth,
                24
            );

            gdiSalaryPanel.SetBounds(
                pad + chartAreaWidth + gap,
                chartsTop + 28,
                chartAreaWidth,
                chartHeight
            );

            if (inner < 760)
            {
                salaryTitle.SetBounds(
                    pad,
                    chartsTop + chartHeight + 38,
                    inner,
                    24
                );

                gdiSalaryPanel.SetBounds(
                    pad,
                    chartsTop + chartHeight + 66,
                    inner,
                    220
                );
            }

            reportNote.SetBounds(
                pad,
                reportBody.Height - 27,
                inner,
                20
            );
        }

        // ================= GDI+ SALARY CHART =================

        private void DrawGdiSalaryChart(
            object sender,
            PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;

            graphics.SmoothingMode =
                SmoothingMode.AntiAlias;

            graphics.TextRenderingHint =
                TextRenderingHint.ClearTypeGridFit;

            int width = gdiSalaryPanel.ClientSize.Width;
            int height = gdiSalaryPanel.ClientSize.Height;

            graphics.Clear(Color.White);

            using (Font labelFont =
                new Font("Segoe UI", 8.5f))

            using (Font valueFont =
                new Font("Segoe UI", 8f, FontStyle.Bold))

            using (Font emptyFont =
                new Font("Segoe UI", 10f, FontStyle.Italic))

            using (SolidBrush textBrush =
                new SolidBrush(navy))

            using (SolidBrush mutedBrush =
                new SolidBrush(muted))

            using (Pen gridPen =
                new Pen(Color.FromArgb(232, 237, 241), 1))

            using (Pen axisPen =
                new Pen(Color.FromArgb(185, 195, 204), 1))
            {
                var groups = reportDepartments
                    .Select(department => new
                    {
                        Department = department.Department,

                        AverageSalary =
                            (double)department.AverageSalary
                    })
                    .OrderByDescending(
                        item => item.AverageSalary)
                    .ToList();

                if (groups.Count == 0)
                {
                    const string emptyMessage =
                        "No salary data available yet";

                    SizeF messageSize =
                        graphics.MeasureString(
                            emptyMessage, emptyFont);

                    graphics.DrawString(
                        emptyMessage,
                        emptyFont,
                        mutedBrush,
                        Math.Max(
                            12,
                            (width - messageSize.Width) / 2),
                        Math.Max(
                            12,
                            (height - messageSize.Height) / 2)
                    );

                    return;
                }

                int left = 112;
                int right = 75;
                int top = 18;
                int bottom = 34;

                int chartWidth = Math.Max(
                    40,
                    width - left - right);

                int chartHeight = Math.Max(
                    30,
                    height - top - bottom);

                double maxValue = Math.Max(
                    1,
                    groups.Max(
                        item => item.AverageSalary));

                int rowHeight = Math.Max(
                    25,
                    chartHeight / groups.Count);

                int barHeight = Math.Max(
                    10,
                    Math.Min(23, rowHeight - 10));

                for (int tick = 0; tick <= 4; tick++)
                {
                    int x =
                        left + chartWidth * tick / 4;

                    graphics.DrawLine(
                        gridPen,
                        x,
                        top,
                        x,
                        top + chartHeight
                    );

                    string tickText =
                        (maxValue * tick / 4).ToString("N0");

                    SizeF tickSize =
                        graphics.MeasureString(
                            tickText, labelFont);

                    graphics.DrawString(
                        tickText,
                        labelFont,
                        mutedBrush,
                        x - tickSize.Width / 2,
                        top + chartHeight + 7
                    );
                }

                Color[] barColors =
                {
                    Color.FromArgb(35, 105, 145),
                    Color.FromArgb(55, 132, 170),
                    Color.FromArgb(82, 157, 188),
                    Color.FromArgb(112, 178, 202),
                    Color.FromArgb(145, 198, 215)
                };

                for (int i = 0; i < groups.Count; i++)
                {
                    var item = groups[i];

                    int centerY =
                        top +
                        (i * chartHeight / groups.Count) +
                        rowHeight / 2;

                    int barY =
                        centerY - barHeight / 2;

                    int barWidth = (int)(
                        chartWidth *
                        item.AverageSalary /
                        maxValue
                    );

                    barWidth = Math.Max(
                        item.AverageSalary > 0 ? 2 : 0,
                        barWidth
                    );

                    string departmentName =
                        item.Department;

                    SizeF nameSize =
                        graphics.MeasureString(
                            departmentName,
                            labelFont
                        );

                    float nameY =
                        centerY - nameSize.Height / 2;

                    graphics.DrawString(
                        departmentName,
                        labelFont,
                        textBrush,
                        Math.Max(
                            4,
                            left - nameSize.Width - 12),
                        nameY
                    );

                    using (SolidBrush barBrush =
                        new SolidBrush(
                            barColors[i % barColors.Length]))

                    using (Pen barOutline =
                        new Pen(Color.FromArgb(25, navy), 1))
                    {
                        Rectangle barRect =
                            new Rectangle(
                                left,
                                barY,
                                barWidth,
                                barHeight
                            );

                        if (barWidth > 0)
                        {
                            graphics.FillRectangle(
                                barBrush, barRect);

                            graphics.DrawRectangle(
                                barOutline, barRect);
                        }
                    }

                    string valueText =
                        "EGP " +
                        item.AverageSalary.ToString("N0");

                    float valueX = Math.Min(
                        width - right + 5,
                        left + barWidth + 6
                    );

                    graphics.DrawString(
                        valueText,
                        valueFont,
                        textBrush,
                        valueX,
                        centerY -
                        valueFont.GetHeight(graphics) / 2
                    );
                }

                graphics.DrawLine(
                    axisPen,
                    left,
                    top + chartHeight,
                    left + chartWidth,
                    top + chartHeight
                );
            }
        }

        // ================= CSV EXPORT =================
        // The Export Department Report code (all the multithreading of the
        // project) is in the separate file ReportsForm.Multithreading.cs

        // ================= PROFILE MENU =================

        private void CreateProfileMenu()
        {
            profileMenu = new ContextMenuStrip();

            ToolStripMenuItem profile =
                new ToolStripMenuItem("My Profile");

            profile.Click += (s, e) =>
            {
                MessageBox.Show(
                    "Name: " + lblSara.Text +
                    "\nRole: " + lblAdmin.Text,
                    "My Profile",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
            };

            ToolStripMenuItem logout =
                new ToolStripMenuItem("Logout");

            logout.Click += (s, e) => Logout();

            profileMenu.Items.Add(profile);

            profileMenu.Items.Add(
                new ToolStripSeparator());

            profileMenu.Items.Add(logout);
        }

        private void ShowProfileMenu(
            object sender,
            EventArgs e)
        {
            Control control = sender as Control;

            if (control != null &&
                profileMenu != null)
            {
                profileMenu.Show(
                    control,
                    new Point(0, control.Height));
            }
        }

        // ================= NAVIGATION =================

        private void NavigateTo(Form next)
        {
            bool logout = PageNavigation.Open(this, next);

            if (logout)
                PageNavigation.Logout();
        }

        // ================= LOGOUT =================

        private void Logout()
        {
            LogoutRequested = true;
            PageNavigation.Logout();
        }

        // ================= EVENTS =================

        private void MainForm_Load(
            object sender,
            EventArgs e)
        {
            RefreshReports();
        }

        private void btnReports_Click(
            object sender,
            EventArgs e)
        {
            RefreshReports();
        }

        private void picreports_Click(
            object sender,
            EventArgs e)
        {
            RefreshReports();
        }

        private void btnlogout_Click(
            object sender,
            EventArgs e)
        {
            Logout();
        }

        private void pnlheader_Paint(
            object sender,
            PaintEventArgs e)
        {
        }

        private void lblAdmin_Click(
            object sender,
            EventArgs e)
        {
            ShowProfileMenu(sender, e);
        }

        private void lblSalaryChartTitle_Click(
            object sender,
            EventArgs e)
        {
        }

        private void lblEmployeesChartTitle_Click(
            object sender,
            EventArgs e)
        {
        }
    }
}
