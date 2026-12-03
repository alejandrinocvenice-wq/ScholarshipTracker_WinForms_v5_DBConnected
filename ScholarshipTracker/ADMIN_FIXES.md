# Admin dashboard layout + bug-fix pass

## Layout (Admin portal and shared shell)
- **Dashboard KPI row** – four cards now share the page width (was fixed 290 px steps = 1144 px, which overflowed the content area and forced a horizontal scrollbar).
- **Scholarship activity grid** – was bound to all 13 `ScholarshipItem` fields squeezed into one grid; now shows Scholarship / Sponsor / Status / Deadline / Applications. Same shaping applied to the Scholarships, Moderators, Validators, Applicants grids and the Validator dashboard grid. Columns have a minimum width and scroll horizontally instead of collapsing.
- **Staff overview card** – replaced fixed-position bullets with a width-aware list (4 moderators + 4 validators, status badges, "+N more").
- **Editor side panels** – fields now have labels, follow the card width, and scroll if the window is short (previously unlabeled boxes at fixed 340 px that overflowed on narrower cards).
- **Cards** – title/subtitle labels now track card width and re-wrap when the card is resized (they were fixed at the original width, so text was clipped in narrower cards).
- **Sidebar** – Help box and Sign-out are now in a docked footer (they were positioned from the sidebar height at construction time, before the panel had its real size).
- **Header** – search box aligned with the buttons (single-line TextBox ignores Height), user badge widened/ellipsized so long names are not cut off.
- Pages are disposed on navigation (`Controls.Clear()` leaked every grid/font).

## Bugs fixed
1. **"+ Add …" duplicated the selected record.** The editor was pre-filled with the first row and Add inserted it again. Add now starts a blank record; the Save button becomes "Create …".
2. **Silent data loss on SQL errors.** Any exception (duplicate username/email, value too long, blank required field) fell into the in-memory fallback, so the row "saved" and vanished after reload. Data errors are now reported; only real connection failures use the offline fallback.
3. **No validation.** Added: required name/title/email, email format, age 15-100, GPA 1.00-5.00 (invalid GPA/age used to be silently replaced by 1.50/19), duplicate name/email check for staff, max lengths matching the DB columns, date picker for deadlines.
4. **Scholarships were updated/deleted by title** (not unique). Now by `scholarship_id`. Offline update also no longer resets the id/applications count to 0.
5. **Scholarship delete** now runs in a transaction (applications + scholarship), and warns how many applications will be removed. Applicant delete is also transactional.
6. **Notifications are database-backed and account-scoped**: applicant registration notifies Admins and Moderators, new applications notify Validators, new scholarships notify Moderators, and completed Validator decisions notify Moderators. Notification reads are limited to these event types and assigned roles.
7. **Notification screens** poll for updates and preserve individual and bulk mark-as-read actions; read state is saved per recipient in `dbo.Notifications`.
8. **Applicant documents** store the uploaded file bytes, original name, media type, and selected application in `dbo.Document`; existing databases receive the new nullable fields through migration.
9. **Validator document access** is authenticated and read-only: Validators can review applicant/application details, preview supported files, open supported formats, and download stored files. Legacy metadata-only records do not expose fake file links.
10. **Staff delete (offline)** removed same-named people from all three roles; now only the role being edited.
11. **Fake "Contact" / "12 records" values** removed from the staff editor (no such DB columns).

## Not changed (worth knowing)
- Sign-in does not check passwords, and any `name@domain` is accepted as a demo login when the account is not found. Self-registration can create Admin accounts. Fine for a demo; needs real auth before production.
- `System.Windows.Forms` layout could only be compile-checked here (no Windows / .NET SDK with the WinForms pack), not run. Please build on Windows: `dotnet build`, then check the Admin pages at 1220x760 and maximized.
