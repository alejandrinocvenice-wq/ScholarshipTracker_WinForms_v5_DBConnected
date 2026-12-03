# v15 — Shared Notification Database Fix

## Root cause
The prior runtime migration sent multiple `ALTER TABLE` and later `UPDATE`/index statements in one SQL Server batch. SQL Server may compile references to `target_role` and `target_account_id` before the earlier conditional `ALTER TABLE` statements have added those columns. This caused `Invalid column name` errors in every portal.

## Changes
- Reworked `EnsureNotificationSchema` to execute each schema change as its own SQL command.
- Ensured the shared `dbo.Notifications` table contains `target_role` and `target_account_id` before any notification query, update, or insert uses them.
- Backfills legacy Applicant notification ownership from `dbo.AuthAccount` after the recipient columns exist.
- Initializes missing status/timestamp values and creates the recipient index only after the columns exist.
- All portals use this shared repository method, so the repair applies to Applicant, Validator, Moderator, and Admin.
- Updated the manual SQL repair script to use separate batches and preserve existing rows.

## Deployment
1. Back up the SQL Server database.
2. Extract the ZIP and open the solution/project.
3. The application runs the idempotent schema repair automatically whenever notification operations are used.
4. If preferred, execute `Database/FixApplicantNotifications_V14.sql` against the exact database named in the application's connection string.
5. Rebuild and test notification load, mark-read, and sending for all four roles.

The manual SQL script defaults to `ScholarshipTrackerDB`; change the `USE` database line if your connection string points to another database. Existing notification rows are not deleted.
