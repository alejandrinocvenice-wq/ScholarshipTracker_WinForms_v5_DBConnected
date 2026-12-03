# Design Audit & Implementation Fixes

## Status: IN PROGRESS

Comparing actual implementation against **Scholarship Tracker –.pdf (Figma Design Spec)**.

---

## ✅ COMPLETED FIXES

### 1. Auth Flow Landing Screen (FIXED)
- **Issue**: Application launched into SignIn instead of Landing view
- **Fix**: Changed `_mode = AuthScreenMode.SignIn` to `_mode = AuthScreenMode.Landing` in PortalLandingForm constructor
- **Status**: ✅ VERIFIED - Application now shows Landing view first

### 2. Auth Screen Form Fidelity (FIXED)
- **Issue**: CreateAccount, ResetPassword, and NewPassword modes had identical field layouts
- **Fix**: Implemented conditional form field rendering:
  - `SignIn`: Email + Password + Google + Toggle to CreateAccount
  - `CreateAccount`: Email + Password + Confirm Password + Google + Toggle to SignIn
  - `ResetPassword`: Email only + Send Reset Link button
  - `NewPassword`: New Password + Confirm New Password (no other fields)
- **Status**: ✅ VERIFIED - Each auth mode now shows correct fields

---

## 🔴 HIGH PRIORITY FIXES NEEDED

### Applicant Portal - Scholarships Tab
**Current State**: Basic scholarship list with minimal controls
**Design Requirements**:
- Filter chips: `All`, `Ongoing`, `Opening Soon`, `Closed`
- Scholarship cards with: `View details`, `Apply now`, `Save for later` actions
- Drawer/Panel for:
  - View scholarship details
  - Multi-section application form:
	- Applicant information
	- Academic details
	- Required documents
	- Declaration + checkbox
  - Apply/Save/Close actions
- Saved scholarships section showing: `All saved (3)`, `Closing soon (1)`, `Opening soon (1)`

**Work Items**:
1. Create FilterChip custom control (similar to PillButton but styled as toggle chips)
2. Add scholarship detail drawer (side panel modal)
3. Implement multi-section application form
4. Add saved scholarships management
5. Connect to DatabaseRepository scholarship data

### Applicant Portal - Applications Tab
**Current State**: Basic grid display
**Design Requirements**:
- KPI: `4 Total applications`, `1 Submitted`, `1 Under review`, `1 Accepted`
- Status filter dropdown: `All statuses`, `Submitted`, `Under review`, `Accepted`, `Rejected`
- Applications list with status indicators and reviewer notes
- Detail timeline view for selected application

**Work Items**:
1. Add application status KPI cards
2. Add status filter combo box
3. Add application detail timeline panel
4. Connect to live application data

### Applicant Portal - Documents Tab
**Current State**: Basic file table
**Design Requirements**:
- KPI: `3 Files uploaded`, `3 Document types`, `PDF Preferred format`
- File table showing: `transcript_2026.pdf`, `rec_letter_dela_cruz.pdf`, `personal_statement.docx`
- Upload drop panel (drag-drop zone)
- Common requirements checklist

**Work Items**:
1. Add document KPI cards
2. Create drag-drop upload zone
3. Add requirements checklist
4. Connect to document repository data

### Applicant Portal - Notifications Tab
**Current State**: Basic grid
**Design Requirements**:
- Filter tabs: `All (5)`, `Unread (3)`, `Read (2)`
- `Mark all as read` button
- Notification list with status indicators
- Right-hand detail pane for selected notification

**Work Items**:
1. Add notification filter tabs
2. Add "Mark all as read" action
3. Add right-side detail panel
4. Implement notification state management

### Applicant Portal - My Profile Tab
**Current State**: Simplified dialog-based approach
**Design Requirements**:
- Profile header: `Rjay Barbero · BS Information Technology 3rd Year · Student · Verified`
- Sections:
  - Personal information
  - Academic details
  - Application summary: `5 Applied`, `3 Submitted`, `2 Missing docs`
- Sub-views accessible:
  - Edit Profile
  - Change Photo
  - Change Password
  - Privacy and data

**Work Items**:
1. Create proper profile section UI
2. Add application summary cards
3. Create sub-view navigation
4. Implement profile edit functionality

---

## 🟠 MEDIUM PRIORITY FIXES NEEDED

### Moderator Portal Improvements
**Current Issues**:
- Applicant inspector lacks "View applications" action
- Application review panel lacks "Request changes" action
- Notifications is read-only (spec shows Read/Update with Edit form)
- Document view lacks document preview/details panel
- Role access matrix shown as text bullets (not structured C/R/U/D matrix)

**Work Items**:
1. Add "View applications" button to Applicant inspector
2. Add "Request changes" button to Application review panel
3. Create editable notification panel
4. Add document preview panel
5. Create structured CRUD access matrix table

### Validator Portal Improvements
**Current Issues**:
- Missing "Previous" and "Next in queue" buttons
- Checklist items are labels, not interactive checkboxes
- Queue selection doesn't update document preview/checklist
- Verify/correction actions don't persist
- Notifications lacks detail pane and "Open document queue" button
- Document preview is placeholder text

**Work Items**:
1. Add Previous/Next navigation buttons
2. Create interactive checkbox controls
3. Implement dynamic document preview update
4. Add persistence for validation decisions
5. Add notification detail pane and "Open queue" button
6. Implement actual document preview

### Admin Portal CRUD Improvements
**Current Issues**:
- CRUD panels are fixed editors (not Figma-style side drawers)
- Delete confirmation not comprehensive
- Dashboard counts may be hard-coded
- CRUD operations lack field validation

**Work Items**:
1. Convert edit panels to slide-out drawers
2. Add delete confirmation for all entities
3. Update dashboard counts dynamically
4. Add field validation to all forms
5. Implement consistent empty/error states

---

## 🟡 LOWER PRIORITY ENHANCEMENTS

1. **Replace placeholder content** with actual repository data
2. **Implement real document previews** (PDF preview capability)
3. **Add empty states** for all list views
4. **Add error handling** for failed operations
5. **Improve responsive design** for smaller screens
6. **Add loading indicators** for async operations
7. **Implement real authentication** (optional for Figma reference)
8. **Add animations/transitions** for modal/drawer appearance

---

## Implementation Timeline

| Priority | Component | Estimated Effort | Status |
|----------|-----------|------------------|--------|
| HIGH | Applicant Scholarships | 2-3 hours | ⏳ TODO |
| HIGH | Applicant Applications | 1-2 hours | ⏳ TODO |
| HIGH | Applicant Documents | 1-2 hours | ⏳ TODO |
| HIGH | Applicant Notifications | 1 hour | ⏳ TODO |
| HIGH | Applicant My Profile | 1-2 hours | ⏳ TODO |
| MEDIUM | Moderator Improvements | 1-2 hours | ⏳ TODO |
| MEDIUM | Validator Navigation | 1-2 hours | ⏳ TODO |
| MEDIUM | Admin CRUD Drawers | 1-2 hours | ⏳ TODO |
| LOW | Polish & Enhancements | 2-3 hours | ⏳ TODO |

---

## Design Reference Notes

**Reference Files**:
- `Scholarship Tracker –.fig` (Figma design file)
- `Scholarship Tracker –_2.pdf` (Exported design specification)
- `DATABASE.pdf` (Data schema and seed data)

**Key Design Principles**:
1. Split-view layouts (hero/content on auth forms)
2. Card-based information design (KPI cards, scholarship cards)
3. Right-hand inspector/detail panels (Moderator, Applicant list views)
4. Modal/drawer overlays for forms (not page navigation)
5. Filter chips and status indicators
6. Consistent color scheme via ThemeManager
7. Clear action hierarchy (Primary/Secondary buttons)

---

## Notes

- Current build: ✅ COMPILES SUCCESSFULLY (zero errors)
- All 500+ previous compilation errors have been fixed
- Application is functional but UI design lacks polish/completeness vs. Figma spec
- Database seeding working correctly with built-in seed data fallback
- Theme system (Light/Dark mode) fully functional in Admin portal

