# NEXA – Test Cases

Run every test before the demo and tick the **Result** column.
Setup: SQL Server running, the **NEXA** database created (`Database/NEXA_Database.sql`), the app started from Visual Studio (F5).

## 1. Login

| ID | Steps | Expected result | Result |
|---|---|---|---|
| L1 | Enter `youssef` / `0000`, press Login | The Dashboard opens | ☐ |
| L2 | Enter a wrong password | "The password you entered is incorrect." | ☐ |
| L3 | Leave the username empty, press Login | "Please enter your username." | ☐ |

## 2. Dashboard

| ID | Steps | Expected result | Result |
|---|---|---|---|
| D1 | Open the Dashboard | Total employees, total departments and average salary match the database | ☐ |
| D2 | Resize / maximize the window | Cards and charts rearrange and stay readable | ☐ |
| D3 | Click every sidebar button | Each page opens; Logout returns to Login | ☐ |

## 3. Employees (CRUD + validation)

| ID | Steps | Expected result | Result |
|---|---|---|---|
| E1 | Add an employee with valid data | "Employee saved to database successfully!", the row appears in the grid, an AuditLog row is written | ☐ |
| E2 | Add with an empty name, or a name with numbers | "Please enter a valid employee name." / "Name must contain Arabic or English letters…" | ☐ |
| E3 | Add with email `abc` | "Please enter a valid email address." | ☐ |
| E4 | Add with phone `0123` | "Phone must contain exactly 11 digits and start with 010, 011, 012, or 015." | ☐ |
| E5 | Add with salary `0` or `-5` or `abc` | "Salary must be a valid positive number." | ☐ |
| E6 | Add with an email that already exists | "This email is already used by another employee.", nothing saved | ☐ |
| E7 | Select a row, change the salary, Update | "Employee updated successfully!", grid shows the new salary | ☐ |
| E8 | Select a row, Delete, confirm | "Employee deleted successfully!", row removed | ☐ |
| E9 | Update / Delete without selecting a row | "Please select an employee from the table first." | ☐ |

## 4. Departments (CRUD + transaction rollback)

| ID | Steps | Expected result | Result |
|---|---|---|---|
| P1 | Add a new department | "Department added successfully!" | ☐ |
| P2 | Add a department name that already exists | "Department already exists." | ☐ |
| P3 | Rename a department | Name updated in the grid | ☐ |
| P4 | Delete a department that still has employees | "Cannot delete… The transaction was rolled back" – nothing changed | ☐ |
| P5 | Delete an empty department | Department removed | ☐ |

## 5. Search & filter

| ID | Steps | Expected result | Result |
|---|---|---|---|
| S1 | Search by name with part of a name | Only matching employees are shown | ☐ |
| S2 | Search by ID / Email | Only the matching employee is shown | ☐ |
| S3 | Choose a department in the filter | Only that department's employees are shown | ☐ |
| S4 | Press Clear | All employees are shown again | ☐ |

## 6. Reports, charts and GDI+

| ID | Steps | Expected result | Result |
|---|---|---|---|
| R1 | Open Reports | Department table, payroll chart and the GDI+ salary chart are drawn | ☐ |
| R2 | Resize the window | The charts are redrawn correctly | ☐ |

## 7. Multithreading – Export Department Report

| ID | Steps | Expected result | Result |
|---|---|---|---|
| T1 | Click Export, choose a file | ProgressBar and status move from 0 to 100 %, "Completed – report saved." | ☐ |
| T2 | Open the CSV file | One row per department; totals match the Reports table | ☐ |
| T3 | During the export, move the window and click the sidebar | The window stays responsive (no "Not Responding") | ☐ |
| T4 | Start an export and press Cancel | "Cancelled – no file was saved.", ProgressBar back to 0 | ☐ |
| T5 | After a cancel, export again | Works normally (new token) | ☐ |
| T6 | While exporting, look at the Export button | Disabled until the export ends (no double export) | ☐ |
| T7 | Stop SQL Server, then Export | "Unable to export the report" message, buttons restored, no crash | ☐ |

## 8. Networking – client / server

| ID | Steps | Expected result | Result |
|---|---|---|---|
| N1 | Network Center → Start server (port 5055) | "● Listening…", log: "Server started" | ☐ |
| N2 | Start server again while running / use port `80` or `abc` | Validation message | ☐ |
| N3 | Start a second server on the same port (another NEXA) | "Port may already be in use" message | ☐ |
| N4 | Launch client app twice, connect as `Finance Desk` and `IT Desk` | Both appear in "Connected clients: 2" | ☐ |
| N5 | Finance sends an update | Finance: "Server received your update"; both clients get `[Update]` | ☐ |
| N6 | IT sends lookup `1` (or a name) | IT receives the employee data from the database | ☐ |
| N7 | Server broadcasts an announcement | Both clients receive `[Announcement]` | ☐ |
| N8 | Add / update an employee in Employees while the server runs | Both clients receive "NEXA Database: …" | ☐ |
| N9 | IT presses Disconnect | Server log "IT Desk disconnected", Finance keeps working | ☐ |
| N10 | Select Finance in the server list → Disconnect selected client | Finance shows "The server closed the connection" | ☐ |
| N11 | Client: Connect while the server is stopped | "Could not connect…" message, no crash | ☐ |
| N12 | Client: empty name / empty address / port `abc` / Send while disconnected / empty message | Validation message for each case | ☐ |
| N13 | Stop server while clients are connected | Clients show "The server is shutting down." and "Disconnected." | ☐ |
| N14 | Start the server again, clients Connect again | Works (server restart + reconnect) | ☐ |
| N15 | Close the server window while clients are connected | Clients are disconnected, no error | ☐ |
| N16 | While connected, move both windows and type | Windows stay responsive | ☐ |
| N17 | (Optional) Tick Allow LAN clients, connect from another PC on the same Wi-Fi using the IP shown | Works (allow NEXA through Windows Firewall) | ☐ |
