# NEXA – Employee Management System

**A Windows desktop application for managing employees, departments and HR communication**

Course project for **Modern Development Tools (CS312)** at **Misr University for Science & Technology**, built with **C#, Windows Forms and .NET Framework 4.7.2**.

**Project status: final integrated version.** One application combines ADO.NET database access with transactions and an audit log, data binding, search and filtering, charts and GDI+ graphics, a multithreaded CSV export, and a TCP server that serves multiple department clients.

[Project overview](#project-overview) · [Features](#features) · [Getting started](#getting-started) · [Architecture](#architecture) · [Database](#database) · [Background work and networking](#background-work-and-networking) · [Verification](#verification) · [Documentation](#documentation)

![NEXA dashboard](docs/screenshots/02-dashboard.jpg)

## Project overview

### Project name

**NEXA – Employee Management System**

### Project description

NEXA is a Windows Forms desktop application for managing a company's employees and departments, backed by a SQL Server database. An administrator signs in, sees live totals and charts on a dashboard, adds, updates and deletes employees and departments with full validation and transactions, searches and filters employees, views reports with a GDI+ chart, and exports a department report in the background. A built-in TCP server (the HR head office) connects to department terminals (TCP clients) that send update notices, look up employees and receive announcements and live database-change notices.

### Problem definition

Small and medium companies often keep employee records in paper files or scattered spreadsheets. Finding an employee is slow, wrong or duplicate data is easy to enter, payroll per department is hard to see, and department offices are not told when HR data changes.

NEXA keeps all employee and department data in one SQL Server database, validates every entry, records every change in an audit log, gives managers statistics and charts, and connects the HR head office with department offices over TCP.

### Objectives

1. Store all employee and department data in one relational database protected by keys and constraints.
2. Provide CRUD, search and filtering with full input validation, so wrong or duplicate data cannot be saved.
3. Run every add, update and delete in a SQL transaction with an audit-log row, rolling back on failure.
4. Give managers statistics, reports and charts, including a custom GDI+ chart and a CSV export.
5. Keep the interface responsive during long work with `async`/`await`, `Task.Run`, progress reporting and cancellation.
6. Connect the HR head office with department offices so changes and announcements reach every office immediately.

### Target users and main actors

| Actor | Role in NEXA |
|---|---|
| HR Administrator | Signs in, manages employees and departments, searches, views reports and exports the department report |
| HR Head Office (server operator) | Starts and stops the TCP server from **Network Center**, broadcasts announcements and manages connected clients |
| Department terminal user (client) | Runs the client window (`NEXA.exe /client`, no database sign-in), sends update notices and employee lookups, receives announcements |
| SQL Server | Stores Departments, Employees and AuditLog and enforces their constraints |

### Main functional requirements

| ID | Requirement |
|---|---|
| FR1 | The administrator signs in before using the system, with clear messages for empty or wrong values. |
| FR2 | The dashboard shows total employees, total departments, average salary, an employees-per-department bar chart and a distribution doughnut chart. |
| FR3 | Add, update and delete employees (first and last name, email, phone, salary, department). |
| FR4 | Add, update and delete departments. A department that still has employees cannot be deleted, and the transaction rolls back. |
| FR5 | Search employees by name, ID or email and filter them by department. |
| FR6 | Validate input: required fields, names in Arabic or English letters, email format, Egyptian mobile numbers (`010`, `011`, `012`, `015` + 8 digits), salary above 0, no duplicate email or department name. |
| FR7 | Save every add, update and delete inside a transaction together with an AuditLog row. |
| FR8 | Show reports: department statistics, a monthly payroll chart and a GDI+ average-salary chart. |
| FR9 | Export the department report to CSV with a progress bar and a Cancel button, without freezing the window. |
| FR10 | Run a TCP server and multiple TCP clients. Clients send update notices and employee lookups; the server replies, broadcasts announcements and pushes database changes to every client. |

## Features

| Area | Implemented functionality |
|---|---|
| Sign-in | Username and password check, show/hide password, Enter-key navigation, session header on every page |
| Dashboard | Total employees, total departments and average salary cards; bar and doughnut charts; sidebar navigation |
| Employees | Create, read, update and delete with validation, transactions, audit log and `DataGridView` data binding |
| Departments | Create, read, update and delete with transactions; deleting a department that still has employees rolls back |
| Search and filters | Search by name, ID or email; department filter; clear and Enter-to-search |
| Reports and GDI+ | Department statistics, monthly payroll chart and a hand-drawn GDI+ average-salary chart |
| CSV export | Department report exported on background tasks with progress and cancellation |
| TCP communication | Persistent connections, multiple simultaneous clients, update notices, employee lookups and server broadcasts |
| Database notifications | Every saved employee or department change is broadcast to all connected clients |
| Error handling | Database, file and network errors are caught and shown; duplicate-key and foreign-key errors get specific messages |

## Technology

| Component | Implementation |
|---|---|
| Desktop | C#, .NET Framework 4.7.2, Windows Forms |
| Data | SQL Server (Express or Developer) and `Microsoft.Data.SqlClient` 5.2.2 |
| Data access | ADO.NET, typed parameters and explicit SQL transactions |
| Charts | `System.Windows.Forms.DataVisualization.Charting` |
| Graphics | GDI+ through `System.Drawing` and a `Paint` event handler |
| Background work | `Task.Run`, `async/await`, `Task.WhenAll`, `Progress<int>` and `CancellationToken` |
| Networking | `TcpListener`, `TcpClient`, `NetworkStream` and UTF-8 messages |
| Synchronization | `lock`, `InvokeRequired` and `Invoke` |
| Configuration | `App.config` connection string read through `ConfigurationManager` |

## Getting started

### Requirements

- Windows 10 or Windows 11.
- Visual Studio 2019 or 2022 with the **.NET desktop development** workload (.NET Framework 4.7.2 targeting pack).
- SQL Server Express or Developer, and SQL Server Management Studio (SSMS).
- Internet access to restore NuGet packages on the first build.

### Clone, build and run

```powershell
git clone https://github.com/Orabi17/NEXA-Employee-Management-System.git
cd NEXA-Employee-Management-System
sqlcmd -S localhost -E -i Database\NEXA_Database.sql
```

Then open `NEXA.sln` in Visual Studio, choose **Build → Build Solution** and press **F5**. NuGet restores `Microsoft.Data.SqlClient` automatically. If `sqlcmd` is not available, run `Database\NEXA_Database.sql` in SSMS instead (see [Database](#database)).

### First use

1. Sign in with username **`youssef`** and password **`0000`**.
2. Review the dashboard totals and charts.
3. Open **Employees** and add, update or delete an employee; open **Departments** to manage departments.
4. Use **Search** to find employees by name, ID or email and filter by department.
5. Open **Reports** to see the charts, then choose **Export Department Report**.
6. Choose **Network Center** to start the TCP server and connect clients.

## Architecture

```mermaid
flowchart TD
    Entry[Program] -->|default| Login[LoginForm]
    Entry -->|/client| Client[NetworkClientForm]
    Login --> Session[Session]
    Session --> Nav[PageNavigation]
    Nav --> Pages[MainForm, EmployeesForm, DepartmentsForm, formSearchFilter, ReportsForm]
    Pages --> Data[Database class]
    Data --> SQL[(SQL Server: NEXA)]
    Pages --> Export[ReportsForm.Multithreading]
    Export --> File[CSV File]
    Pages --> Server[NetworkServerForm]
    Server <--> Client
    Server --> Data
```

The application separates page forms from the model classes, the shared data-access class and the network windows. Each page is its own form, opened through `PageNavigation`, which keeps one active page and disposes the previous one. The multithreaded export lives in a partial class of `ReportsForm`, and both network windows share their styling through `NetworkUi`.

```text
NEXA.sln                          Visual Studio solution
NEXA.csproj                       Project (.NET Framework 4.7.2)
App.config                        Connection string "NEXAConnection"
Program.cs                        Entry point; "NEXA.exe /client" opens only the client
LoginForm.cs                      Sign-in
NEXA DASHBOARD.cs                 Dashboard (class MainForm)
EmployeesForm.cs                  Employees CRUD, validation, transactions, data binding
DepartmentsForm.cs                Departments CRUD, transactions, rollback
formSearchFilter.cs               Search and filtering
ReportsForm.cs                    Reports, charts and GDI+ chart
ReportsForm.Multithreading.cs     Background CSV export
NetworkServerForm.cs              TCP server (HR head office)
NetworkClientForm.cs              TCP client (department terminal)
NetworkUi.cs                      Shared network window styling, local IPv4 addresses
Database.cs                       ADO.NET helpers, audit log, async lookup, Session
Employeedata.cs                   Employee and Department models
PageNavigation.cs                 Page navigation and sign-out
Database/
  NEXA_Database.sql               Database, tables, constraints and sample data
  NEXA_Database.bak               Database backup
Resources/                        Icons used by the forms
docs/screenshots/                 Application screenshots used in this README
TESTING.md                        Test cases for every module
```

### OOP and code organization

- **Models:** `Employee` and `EmployeeData.Department` in `Employeedata.cs`.
- **Data access:** the static `Database` class holds the connection string, `WriteAuditLog`, `EnsureSchema`, `LoadSharedData`, `LookupEmployeeAsync` and SQL error helpers. `Session` holds the signed-in user.
- **Navigation:** `PageNavigation`.
- **Forms:** one form per page, partial classes for `ReportsForm`, shared helper `NetworkUi`.

## Database

Data is stored in the **NEXA** database on SQL Server. The connection string is defined once in `App.config` under the name `NEXAConnection`:

```text
Server=localhost;Database=NEXA;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=30
```

It uses Windows Authentication on the default instance. If your instance has another name, change `Server=` (for example `Server=localhost\SQLEXPRESS`).

| Table | Purpose and constraints |
|---|---|
| `Departments` | Department ID (identity, primary key), unique name and description |
| `Employees` | Employee ID (identity, primary key), names, unique email, phone, salary with `CHECK (Salary > 0)`, foreign key to `Departments` |
| `AuditLog` | One row per add, update or delete: action type, text, user name and timestamp (default `SYSDATETIME()`) |

```mermaid
erDiagram
    Departments ||--o{ Employees : contains
    Departments {
        int DepartmentID PK
        nvarchar DepartmentName "unique"
        nvarchar Description
    }
    Employees {
        int EmployeeID PK
        nvarchar FirstName
        nvarchar LastName
        nvarchar Email "unique"
        nvarchar Phone
        decimal Salary "check > 0"
        int DepartmentID FK
    }
    AuditLog {
        int LogID PK
        nvarchar ActionType
        nvarchar ActionText
        nvarchar UserName
        datetime2 LogDate
    }
```

Every add, update and delete runs in a `SqlTransaction` that also writes an `AuditLog` row on the same connection. A failure calls `Rollback()`, so the change and its audit row are both undone. Deleting a department that still has employees fails on the foreign key (SQL error 547) and rolls back; duplicate emails or department names (errors 2627 and 2601) show a specific message.

### ADO.NET and CRUD

| API | Actual use |
|---|---|
| `SqlConnection`, `SqlCommand` | Connections and parameterized commands on every page |
| `ExecuteNonQuery` | Inserts, updates, deletes, audit rows and creating `AuditLog` if missing |
| `ExecuteScalar` | Duplicate-email and duplicate-department checks |
| `SqlDataReader` | Dashboard data, report statistics, export data and server lookups |
| `SqlDataAdapter`, `DataTable` | Employee grid and department combo box data binding |
| `SqlTransaction` | Consistent data changes with an audit row and rollback |
| `OpenAsync`, `ExecuteReaderAsync`, `ReadAsync` | Server-side employee lookups for TCP clients |

All commands pass input through typed parameters, and `using` statements release connections, commands and readers.

### SQL files and setup

| File in `Database/` | Responsibility |
|---|---|
| `NEXA_Database.sql` | Creates the NEXA database, tables, constraints and sample data (5 departments, 5 employees). Safe to run more than once. |
| `NEXA_Database.bak` | Backup of the database for restoring in SSMS |

**Option A (recommended):** run `NEXA_Database.sql` in SSMS, or with `sqlcmd` as shown above, against the same server as `App.config`.

**Option B:** restore `NEXA_Database.bak` in SSMS as **NEXA**, then run `NEXA_Database.sql` once to add the AuditLog table and the unique email constraint. A backup restores only on the same or a newer SQL Server version than the one that created it; if the restore fails, use Option A.

The application also creates the `AuditLog` table on first use if it is missing.

## Background work and networking

### Multithreading and asynchronous programming: CSV export

**Export Department Report** on the Reports page (`ReportsForm.Multithreading.cs`) reads the employees on a worker thread with `await Task.Run(...)`, then splits them into two halves processed by two tasks awaited with `Task.WhenAll`. Both tasks update a shared dictionary and counter only inside `lock (_totalsLock)`.

A `Progress<int>` created on the UI thread moves the progress bar and status label. **Cancel** triggers a `CancellationTokenSource`; the workers call `ThrowIfCancellationRequested()`, no file is saved, and the export can start again. Cancellation and real errors are caught separately, and `finally` restores the buttons. The file is written with `WriteAsync`. A delay of 80 ms per employee (`ExportDelayMs`, worker threads only) makes progress and cancellation visible in a demonstration; set it to `0` for full speed.

Asynchronous programming is also used throughout the network module: the server's `AcceptTcpClientAsync` loop and one task per client, `ReadAsync` and `WriteAsync` on every connection, the client's `ConnectAsync`, and fully asynchronous SQL lookups for clients (`OpenAsync`, `ExecuteReaderAsync`, `ReadAsync` in `Database.LookupEmployeeAsync`). Both windows stay responsive while connecting, waiting and transferring data.

### TCP server and multiple clients

The server (`NetworkServerForm.cs`) awaits `AcceptTcpClientAsync` in a loop and starts a separate task for each client. Receive loops stay active for the whole session on both sides.

- One UTF-8 line per message in the form `TYPE|text`, ending with `\n`.
- Client to server: `HELLO`, `UPDATE`, `LOOKUP`. Server to client: `INFO`, `RESULT`, `ERROR`, `NOTICE`, `ANNOUNCE`, `SHUTDOWN`.
- A `lock` protects the connected-client list; broadcasts use a copy of the list.
- `InvokeRequired` and `Invoke` move background events to the UI thread.
- An update notice is confirmed to the sender and broadcast to every client. A lookup queries SQL Server asynchronously and returns the matching employees.
- Saved changes on the Employees and Departments pages are broadcast automatically through `NetworkServerForm.NotifyClients`.
- **Stop server** sends `SHUTDOWN`, cancels the token, stops the listener and closes all clients; the server can be restarted and clients can reconnect.

### IP address and port configuration

| Setting | Value |
|---|---|
| Protocol | TCP |
| Default port | `5055`; server and client accept any port from 1024 to 65535 and must match |
| Same computer | Server listens on `IPAddress.Loopback`; clients connect to `127.0.0.1` |
| Other computers on the LAN | Tick **Allow LAN clients** before starting; the server listens on `IPAddress.Any` and shows its IPv4 address. Clients use that address. Allow `NEXA.exe` through Windows Firewall. |
| Where it is set | In the server and client windows at run time, not in `App.config` |

### Server startup

1. Run NEXA (F5) and sign in.
2. Choose **Network Center** in the dashboard sidebar (or the notification bell).
3. Keep port `5055`, or enter another port from 1024 to 65535. Tick **Allow LAN clients** only for clients on other computers.
4. Choose **Start server**. The status changes to *Listening* and shows the address clients should use, and the log shows `Server started`.

The server window is modeless, so the Employees and Departments pages stay usable while it runs.

### Client connection

1. Open a client with **Open client window** or **Launch client app** in the server window, or run `NEXA.exe /client` from `bin\Debug` (no database sign-in needed).
2. Enter a client name, for example `Finance Desk`.
3. Enter the server address: `127.0.0.1` on the same computer, or the server's IPv4 address shown in the server window on a LAN.
4. Enter the same port as the server (default `5055`) and choose **Connect**.
5. Choose **Employee update notice** or **Employee lookup (ID or name)**, type the text and choose **Send** (or press Enter).

### Run a two-client demonstration

1. Sign in and choose **Network Center** on the dashboard. Start the server on port `5055`.
2. Choose **Launch client app** (or **Open client window**) twice. Connect the clients as `Finance Desk` and `IT Desk` to `127.0.0.1` and the same port.
3. Send an **Employee update notice** from Finance; Finance receives the confirmation and both clients receive the broadcast.
4. Send an **Employee lookup** from IT with an ID such as `1` or a name; the server returns the record from SQL Server.
5. Type an announcement in the server and choose **Broadcast to all**.
6. Add or update an employee on the **Employees** page and watch both clients receive the notice.
7. Disconnect one client while the other continues, then stop and restart the server and reconnect.

## Verification

`TESTING.md` contains **50 test cases** covering sign-in, dashboard, employees, departments, search, reports and GDI+, the multithreaded export, and the TCP client and server, each with its expected result and a Result column for the team to tick.

| Test group | Cases |
|---|---|
| Sign-in and dashboard | L1–L3, D1–D3 |
| Employees CRUD and validation | E1–E9 |
| Departments and rollback | P1–P5 |
| Search and filtering | S1–S4 |
| Reports, charts and GDI+ | R1–R2 |
| Multithreading and CSV export | T1–T7 |
| Networking client and server | N1–N17 |

## Application screenshots

The dashboard appears at the top of this README.

**Sign-in**

![Sign-in](docs/screenshots/01-login.jpg)

**Employee management**

![Employee management](docs/screenshots/03-employees.jpg)

**Department management**

![Department management](docs/screenshots/04-departments.jpg)

**Search and filtering**

![Search and filtering](docs/screenshots/05-search-filter.jpg)

**Reports, charts and GDI+ graphics**

![Reports, charts and GDI+ graphics](docs/screenshots/06-reports.jpg)

**Network Center: TCP server (HR Head Office)**

![Network Center TCP server](docs/screenshots/07-network-server.jpg)

## Operating scope

This release completes the defined course functionality. Sign-in uses a single built-in administrator account. TCP communication is plain text intended for the same computer or a trusted private LAN, without TLS or client authentication. The CSV export and all network operations run in the background; other database operations run on the UI thread and are short.

## Documentation

| Reference | Content |
|---|---|
| [README.md](README.md) | Problem definition, requirements, setup, architecture, database, multithreading and networking |
| [TESTING.md](TESTING.md) | Test cases and expected results for every module |
| [Database/NEXA_Database.sql](Database/NEXA_Database.sql) | Database creation script and sample data |
