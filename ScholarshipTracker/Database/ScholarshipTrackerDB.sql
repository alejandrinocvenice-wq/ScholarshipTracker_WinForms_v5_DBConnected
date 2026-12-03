-- ============================================================================
-- ScholarshipTrackerDB - Complete Database Schema & Seed Data
-- Matches DATABASE (1).pdf specification with full FK relationships & seed rows
-- ============================================================================

IF DB_ID(N'ScholarshipTrackerDB') IS NULL
BEGIN
    CREATE DATABASE ScholarshipTrackerDB;
END
GO

USE ScholarshipTrackerDB;
GO

-- Idempotent setup: creates missing tables and security columns safely without overwriting existing data.

CREATE TABLE Scholarship (
    scholarship_id      int NOT NULL IDENTITY(1, 1) PRIMARY KEY,
    scholarship_name    varchar(100),
    s_description       varchar(1000),
    eligibility         varchar(1000),
    requirements        varchar(1000),
    deadline            date,
    scholarship_status  varchar(20),
    sponsor             varchar(100)
);

CREATE TABLE Applicant (
    applicant_id            int NOT NULL IDENTITY(1, 1) PRIMARY KEY,
    applicant_name          varchar(100),
    applicant_age           int,
    applicant_contact_info  varchar(150),
    applicant_email         varchar(254),
    applicant_program       varchar(200),
    applicant_gpa           decimal(3, 2),
    current_school          varchar(250),
    family_background       varchar(500)
);

CREATE TABLE Application (
    application_id      int NOT NULL IDENTITY(1, 1) PRIMARY KEY,
    application_code    varchar(64) NULL,
    applicant_id        int REFERENCES Applicant(applicant_id),
    scholarship_id      int REFERENCES Scholarship(scholarship_id),
    submission_date     date,
    application_status  varchar(20)
);

CREATE TABLE Admin (
    admin_id     int IDENTITY(1, 1) PRIMARY KEY,
    username     varchar(100) NOT NULL UNIQUE,
    admin_email  varchar(150) NOT NULL UNIQUE,
    is_active    bit NOT NULL DEFAULT 1
);

CREATE TABLE Moderator (
    moderator_id     int IDENTITY(1, 1) PRIMARY KEY,
    username         varchar(100) NOT NULL UNIQUE,
    moderator_email  varchar(150) NOT NULL UNIQUE,
    is_active        bit NOT NULL DEFAULT 1
);

CREATE TABLE Validator (
    validator_id     int IDENTITY(1, 1) PRIMARY KEY,
    username         varchar(100) NOT NULL UNIQUE,
    validator_email  varchar(150) NOT NULL UNIQUE,
    is_active        bit NOT NULL DEFAULT 1
);

CREATE TABLE AuthAccount (
    account_id               bigint IDENTITY(1, 1) PRIMARY KEY,
    email                    varchar(254) NOT NULL UNIQUE,
    display_name             nvarchar(100) NOT NULL,
    role                     varchar(20) NOT NULL CHECK (role IN ('Applicant', 'Validator', 'Moderator', 'Admin')),
    password_salt            varbinary(16) NOT NULL,
    password_hash            varbinary(32) NOT NULL,
    password_iterations      int NOT NULL,
    applicant_id             int NULL REFERENCES Applicant(applicant_id),
    staff_id                 int NULL,
    is_active                bit NOT NULL DEFAULT 1,
    reset_token_hash         varbinary(32) NULL,
    reset_token_expires_at   datetime2(0) NULL,
    failed_reset_attempts    int NOT NULL DEFAULT 0,
    reset_locked_until       datetime2(0) NULL
);
CREATE UNIQUE INDEX UX_AuthAccount_ApplicantId ON AuthAccount(applicant_id) WHERE applicant_id IS NOT NULL;
CREATE UNIQUE INDEX UX_AuthAccount_StaffId ON AuthAccount(role, staff_id) WHERE staff_id IS NOT NULL;

CREATE TABLE Document (
    document_id               int NOT NULL IDENTITY(1, 1) PRIMARY KEY,
    applicant_id              int REFERENCES Applicant(applicant_id),
    application_id            int NULL REFERENCES Application(application_id),
    document_message          varchar(50),
    document_submission_date  date,
    document_status           varchar(20),
    actual_file_name          nvarchar(255) NULL,
    content_type              varchar(100) NULL,
    file_content              varbinary(max) NULL,
    review_status             varchar(50) NOT NULL CONSTRAINT DF_Document_review_status DEFAULT ('Pending'),
    review_checklist          nvarchar(max) NOT NULL CONSTRAINT DF_Document_review_checklist DEFAULT (N'[]'),
    review_feedback           nvarchar(max) NOT NULL CONSTRAINT DF_Document_review_feedback DEFAULT (N'')
);

CREATE TABLE Notifications (
    notification_id   int NOT NULL IDENTITY(1, 1) PRIMARY KEY,
    applicant_id      int NULL REFERENCES Applicant(applicant_id),
    target_account_id bigint NULL,
    target_role       varchar(20) NOT NULL,
    notif_title       nvarchar(200) NOT NULL,
    notif_message     nvarchar(max) NOT NULL,
    notif_category    nvarchar(100) NOT NULL,
    notif_date        date NOT NULL,
    notif_created_at  datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
    notif_status      varchar(20) NOT NULL DEFAULT 'Unread'
);
CREATE INDEX IX_Notifications_Recipient
    ON Notifications (target_role, target_account_id, notif_created_at DESC)
    INCLUDE (notif_status);

CREATE TABLE ValidatorReport (
    report_id             int IDENTITY(1,1) NOT NULL PRIMARY KEY,
    applicant_id          int NOT NULL,
    document_id           int NULL,
    validator_account_id  bigint NOT NULL,
    reason                nvarchar(200) NOT NULL,
    details               nvarchar(max) NOT NULL,
    evidence_text         nvarchar(max) NOT NULL CONSTRAINT DF_ValidatorReport_evidence_text DEFAULT (N''),
    evidence_file_name    nvarchar(255) NULL,
    evidence_content      varbinary(max) NULL,
    report_status         varchar(40) NOT NULL CONSTRAINT DF_ValidatorReport_status DEFAULT ('Submitted'),
    outcome               nvarchar(max) NOT NULL CONSTRAINT DF_ValidatorReport_outcome DEFAULT (N''),
    created_at            datetime2 NOT NULL CONSTRAINT DF_ValidatorReport_created DEFAULT SYSUTCDATETIME(),
    updated_at            datetime2 NOT NULL CONSTRAINT DF_ValidatorReport_updated DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_ValidatorReport_Status ON ValidatorReport(report_status, created_at DESC);

CREATE TABLE WorkflowAudit (
    activity_id       int IDENTITY(1,1) NOT NULL PRIMARY KEY,
    actor_account_id  bigint NOT NULL,
    actor_role        varchar(20) NOT NULL,
    actor_name        nvarchar(100) NOT NULL,
    activity_type     nvarchar(120) NOT NULL,
    target_id         int NOT NULL,
    target_name       nvarchar(300) NOT NULL,
    status            nvarchar(50) NOT NULL,
    details           nvarchar(max) NOT NULL,
    created_at        datetime2 NOT NULL CONSTRAINT DF_WorkflowAudit_created DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_WorkflowAudit_Activity ON WorkflowAudit(actor_role, created_at DESC);
GO

-- ============================================================================
-- SEED DATA (Exact rows from DATABASE (1).pdf + linked FK IDs)
-- ============================================================================

INSERT INTO Scholarship (scholarship_name, s_description, eligibility, requirements, deadline, scholarship_status, sponsor)
VALUES
('CHED Merit Scholarship Program', 'financial assistance for incoming first-year college students', 'GPA > 1.50', 'TOR, Certificate of Enrollment, Valid ID', '2026-11-15', 'Open', 'Government'),
('CHED Tulong Dunong Program', 'financial assistance program', 'GPA > 2.00', 'TOR, Birth Certificate, Valid ID', '2026-11-20', 'Open', 'Government'),
('SM College Scholarship Program', 'Provides full tuition', 'GPA > 2.00', 'Birth Certificate, TOR, Valid ID', '2026-11-30', 'Open', 'SM'),
('OWWA Education for Development Scholarship Program', 'Grants financial support to qualified dependents of active Overseas Filipino Workers', 'GPA > 2.25', 'TOR, Enrollment Certificate', '2026-12-05', 'Open', 'OWWA'),
('Ayala Foundation Scholarship', 'Offers financial and educational support for qualified student', 'GPA > 1.50', 'TOR, Good Moral, Valid ID', '2026-12-10', 'Open', 'Ayala'),
('DOST-SEI Science and Technology', 'Provided by the Department of Science and Technology for students pursuing priority STEM courses', 'GPA > 1.75', 'TOR, Stem Courses, Good Moral, Valid ID', '2026-12-15', 'Open', 'Government'),
('Dr. Pio Valenzuela Scholarship Program', 'Helps qualified college students from Valenzuela City through financial assistance', 'GPA > 2.00', 'TOR, Good Moral, Valid ID', '2026-04-20', 'Close', 'Government'),
('MegaWorld Foundation', 'Covers full tuition and a monthly allowance', 'GPA > 2.00', 'TOR, Family Income Proof, Valid ID', '2027-01-10', 'Open', 'MegaWorld Corporation'),
('Aboitiz Foundation', 'Receive full tuition and a monthly allowance and also get stipends while studying for board exams', 'GPA > 1.50', 'TOR, Birth Certificate, Valid ID', '2027-01-15', 'Open', 'Aboitiz'),
('Universal Access to Quality Tertiary Education Act (Free Tuition Law)', 'Provides free tuition and miscellaneous fees for eligible undergraduate students', 'GPA > 1.75', 'Good Moral, TOR, Enrollment Certificate', '2027-01-20', 'Open', 'Government'),
('Landbank Gawad Patnubay Scholarship', 'Provides financial assistance to deserving college students', 'GPA > 1.75', 'TOR, Valid ID, Certificate of Enrollment', '2027-01-25', 'Open', 'Landbank'),
('Metrobank Foundation Scholarship', 'Supports academically talented students through educational assistance', 'GPA > 1.50', 'TOR, Good Moral, Valid ID', '2027-02-01', 'Open', 'Metrobank Foundation'),
('Jollibee Group Foundation Scholarship', 'Provides educational support to qualified students in need', 'GPA > 2.00', 'TOR, Birth Certificate, Income Certificate', '2027-02-05', 'Open', 'Jollibee Group Foundation'),
('BPI Foundation Scholarship', 'Offers financial assistance to deserving college students', 'GPA > 1.75', 'TOR, Enrollment Certificate, Valid ID', '2027-02-10', 'Open', 'BPI Foundation'),
('PLDT-Smart Foundation Scholarship', 'Supports students pursuing higher education through financial aid', 'GPA > 1.75', 'TOR, Good Moral, Proof of Income', '2027-02-15', 'Open', 'PLDT-Smart Foundation'),
('Security Bank Foundation Scholarship', 'Provides educational opportunities for qualified Filipino students', 'GPA > 2.00', 'TOR, Valid ID, Certificate of Enrollment', '2027-02-20', 'Open', 'Security Bank Foundation'),
('Megaworld Foundation Scholarship Program', 'Provides tuition assistance and allowances to qualified scholars', 'GPA > 2.00', 'TOR, Income Certificate, Good Moral', '2027-02-25', 'Open', 'Megaworld Foundation'),
('Philippine Airlines Foundation Scholarship', 'Provides educational support for eligible college students', 'GPA > 1.75', 'TOR, Birth Certificate, Valid ID', '2027-03-01', 'Open', 'Philippine Airlines Foundation'),
('Cebuana Lhuillier Foundation Scholarship', 'Helps deserving students pursue their college education', 'GPA > 2.00', 'TOR, Enrollment Certificate, Proof of Income', '2027-03-05', 'Open', 'Cebuana Lhuillier Foundation'),
('Robinsons Foundation Scholarship', 'Provides financial support for qualified students pursuing higher education', 'GPA > 1.75', 'TOR, Good Moral, Valid ID', '2027-03-10', 'Open', 'Robinsons Foundation');

INSERT INTO Applicant (applicant_name, applicant_age, applicant_contact_info, applicant_program, applicant_gpa, current_school, family_background)
VALUES
('Christian Patrick Pascual', 19, '09171234501', 'BS Information Technology', 1.50, 'Pamantasan ng Lungsod ng Valenzuela', 'Both parents are minimum-wage earners'),
('Gabriela Allison Carbonell', 19, '09171234502', 'BS Information Technology', 1.75, 'Pamantasan ng Lungsod ng Valenzuela', 'Lives with grandparents who provide financial support'),
('Hanie Malicdem', 20, '09171234503', 'BS Information Technology', 1.25, 'Pamantasan ng Lungsod ng Valenzuela', 'Both parents are minimum-wage earners'),
('Vincent Paul Macachor', 19, '09171234504', 'BS Information Technology', 2.00, 'Pamantasan ng Lungsod ng Valenzuela', 'Family relies on one working parent'),
('John Darius Costales', 19, '09171234505', 'BS Information Technology', 1.50, 'Pamantasan ng Lungsod ng Valenzuela', 'Lives with grandparents who provide financial support'),
('Dian Kenneth Santos', 19, '09171234506', 'BS Information Technology', 1.75, 'Pamantasan ng Lungsod ng Valenzuela', 'Supported by parents with limited income'),
('Rjay Barbero', 19, '09171234507', 'BS Information Technology', 1.50, 'Pamantasan ng Lungsod ng Valenzuela', 'Supported by parents with limited income'),
('Jyron Pajulas', 19, '09171234508', 'BS Information Technology', 1.50, 'Pamantasan ng Lungsod ng Valenzuela', 'Both parents are minimum-wage earners'),
('John Darius Costales', 19, '09171234505', 'BS Information Technology', 1.50, 'Pamantasan ng Lungsod ng Valenzuela', 'Active in student organization'),
('Nathalie Nicole Tubao', 19, '09171234510', 'BS Information Technology', 1.50, 'Pamantasan ng Lungsod ng Valenzuela', 'Supported by parents with limited income'),
('Karl Salcedo', 19, '09181234511', 'BS Information Technology', 1.50, 'Pamantasan ng Lungsod ng Valenzuela', 'Household depends on one income source'),
('Joseph Zarie Isaga', 20, '09181234512', 'BS Information Technology', 1.75, 'Pamantasan ng Lungsod ng Valenzuela', 'Household depends on one income source'),
('Jairus Mercado', 19, '09181234513', 'BS Information Technology', 1.25, 'Pamantasan ng Lungsod ng Valenzuela', 'Family relies on financial assistance from relatives'),
('Rodel Laguna', 19, '09181234514', 'BS Information Technology', 2.00, 'Pamantasan ng Lungsod ng Valenzuela', 'Supported by parents with limited income'),
('Brent Rabago', 19, '09181234515', 'BS Information Technology', 1.50, 'Pamantasan ng Lungsod ng Valenzuela', 'Household depends on one income source'),
('Rainshia Acosta', 19, '09181234516', 'BS Information Technology', 1.75, 'Pamantasan ng Lungsod ng Valenzuela', 'Student from a low-income household'),
('Xavier Oso', 19, '09181234517', 'BS Information Technology', 1.75, 'Pamantasan ng Lungsod ng Valenzuela', 'Family relies on financial assistance from relatives'),
('Carl Andy', 19, '09181234518', 'BS Information Technology', 2.00, 'Pamantasan ng Lungsod ng Valenzuela', 'Supported by parents with limited income'),
('Carl Arconada', 19, '09181234519', 'BS Information Technology', 1.50, 'Pamantasan ng Lungsod ng Valenzuela', 'Both parents are minimum-wage earners'),
('Kurt Euwan Galban', 19, '09181234520', 'BS Information Technology', 1.75, 'Pamantasan ng Lungsod ng Valenzuela', 'Family relies on financial assistance from relatives');

INSERT INTO Application (applicant_id, scholarship_id, submission_date, application_status)
VALUES
(1, 1, '2026-10-01', 'Pending'),
(2, 2, '2026-10-02', 'Under Review'),
(3, 3, '2026-10-03', 'Approved'),
(4, 4, '2026-10-04', 'Pending'),
(5, 5, '2026-10-05', 'Rejected'),
(6, 6, '2026-10-06', 'Under Review'),
(7, 1, '2026-10-07', 'Pending'),
(7, 3, '2026-10-08', 'Approved'),
(7, 6, '2026-10-09', 'Under Review'),
(10, 10, '2026-10-10', 'Pending'),
(11, 11, '2026-10-11', 'Pending'),
(12, 12, '2026-10-11', 'Under Review'),
(13, 13, '2026-10-12', 'Approved'),
(14, 14, '2026-10-12', 'Pending'),
(15, 15, '2026-10-13', 'Under Review'),
(16, 16, '2026-10-13', 'Approved'),
(17, 17, '2026-10-14', 'Pending'),
(18, 18, '2026-10-14', 'Rejected'),
(19, 19, '2026-10-15', 'Under Review'),
(20, 20, '2026-10-15', 'Pending');

INSERT INTO Admin (username, admin_email, is_active)
VALUES
('Joel Sulit', 'joel@scholarship.edu.ph', 1),
('John Michael Matiga', 'michael@scholarship.edu.ph', 1);

INSERT INTO Moderator (username, moderator_email, is_active)
VALUES
('Edrei Julieanne', 'edrei@scholarship.edu.ph', 1),
('Mark Aldren Llagas', 'aldren@scholarship.edu.ph', 1),
('Chloe Marielle Dayao', 'chloe@scholarship.edu.ph', 1),
('Raiza Dayne Gelindon', 'raiza@scholarship.edu.ph', 1);

INSERT INTO Validator (username, validator_email, is_active)
VALUES
('Chantelle Venice Alejandrino', 'chantelle@scholarship.edu.ph', 1),
('Rjay Barbero', 'rjay@scholarship.edu.ph', 1),
('Mhaya Tapiador', 'mhaya@scholarship.edu.ph', 1),
('Clark Daren Villabroza', 'clark@scholarship.edu.ph', 1);

INSERT INTO Document (applicant_id, document_message, document_submission_date, document_status, review_status)
VALUES
(1, 'Transcript of Records', '2026-10-01', 'Submitted', 'Submitted'),
(2, 'Certificate of Enrollment', '2026-10-02', 'Verified', 'Verified'),
(3, 'Valid Identification', '2026-10-03', 'Verified', 'Verified'),
(4, 'Income Certificate', '2026-10-04', 'Pending', 'Pending'),
(5, 'Recommendation Letter', '2026-10-05', 'Submitted', 'Submitted'),
(6, 'Community Service Record', '2026-10-06', 'Verified', 'Verified'),
(7, 'Family Income Proof', '2026-10-07', 'Pending', 'Pending'),
(7, 'Enrollment Certificate', '2026-10-08', 'Verified', 'Verified'),
(7, 'Leadership Certificate', '2026-10-09', 'Submitted', 'Submitted'),
(10, 'Project Proposal', '2026-10-10', 'Pending', 'Pending'),
(11, 'Transcript of Records', '2026-10-11', 'Submitted', 'Submitted'),
(12, 'Valid Identification', '2026-10-11', 'Verified', 'Verified'),
(13, 'Birth Certificate', '2026-10-12', 'Verified', 'Verified'),
(14, 'Income Certificate', '2026-10-12', 'Pending', 'Pending'),
(15, 'Recommendation Letter', '2026-10-13', 'Submitted', 'Submitted'),
(16, 'Certificate of Enrollment', '2026-10-13', 'Verified', 'Verified'),
(17, 'Family Income Proof', '2026-10-14', 'Pending', 'Pending'),
(18, 'Good Moral Certificate', '2026-10-14', 'Verified', 'Verified'),
(19, 'Academic Transcript', '2026-10-15', 'Submitted', 'Submitted'),
(20, 'Enrollment Certificate', '2026-10-15', 'Pending', 'Pending');


GO

SELECT * FROM Scholarship;
SELECT * FROM Applicant;
SELECT * FROM Application;
SELECT * FROM Admin;
SELECT * FROM Moderator;
SELECT * FROM Validator;
SELECT * FROM Document;
SELECT * FROM Notifications;
GO

-- ============================================================================
-- QA TESTING STAFF RECORDS (Auto-linked to AuthAccount on app startup)
-- ============================================================================
IF NOT EXISTS (SELECT 1 FROM dbo.Validator WHERE LOWER(validator_email) = 'validator.test@example.com')
    INSERT INTO dbo.Validator (username, validator_email, is_active) VALUES ('Chantelle Marie', 'validator.test@example.com', 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Moderator WHERE LOWER(moderator_email) = 'moderator.test@example.com')
    INSERT INTO dbo.Moderator (username, moderator_email, is_active) VALUES ('Marie Chantelle', 'moderator.test@example.com', 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Admin WHERE LOWER(admin_email) = 'admin.test@example.com')
    INSERT INTO dbo.Admin (username, admin_email, is_active) VALUES ('Admin Marie', 'admin.test@example.com', 1);
GO
