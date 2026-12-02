# Scholarship Tracker — WinForms (Figma Reference Edition)

Compiled from `Scholarship Tracker –_2.pdf` and `DATABASE.pdf`.

## Quick Start
1. Extract this folder anywhere on Windows.
2. Set `ConnectionStrings.ScholarshipTrackerDB` in `appsettings.json` to your SQL Server instance. The included setting targets local SQL Server Express (`localhost\\SQLEXPRESS`); use `localhost` for a default instance or your server/instance name as appropriate.
3. Double-click **`Run_ScholarshipTracker.bat`** (or open **`ScholarshipTracker.sln`** in Visual Studio 2022 and press **F5**).
4. For a new or empty database, run `Database/ScholarshipTrackerDB.sql` in SQL Server Management Studio (SSMS). The script refuses to run when its application tables already exist. On an existing database, the application adds the auth tables and applicant email column non-destructively. Authentication requires SQL Server; there is no offline/demo login.
5. Configure SMTP for password resets and staff email verification using `SCHOLARSHIP_SMTP_HOST`, `SCHOLARSHIP_SMTP_PORT` (default `587`), `SCHOLARSHIP_SMTP_SSL` (default `true`), `SCHOLARSHIP_SMTP_USERNAME`, `SCHOLARSHIP_SMTP_PASSWORD`, and `SCHOLARSHIP_SMTP_FROM`. SMTP credentials should be supplied through environment variables, not committed to source.

## Included Screens & Flows
- **Landing & Auth (`PortalLandingForm`)**:
  - `Landing` view: `Find scholarships. Make your next step brighter.`, featured cards (`DOST-SEI Undergraduate`, `SM Foundation College`, `Ayala Merit Scholars`), 3-step journey (`Explore`, `Prepare & apply`, `Track progress`), and quick launch into `Sign In`, `Create Account`, `Reset Password`, or `Enter New Password`.
  - `Sign In` / `Create Account` / `Reset Password` / `New Password`: Split hero (`A CLEARER PATH TO YOUR FUTURE`) with responsive forms. Accounts are stored in SQL with PBKDF2 password hashes; public registrations receive the Applicant role. Existing Admin, Moderator, or Validator records can enroll only when their name/email match the active role record and they verify the email code. Sign-in checks that role record and routes to its workspace. Applicant application lists, status summaries, details, and submissions are scoped in SQL to the authenticated account and support both legacy and current application column names; staff application access is unchanged. Reset codes are emailed, expire after 15 minutes, and are single-use.
- **Applicant Portal (`ApplicantPortalForm`)**:
  - `Dashboard`: Greeting (`Good morning, Rjay · Wednesday, November 4, 2026 · You have 2 applications in progress.`), 4 KPI cards (`4 Applications sent`, `2 In progress`, `1 Accepted`, `50% Success rate`), `Application timeline` (`01 Submitted Oct 18, 2026`, `02 Under review`, `03 Decision`), `Upcoming deadlines`, `Notifications`, and `Most applied-for scholarships` (`DOST-SEI 412`, `SM Foundation 388`, `Ayala Merit 301`, `Barangay Youth 220`).
  - `Scholarships`: Filter chips (`All`, `Ongoing`, `Opening Soon`, `Closed`), scholarship cards, `View details` / `Apply now` / `Save for later` drawer/panel, multi-section application form (`Applicant information`, `Academic details`, `Required documents`, `Declaration`), and `Saved for later` list (`All saved 3`, `Closing soon 1`, `Opening soon 1`). GPA eligibility follows the Philippine 1.00–5.00 college grading scale (1.00 is best): an applicant qualifies when their GPA is numerically equal to or lower than the scholarship threshold. Missing or out-of-range grades are rejected; passing status is not inferred from the numeric range.
  - `Applications`: `4 Total applications`, `1 Submitted`, `1 Under review`, `1 Accepted`, status filter (`All statuses`, `Submitted`, `Under review`, `Accepted`, `Rejected`), applications list with reviewer notes, and detail timeline.
  - `Documents`: `3 Files uploaded`, `3 Document types`, `PDF Preferred format`, file table (`transcript_2026.pdf`, `rec_letter_dela_cruz.pdf`, `personal_statement.docx`), upload drop panel, and common requirements checklist.
  - `Notifications`: `All 5`, `Unread 3`, `Read 2`, `Mark all as read`, notification list, and right-hand notification detail pane.
  - `My Profile`: Profile header (`Rjay Barbero · BS Information Technology 3rd Year · Student · Verified`), `Personal information`, `Academic details`, `Application summary` (`5 Applied`, `3 Submitted`, `2 Missing docs`), plus sub-views for `Edit Profile`, `Change Photo`, `Change Password`, and `Privacy and data`.
- **Moderator Portal (`ModeratorPortalForm`)**:
  - `Moderator Dashboard`: `12 Scholarships (8 published 4 in draft)`, `128 Applicants (12 new this month)`, `46 Applications (9 awaiting review)`, `212 Documents (14 awaiting validation)`, `Applications queue`, `Applicant overview`, and role access matrix (`C/R/U/D`).
  - `Scholarships` (Read only), `Applicants` (Read / Update with right-hand `Applicant profile` inspector + `Update status` / `View applications`), `Applications` (Read / Update with `Review application` panel + `Update status` / `Request changes`), `Documents` (Read only with `Document details` preview), and `Notifications` (Read / Update with `Edit notification` form).
- **Validator Portal (`ValidatorPortalForm`)**:
  - `Validator Dashboard`: `18 Awaiting review`, `24 Verified today`, `7 Needs correction`, `212 Documents on file`, `Validation queue`, `My access`, and `Recent validation activity`.
  - `Documents` (active document validation queue + five persistent interactive checklist items required for verification + applicant feedback + `Mark as verified` / `Request correction`).
  - `Notifications` (Read only with `Notification details` and `Open document queue`).
- **Admin Portal (`AdminPortalForm`)**:
  - `Admin Dashboard`: `12 Total scholarships (8 published 4 drafts)`, `5 Moderators (4 active 1 inactive)`, `5 Validators (4 active 1 inactive)`, `8 Published`, `Scholarship activity`, `Staff overview`, and `Data access`.
  - Full CRUD views for `Scholarships`, `Moderators`, `Validators`, `Applicants`, and `Notifications`—including side panels for `Add`, `Edit`, and confirmation dialogs (`Delete scholarship?`, `Delete moderator?`, `Delete validator?`, `Delete applicant?`), plus Light/Dark theme switching.
