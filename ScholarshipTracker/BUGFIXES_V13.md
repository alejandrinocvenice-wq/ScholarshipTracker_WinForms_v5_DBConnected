# Bug Fixes – ScholarshipTracker WinForms

## Changes
- Removed the process-wide notification-schema migration short-circuit. The idempotent compatibility check now runs for each database connection, so existing databases are upgraded with `target_role`, `target_account_id`, notification title/message/category/timestamp, and missing date/status columns before notification queries or writes.
- Kept document reviews, applicant notifications, validation reports, and moderator/admin notification writes on the shared schema-upgrade path.
- Added the Validator dashboard's `HasStoredFile` checkbox column so the dashboard reflects whether binary file content is actually stored in SQL Server.
- Added the Admin dashboard's `Applied` checkbox column. It is checked when a scholarship has one or more linked applications.
- Changed scholarship removal to archive/close the scholarship rather than deleting linked applications. This preserves documents and historical application records that may reference the scholarship.
- Updated the Admin UI wording to describe archive/close behavior.
- Increased the Moderator Documents page's responsive height allowance to reduce clipped content.

## Database behavior
The notification compatibility migration is automatic when the affected repository operations run. No manual table deletion or data reset is required. Back up the database before running the updated application.

## Validation note
The source changes were inspected and packaged. A .NET build could not be executed in this environment because the .NET SDK/MSBuild toolchain is not installed. Build the included `.csproj` on the Windows development machine to perform the final environment-specific compile check.
