/* =========================================================
   NEXA Employee Management System - Database Script
   CS 312 (Lab 9 / Lab 10 / Course Project database module)

   Safe to run more than once:
   - On a NEW machine it creates the database, tables and sample data.
   - On the EXISTING NEXA database (restored from NEXA_Database.bak)
     it only adds what is missing: the AuditLog table and the
     UNIQUE constraint on Employees.Email. Existing data is kept.
   ========================================================= */

IF DB_ID(N'NEXA') IS NULL
    CREATE DATABASE NEXA;
GO

USE NEXA;
GO

/* ---------- Departments ---------- */
IF OBJECT_ID(N'dbo.Departments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Departments
    (
        DepartmentID   INT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_Departments PRIMARY KEY,
        DepartmentName NVARCHAR(100) NOT NULL
            CONSTRAINT UQ_Departments_Name UNIQUE,
        Description    NVARCHAR(255) NULL
    );
END
GO

/* ---------- Employees ---------- */
IF OBJECT_ID(N'dbo.Employees', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Employees
    (
        EmployeeID   INT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_Employees PRIMARY KEY,
        FirstName    NVARCHAR(50)  NOT NULL,
        LastName     NVARCHAR(50)  NULL,
        Email        NVARCHAR(100) NOT NULL,
        Phone        NVARCHAR(20)  NOT NULL,
        Salary       DECIMAL(18,2) NOT NULL
            CONSTRAINT CK_Employees_Salary CHECK (Salary > 0),
        DepartmentID INT NOT NULL
            CONSTRAINT FK_Employees_Departments
            FOREIGN KEY REFERENCES dbo.Departments(DepartmentID)
    );
END
GO

/* ---------- Email must be unique ---------- */
IF NOT EXISTS (
        SELECT 1 FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.Employees')
          AND is_unique = 1
          AND name = N'UQ_Employees_Email')
BEGIN
    IF EXISTS (SELECT Email FROM dbo.Employees GROUP BY Email HAVING COUNT(*) > 1)
        PRINT 'WARNING: duplicate emails exist. Fix them, then run this script again to add UQ_Employees_Email.';
    ELSE
        ALTER TABLE dbo.Employees
            ADD CONSTRAINT UQ_Employees_Email UNIQUE (Email);
END
GO

/* ---------- AuditLog (used by the transactions, Lab 10) ---------- */
IF OBJECT_ID(N'dbo.AuditLog', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditLog
    (
        LogID      INT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_AuditLog PRIMARY KEY,
        ActionType NVARCHAR(20)  NOT NULL,   -- INSERT / UPDATE / DELETE
        ActionText NVARCHAR(400) NOT NULL,
        UserName   NVARCHAR(50)  NULL,
        LogDate    DATETIME2     NOT NULL
            CONSTRAINT DF_AuditLog_LogDate DEFAULT SYSDATETIME()
    );
END
GO

/* ---------- Sample data (only when the tables are empty) ---------- */
IF NOT EXISTS (SELECT 1 FROM dbo.Departments)
BEGIN
    INSERT INTO dbo.Departments (DepartmentName, Description) VALUES
        (N'IT',              N'Information technology and support'),
        (N'HR',              N'Human resources and recruitment'),
        (N'Finance',         N'Accounting and payroll'),
        (N'Marketing',       N'Marketing and social media'),
        (N'Sales',           N'Sales and customer relations');
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Employees)
BEGIN
    INSERT INTO dbo.Employees (FirstName, LastName, Email, Phone, Salary, DepartmentID) VALUES
        (N'Ahmed',   N'Ali',    N'ahmed.ali@gmail.com',    N'01012345678', 15000, (SELECT DepartmentID FROM dbo.Departments WHERE DepartmentName = N'IT')),
        (N'Sara',    N'Hassan', N'sara.hassan@gmail.com',  N'01112345678', 12000, (SELECT DepartmentID FROM dbo.Departments WHERE DepartmentName = N'HR')),
        (N'Omar',    N'Adel',   N'omar.adel@gmail.com',    N'01212345678', 18000, (SELECT DepartmentID FROM dbo.Departments WHERE DepartmentName = N'Finance')),
        (N'Mona',    N'Tarek',  N'mona.tarek@gmail.com',   N'01512345678', 11000, (SELECT DepartmentID FROM dbo.Departments WHERE DepartmentName = N'Marketing')),
        (N'Youssef', N'Samir',  N'youssef.samir@gmail.com',N'01098765432', 16500, (SELECT DepartmentID FROM dbo.Departments WHERE DepartmentName = N'IT'));
END
GO

/* ---------- Verify ---------- */
SELECT * FROM dbo.Departments ORDER BY DepartmentID;
SELECT * FROM dbo.Employees   ORDER BY EmployeeID;
SELECT * FROM dbo.AuditLog    ORDER BY LogID DESC;
GO
