# Notification schema hotfix — v15

This release fixes the shared notification database migration for all roles. The root cause was SQL Server compiling a batch that referenced `target_role` and `target_account_id` before conditional `ALTER TABLE` statements in that same batch had executed.

The repository now creates/adds columns in separate commands, then performs legacy Applicant recipient backfill, normalization, and index creation. The repair is idempotent and preserves existing notification rows. See `BUGFIXES_V15_SHARED_NOTIFICATION_SCHEMA.md` and `Database/FixApplicantNotifications_V14.sql`.
