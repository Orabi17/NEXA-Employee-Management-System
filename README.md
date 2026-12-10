# NEXA – Employee Management System

**CS 312 Modern Development Tools – Course Project**
C# Windows Forms (.NET Framework 4.7.2) · SQL Server · ADO.NET · Multithreading · TCP Networking

## 1. Problem definition

Small and medium companies often keep employee records in paper files or scattered spreadsheets.
This makes it slow to find an employee, easy to enter wrong or duplicate data, hard to see
payroll per department, and hard to keep the different departments informed when HR data changes.

**NEXA** is a desktop HR system that keeps all employee and department data in one SQL Server
database, validates every entry, records every change in an audit log, gives managers
statistics and charts, and connects the HR head office with the department offices over the
network.

## 2. Requirements

### Functional requirements

| ID | Requirement |
|---|---|
| FR1 | The administrator logs in before using the system. |
| FR2 | The Dashboard shows the total employees, total departments, average salary and charts. |
| FR3 | Add, update and delete employees (name, email, phone, salary, department). |
| FR4 | Add, update and delete departments. A department that still has employees cannot be deleted. |
| FR5 | Search employees by name, ID or email and filter them by department. |
| FR6 | Validate all input: required fields, email format, Egyptian mobile number (`01X` + 8 digits), salary greater than 0, no duplicate email or department name. |
| FR7 | Save every add / update / delete inside a database transaction together with an audit-log row. |
| FR8 | Show reports: a department table, a payroll chart and a GDI+ salary chart. |
| FR9 | Export the department report to a CSV file with a progress bar and a Cancel button. |
| FR10 | Run a TCP server (HR head office) and clients (department terminals). Clients send employee update notices and look up employees. The server confirms, broadcasts announcements and sends database changes to all clients. |

### Non-functional requirements

| ID | Requirement |
|---|---|
| NFR1 | **Usability:** a consistent navy design, a sidebar on every page, clear messages. |
| NFR2 | **Responsiveness:** long operations (report export, network) never freeze the window. |
| NFR3 | **Reliability:** errors are caught and shown to the user; the application does not crash. |
| NFR4 | **Data integrity:** primary / foreign keys, unique and check constraints, transactions with rollback. |
| NFR5 | **Security:** all SQL uses parameters (no SQL injection). |
| NFR6 | **Portability:** the connection string is in `App.config`; the database can be created from the SQL script. |

## 3. Where each rubric component is in the project

| Rubric component | In NEXA |
|---|---|
| Problem Definition & Requirements | Sections 1 and 2 of this README |
| GUI Design & Usability | Login, Dashboard, Employees, Departments, Search, Reports, Server and Client windows; responsive layouts that resize with the window |
| Windows Forms Controls & Event Handling | TextBox, ComboBox, DataGridView, Chart, ProgressBar, ListBox, ContextMenuStrip, CheckBox; Click / KeyDown / CellClick / Resize / Paint / FormClosing events |
| OOP / Code Organization | Model classes (`Employee`, `EmployeeData`), data access (`Database`, `Session`), navigation (`PageNavigation`), one form per page, partial classes (export code in its own file), network UI helpers (`NetworkUi`) — see section 4 |
| Database Design & Connectivity | `Database/NEXA_Database.sql` and `.bak` (3 related tables with keys and constraints), ADO.NET with `Microsoft.Data.SqlClient` |
| CRUD + Search + Filtering + Validation | `EmployeesForm`, `DepartmentsForm`, `formSearchFilter`; `ValidateEmployeeInput` |
| Exception Handling & Reliability | `try/catch/finally` around every database, file and network operation; `SqlException` numbers 2627/2601 (duplicate) and 547 (foreign key); transactions with rollback |
| GDI+ / Graphics / Visualization | `ReportsForm.cs` → `DrawGdiSalaryChart` |
| Multithreading / Async Feature | `ReportsForm.Multithreading.cs` (Export Department Report) |
| Networking / Client-Server Feature | `NetworkServerForm.cs`, `NetworkClientForm.cs` |
| Reports / Statistics / Charts | Dashboard cards and charts, Reports page, CSV export |
| Testing & Application Quality | `TESTING.md` (test cases for every module) |
| Documentation | This README, `TESTING.md`, comments in the code |
| Presentation & Demo | Section 10 (demo script) |

## 4. Project structure

| File | Purpose |
|---|---|
| `Program.cs` | Starts the app (`NEXA.exe /client` opens only the network client) |
| `LoginForm.cs` | Login |
| `NEXA DASHBOARD.cs` | Dashboard: totals and charts, navigation, Network Center |
| `EmployeesForm.cs` | Employees CRUD, validation, transactions, DataGridView binding |
| `DepartmentsForm.cs` | Departments CRUD, transactions, rollback demo |
| `formSearchFilter.cs` | Search and filter |
| `ReportsForm.cs` | Reports page, charts, GDI+ chart |
| `ReportsForm.Multithreading.cs` | **All the multithreading:** the Export Department Report button |
| `NetworkServerForm.cs` | **TCP server** (HR head office) |
| `NetworkClientForm.cs` | **TCP client** (department terminal) |
| `NetworkUi.cs` | Shared look of the two network windows |
| `Database.cs` | Connection string, shared data loading, employee lookup for the server, `Session` |
| `Employeedata.cs` | `Employee` and `Department` model classes |
| `PageNavigation.cs` | Opening pages and logout |
| `Database/NEXA_Database.sql`, `.bak` | Database script and backup |
| `TESTING.md` | Test cases |

## 5. Build and run

1. Install **SQL Server** (Express or Developer) and **SSMS**. Connect to `localhost` with Windows Authentication.
2. Set up the database (see below).
3. Open `NEXA.sln` in **Visual Studio 2019/2022**. NuGet restores `Microsoft.Data.SqlClient` automatically (internet needed the first time).
4. Build → **Build Solution**, then press **F5**.
5. Log in with **youssef / 0000**.

The connection string is stored once in `App.config` (`NEXAConnection`):

```
Server=localhost;Database=NEXA;Integrated Security=True;TrustServerCertificate=True
```

Change `Server=` if your SQL Server instance has another name (for example `localhost\SQLEXPRESS`).

## 6. Database setup

- **Option A:** restore `Database/NEXA_Database.bak` in SSMS as database **NEXA**.
- **Option B:** run `Database/NEXA_Database.sql` in SSMS on `localhost`. It creates the whole database with sample data on a new machine.

The app creates the `AuditLog` table by itself if it is missing.

| Table | Key points |
|---|---|
| Departments | PK `DepartmentID`, unique `DepartmentName` |
| Employees | PK `EmployeeID`, FK `DepartmentID → Departments`, unique `Email`, `Salary > 0` |
| AuditLog | one row written inside every Add / Update / Delete transaction |

## 7. Network: starting the server

1. Run NEXA and log in.
2. On the Dashboard click **Network Center** (sidebar) or the notification bell.
3. Port defaults to **5055**. Tick **Allow LAN clients** only if clients on other PCs must connect.
4. Click **Start server**. The status changes to *Listening* and the log shows `Server started`.

The server window is modeless: you can keep using the Employees and Departments pages, and their saved changes are broadcast to all clients.

### Connecting a client

Use any of these:

- In the server window click **Open client window** (a client window inside the same app), or
- **Launch client app** (a separate process), or
- run `NEXA.exe /client` from `bin\Debug` (no database login needed).

Then in the client:

1. Enter a **name** (for example `Finance Desk`).
2. **Server address:** `127.0.0.1` on the same PC, or the server PC's IPv4 address shown in the server window when *Allow LAN clients* is ticked.
3. **Port:** `5055` (the same as the server).
4. Click **Connect**.
5. Choose **Employee update notice** or **Employee lookup (ID or name)**, type the text and press **Send** (or Enter).

Open **two or more clients** to test multi-client handling.

### IP address and port configuration

| Setting | Value |
|---|---|
| Protocol | TCP |
| Default port | 5055 (any free port from 1024 to 65535) |
| Same PC | `127.0.0.1` (loopback). Server listens on `IPAddress.Loopback`. |
| Other PCs on the same network | Tick *Allow LAN clients*. The server listens on `IPAddress.Any`, and clients use the server PC's IPv4 address shown in the server window. Allow `NEXA.exe` through Windows Firewall when asked. |

## 8. Multithreading and asynchronous programming (Lab 11)

All the multithreading is in **one file: `ReportsForm.Multithreading.cs`**, behind the
**Export Department Report** button on the Reports page.

| Feature | Code |
|---|---|
| **Background work with `Task.Run` + `async` / `await`**: the employees are read from SQL Server away from the UI thread | `await Task.Run(() => LoadEmployeesFromDatabase(), token)` |
| **Two Tasks at the same time**: each one processes half of the employees, then `await Task.WhenAll(task1, task2)` | `CalculateDepartmentsAsync()` |
| **Synchronization / race-condition prevention**: both Tasks update the same dictionary and counter inside `lock (_totalsLock)` | `AddEmployees()` |
| **Thread-safe GUI updates + progress**: `Progress<int>` created on the UI thread moves the `ProgressBar` and the status label | `ExportDepartmentReport()` |
| **Cancellation**: `CancellationTokenSource`, `Cancel()`, `ThrowIfCancellationRequested()`, `catch (OperationCanceledException)`; no file is saved and the export can be started again | `CancelExport_Click()`, `AddEmployees()` |
| **Exception handling**: cancel and real errors are caught separately; `finally` restores the buttons and disposes the token | `ExportDepartmentReport()` |
| **Responsive GUI**: no `Thread.Sleep`, `.Wait()` or `.Result` on the UI thread; the file is written with `WriteAsync` | whole file |

`ExportDelayMs` adds a small pause per employee (on the worker threads only) so the progress bar
and the Cancel button can be seen during the demo. Set it to `0` to export at full speed.

## 9. Network application features (Labs 12 & 13)

The network code follows the structure of Lab 13 and is kept in two forms:

- **`NetworkServerForm.cs`**: the server application
- **`NetworkClientForm.cs`**: the client application

| Requirement | Implementation |
|---|---|
| TCP server | `TcpListener`, `Start()`, `AcceptTcpClientAsync()` in an accept loop, `Stop()` |
| TCP client | `TcpClient`, `ConnectAsync()`, `GetStream()`, `Close()` |
| Data transmission | `NetworkStream.ReadAsync()` / `WriteAsync()` with `byte[]` buffers; `Encoding.UTF8.GetBytes()` / `GetString()` |
| Message format | One line per message: `TYPE|text` ending with `\n` (message framing). Client → server: `HELLO`, `UPDATE`, `LOOKUP`. Server → client: `INFO`, `RESULT`, `ERROR`, `NOTICE`, `ANNOUNCE`, `SHUTDOWN`. |
| Bidirectional, continuous communication | One connection per session, with a receive loop on both sides |
| Multi-client server | Each client is handled by its own Task (`Task.Run(() => HandleClientAsync(...))`) |
| Connected-client synchronization | `List<ConnectedClient>` protected by `lock (_clientsLock)`; `GetClientsSnapshot()` copies the list before broadcasting |
| Server responses / broadcast | Confirmation (`INFO`), database lookup (`RESULT`), `NOTICE` broadcast of updates, HR announcements, and automatic notices after Employees/Departments changes (`NetworkServerForm.NotifyClients`) |
| Thread-safe GUI | `LogServer`, `RefreshClientList`, `AddClientMessage` and `DisconnectClient` use `InvokeRequired` / `Invoke()` |
| Graceful shutdown | The server sends `SHUTDOWN`, then cancels the token, stops the listener and closes all clients. It can be restarted and clients can reconnect. Closing a window closes its connections. |
| Validation and errors | Empty name or address, invalid port, empty message, sending while disconnected, starting twice, connecting twice; `SocketException`, `IOException`, `ObjectDisposedException` and `OperationCanceledException` are handled |

## 10. Demo script (presentation)

1. Log in → Dashboard → **Network Center** → **Start server** (port 5055).
2. Click **Launch client app** twice. Connect the clients as `Finance Desk` and `IT Desk`. Both appear in the server's client list.
3. Finance sends an update → Finance gets the confirmation "Server received your update", and **both** clients receive the `[Update]` broadcast.
4. IT switches to **Employee lookup** and sends `1` or a name → the server queries SQL Server and replies with the employee record.
5. Type an HR announcement in the server and **Broadcast** → both clients receive it.
6. Go to **Employees**, add or update an employee → both clients receive an automatic *NEXA Database* announcement.
7. Disconnect IT → Finance keeps working. Select a client in the server list and use **Disconnect selected client**.
8. Try a wrong port, or connect while the server is stopped → a clear error message, no crash.
9. **Stop server** → clients show *server shut down*. **Start server** again and reconnect.
10. Reports → **Export Department Report** → watch the progress bar, try **Cancel**, then export again.

## 11. Testing

`TESTING.md` lists the test cases for every module (login, employees, departments, search,
reports, export, network) with the expected result of each one.

