# v14 Applicant Notification Hotfix

## What changed
- Added the missing `applicant_id` compatibility migration to the runtime notification schema repair. Older databases could have a `Notifications` table that lacked this column, while the applicant notification query selected it. That mismatch caused SQL errors during Applicant dashboard loading.
- Kept the migration idempotent and non-destructive: it only adds missing columns and the recipient index, and backfills account recipients where a matching Applicant AuthAccount exists.
- Added `Database/FixApplicantNotifications_V14.sql` for administrators who want to apply the schema repair manually before launching the app.

## Deployment
1. Back up `ScholarshipTrackerDB`.
2. Extract this ZIP.
3. If preferred, run `Database/FixApplicantNotifications_V14.sql` in SQL Server Management Studio against the same database used by the app.
4. Build and run the project. The runtime migration also checks and repairs the schema when notification methods are called.

## Verification
Sign in as an Applicant, open Dashboard, then Notifications. Confirm that the dashboard loads even when the account has no notification rows, and that existing notifications remain visible. This source change has not been compiled or tested against your local SQL Server instance in this environment.
