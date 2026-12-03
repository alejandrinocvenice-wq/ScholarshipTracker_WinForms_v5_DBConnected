# Version 16 – Application Code & All-Role Notification Database Fix

## Fixes

1. **Applicant application-code truncation**
   - Application codes are generated as `APP-YYYY-` plus a 32-character GUID (41 characters total).
   - New and existing database setup now provisions `Application.application_code` as `varchar(64)` (or `nvarchar(64)` when the existing column is Unicode and too short).
   - Existing application rows are preserved.

2. **Admin broadcast notification insert failure**
   - `Notifications.applicant_id` is now nullable. It is an optional applicant association, not the notification recipient key.
   - `target_account_id` and `target_role` identify the recipient for every portal role.
   - Broadcasts set `applicant_id` only for Applicant recipients; staff-role broadcasts store NULL.
   - Generic staff notifications also store NULL in `applicant_id`.
   - Existing notification records are retained, and legacy Applicant notification recipients are backfilled when resolvable.

## Database deployment

The application runs idempotent schema checks through its existing startup/database setup paths. For a controlled manual deployment, back up `ScholarshipTrackerDB`, then run:

`Database/FixApplicationCodeAndNotifications_V16.sql`

The script is safe to re-run and ends with a verification query. Expected results:

- `Application.application_code`: `varchar(64)` or `nvarchar(64)`
- `Notifications.applicant_id`: `is_nullable = 1`

## Validation performed in this package

- Reviewed every notification INSERT in `Shared/DatabaseRepository.cs` for recipient ownership semantics.
- Confirmed staff and broadcast notifications do not require an applicant foreign-key value.
- Confirmed the generated application-code format fits the widened column.
- Confirmed schema setup paths in both `DatabaseRepository` and `AuthenticationService` use the widened type.
- Confirmed base SQL schema and repeatable migration are aligned.

A live SQL Server integration test and Windows .NET build still need to be run in the target environment; this package was not connected to the user's database during preparation.
