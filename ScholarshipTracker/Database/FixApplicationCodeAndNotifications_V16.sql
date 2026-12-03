/*
  ScholarshipTrackerDB - V16 database compatibility repair
  Safe to re-run. Preserves existing Application and Notifications rows.
  Run against the production database after taking a backup.
*/
USE ScholarshipTrackerDB;
GO

/* 1) Application codes: current generated values are 41 characters
      (APP-YYYY- + 32-character GUID). Keep room for future formats. */
IF OBJECT_ID(N'dbo.Application', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Application', N'application_code') IS NULL
        ALTER TABLE dbo.Application ADD application_code varchar(64) NULL;
    ELSE IF EXISTS (
        SELECT 1
        FROM sys.columns c
        INNER JOIN sys.types t ON t.user_type_id = c.user_type_id
        WHERE c.object_id = OBJECT_ID(N'dbo.Application')
          AND c.name = N'application_code'
          AND t.name IN (N'varchar', N'char')
          AND c.max_length < 64
    )
        ALTER TABLE dbo.Application ALTER COLUMN application_code varchar(64) NULL;
    ELSE IF EXISTS (
        SELECT 1
        FROM sys.columns c
        INNER JOIN sys.types t ON t.user_type_id = c.user_type_id
        WHERE c.object_id = OBJECT_ID(N'dbo.Application')
          AND c.name = N'application_code'
          AND t.name IN (N'nvarchar', N'nchar')
          AND c.max_length < 128
    )
        ALTER TABLE dbo.Application ALTER COLUMN application_code nvarchar(64) NULL;
END;
GO

/* 2) Notification recipient model: applicant_id is optional because
      staff and role-wide broadcasts are addressed by target_account_id. */
IF OBJECT_ID(N'dbo.Notifications', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Notifications (
        notification_id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
        applicant_id int NULL,
        target_account_id bigint NULL,
        target_role varchar(20) NOT NULL CONSTRAINT DF_Notifications_target_role_v16 DEFAULT ('Applicant'),
        notif_title nvarchar(200) NULL,
        notif_message nvarchar(max) NULL,
        notif_category nvarchar(100) NULL,
        notif_date date NULL,
        notif_created_at datetime2 NULL CONSTRAINT DF_Notifications_created_v16 DEFAULT SYSUTCDATETIME(),
        notif_status varchar(20) NULL CONSTRAINT DF_Notifications_status_v16 DEFAULT ('Unread')
    );
END;
GO

IF COL_LENGTH(N'dbo.Notifications', N'applicant_id') IS NULL
    ALTER TABLE dbo.Notifications ADD applicant_id int NULL;
GO
IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.Notifications')
      AND name = N'applicant_id' AND is_nullable = 0
)
    ALTER TABLE dbo.Notifications ALTER COLUMN applicant_id int NULL;
GO
IF COL_LENGTH(N'dbo.Notifications', N'target_account_id') IS NULL
    ALTER TABLE dbo.Notifications ADD target_account_id bigint NULL;
GO
IF COL_LENGTH(N'dbo.Notifications', N'target_role') IS NULL
    ALTER TABLE dbo.Notifications ADD target_role varchar(20) NOT NULL
        CONSTRAINT DF_Notifications_target_role_v16_mig DEFAULT ('Applicant') WITH VALUES;
GO
IF COL_LENGTH(N'dbo.Notifications', N'notif_title') IS NULL
    ALTER TABLE dbo.Notifications ADD notif_title nvarchar(200) NULL;
GO
IF COL_LENGTH(N'dbo.Notifications', N'notif_message') IS NULL
    ALTER TABLE dbo.Notifications ADD notif_message nvarchar(max) NULL;
GO
IF COL_LENGTH(N'dbo.Notifications', N'notif_category') IS NULL
    ALTER TABLE dbo.Notifications ADD notif_category nvarchar(100) NULL;
GO
IF COL_LENGTH(N'dbo.Notifications', N'notif_date') IS NULL
    ALTER TABLE dbo.Notifications ADD notif_date date NULL;
GO
IF COL_LENGTH(N'dbo.Notifications', N'notif_created_at') IS NULL
    ALTER TABLE dbo.Notifications ADD notif_created_at datetime2 NULL;
GO
IF COL_LENGTH(N'dbo.Notifications', N'notif_status') IS NULL
    ALTER TABLE dbo.Notifications ADD notif_status varchar(20) NULL;
GO

/* 3) Backfill legacy Applicant notifications where an owner can be resolved. */
IF OBJECT_ID(N'dbo.AuthAccount', N'U') IS NOT NULL
BEGIN
    UPDATE n
       SET n.target_account_id = a.account_id,
           n.target_role = 'Applicant'
    FROM dbo.Notifications n
    INNER JOIN dbo.AuthAccount a
       ON a.applicant_id = n.applicant_id AND a.role = 'Applicant'
    WHERE n.target_account_id IS NULL AND n.applicant_id IS NOT NULL;
END;
GO

UPDATE dbo.Notifications SET notif_status = 'Unread' WHERE notif_status IS NULL;
UPDATE dbo.Notifications
   SET notif_created_at = COALESCE(CONVERT(datetime2, notif_date), SYSUTCDATETIME())
 WHERE notif_created_at IS NULL;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Notifications')
      AND name = N'IX_Notifications_Recipient'
)
    CREATE INDEX IX_Notifications_Recipient
        ON dbo.Notifications (target_role, target_account_id, notif_created_at DESC)
        INCLUDE (notif_status);
GO

/* Verification: expected results are application_code varchar(64) and
   Notifications.applicant_id is_nullable = 1. */
SELECT 'Application.application_code' AS checked_column,
       TYPE_NAME(c.user_type_id) AS data_type, c.max_length, c.is_nullable
FROM sys.columns c
WHERE c.object_id = OBJECT_ID(N'dbo.Application') AND c.name = N'application_code'
UNION ALL
SELECT 'Notifications.applicant_id', TYPE_NAME(c.user_type_id), c.max_length, c.is_nullable
FROM sys.columns c
WHERE c.object_id = OBJECT_ID(N'dbo.Notifications') AND c.name = N'applicant_id';
GO
