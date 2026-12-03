/* ScholarshipTracker v15 - shared notification schema repair
   Run against the same database used by the application (default: ScholarshipTrackerDB).
   Idempotent: adds missing columns/indexes and preserves existing notification rows.
   Back up the database before running. */
USE ScholarshipTrackerDB;
GO
SET XACT_ABORT ON;
GO
IF OBJECT_ID(N'dbo.Notifications', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Notifications (
        notification_id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
        applicant_id int NULL,
        notif_date date NULL,
        notif_status varchar(20) NULL
    );
END;
GO
IF COL_LENGTH(N'dbo.Notifications', N'applicant_id') IS NULL
    ALTER TABLE dbo.Notifications ADD applicant_id int NULL;
GO
IF COL_LENGTH(N'dbo.Notifications', N'notif_date') IS NULL
    ALTER TABLE dbo.Notifications ADD notif_date date NULL;
GO
IF COL_LENGTH(N'dbo.Notifications', N'notif_status') IS NULL
    ALTER TABLE dbo.Notifications ADD notif_status varchar(20) NULL;
GO
IF COL_LENGTH(N'dbo.Notifications', N'target_role') IS NULL
    ALTER TABLE dbo.Notifications ADD target_role varchar(20) NOT NULL
        CONSTRAINT DF_Notifications_target_role_v15 DEFAULT ('Applicant') WITH VALUES;
GO
IF COL_LENGTH(N'dbo.Notifications', N'target_account_id') IS NULL
    ALTER TABLE dbo.Notifications ADD target_account_id bigint NULL;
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
IF COL_LENGTH(N'dbo.Notifications', N'notif_created_at') IS NULL
    ALTER TABLE dbo.Notifications ADD notif_created_at datetime2 NULL;
GO
/* Backfill legacy Applicant notification ownership. */
IF OBJECT_ID(N'dbo.AuthAccount', N'U') IS NOT NULL
BEGIN
    UPDATE n
       SET n.target_account_id = a.account_id,
           n.target_role = 'Applicant'
    FROM dbo.Notifications AS n
    INNER JOIN dbo.AuthAccount AS a
       ON a.applicant_id = n.applicant_id AND a.role = 'Applicant'
    WHERE n.target_account_id IS NULL AND n.applicant_id IS NOT NULL;
END;
GO
UPDATE dbo.Notifications SET notif_status = 'Unread' WHERE notif_status IS NULL;
UPDATE dbo.Notifications
   SET notif_created_at = COALESCE(CAST(notif_date AS datetime2), SYSUTCDATETIME())
 WHERE notif_created_at IS NULL;
GO
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Notifications')
      AND name = N'IX_Notifications_Recipient'
)
BEGIN
    CREATE INDEX IX_Notifications_Recipient
        ON dbo.Notifications(target_role, target_account_id, notif_created_at DESC)
        INCLUDE(notif_status);
END;
GO
/* Verify that both previously missing recipient columns now exist. */
SELECT c.name AS notification_column
FROM sys.columns AS c
WHERE c.object_id = OBJECT_ID(N'dbo.Notifications')
  AND c.name IN (N'target_role', N'target_account_id')
ORDER BY c.name;
GO
