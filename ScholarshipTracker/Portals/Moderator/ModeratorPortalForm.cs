using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ScholarshipTracker.WinForms.Shared;

namespace ScholarshipTracker.WinForms.Portals.Moderator
{
    public class ModeratorPortalForm : RoleWorkspaceForm
    {
        private readonly DatabaseRepository _repo = new();

        public ModeratorPortalForm(string name, string initials, long authenticatedAccountId)
            : base("Moderator", name, initials, authenticatedAccountId) { }

        protected override System.Collections.Generic.IEnumerable<(string Section, string Key, string Label)> GetNavigationItems() => new[]
        {
            ("Workspace", "Dashboard", "Dashboard"),
            ("Workspace", "Scholarships", "Scholarships"),
            ("Workspace", "Applicants", "Applicants"),
            ("Management", "Applications", "Applications"),
            ("Management", "Documents", "Documents"),
            ("Management", "Notifications", "Notifications")
        };

        protected override Control BuildPageContent(string navKey)
        {
            return navKey switch
            {
                "Scholarships" => BuildScholarshipsView(),
                "Applicants" => BuildApplicantsView(),
                "Applications" => BuildApplicationsView(),
                "Documents" => BuildDocumentsView(),
                "Notifications" => BuildNotificationsView(),
                _ => BuildDashboardView()
            };
        }

        private Control BuildDashboardView()
        {
            var p = new Panel { AutoScroll = true };
            var sch = _repo.GetScholarships();
            var apps = _repo.GetApplications();
            var docs = _repo.GetDocuments();
            var applicantsDt = _repo.GetTableOrFallback("Applicant");

            string[][] kpis =
            {
                new[] { "SCHOLARSHIPS", sch.Count.ToString(), $"{sch.Count(s => s.Status == "Open")} open listings" },
                new[] { "APPLICANTS", applicantsDt.Rows.Count.ToString(), "Registered students" },
                new[] { "APPLICATIONS", apps.Count.ToString(), $"{apps.Count(a => a.Status.Contains("Pending") || a.Status.Contains("Review"))} awaiting review" },
                new[] { "DOCUMENTS", docs.Count.ToString(), $"{docs.Count(d => d.Status == "Pending")} awaiting validation" }
            };
            var kpiCards = new Panel[kpis.Length];
            for (int i = 0; i < kpis.Length; i++)
            {
                var card = CreateCard(0, 0, 274, 150);
                card.Controls.Add(CreateModeratorWrappedLabel(kpis[i][0], new Font("Segoe UI", 7.8f, FontStyle.Bold), ThemeManager.TextSecondary, 242, new Point(16, 14)));
                card.Controls.Add(new Label { Text = kpis[i][1], ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 20f, FontStyle.Bold), Size = new Size(242, 44), Location = new Point(16, 38), TextAlign = ContentAlignment.MiddleLeft });
                card.Controls.Add(CreateModeratorWrappedLabel(kpis[i][2], new Font("Segoe UI", 8.2f), ThemeManager.TextSecondary, 242, new Point(16, 94)));
                kpiCards[i] = card;
                p.Controls.Add(card);
            }

            var queue = CreateCard(0, 148, 760, 440, "Applications queue (dbo.Application)", "Live records from ScholarshipTrackerDB");
            var queueGrid = CreateModeratorGrid(new Point(16, 62), new Size(728, 360), apps, false);
            queue.Controls.Add(queueGrid);
            p.Controls.Add(queue);

            var access = CreateCard(778, 148, 374, 440, "Data access", "Moderators manage applicants and applications");
            string[] perms =
            {
                $"Scholarships — View only ({sch.Count} records)",
                $"Applicants — Read / Update ({applicantsDt.Rows.Count} records)",
                $"Applications — Read / Update ({apps.Count} records)",
                $"Documents — View only ({docs.Count} records)",
                "Notifications — Read / Update"
            };
            var permissionLabels = new Label[perms.Length];
            for (int i = 0; i < perms.Length; i++)
            {
                permissionLabels[i] = CreateModeratorWrappedLabel("• " + perms[i], new Font("Segoe UI", 8.8f), ThemeManager.TextPrimary, 342, new Point(16, 76));
                access.Controls.Add(permissionLabels[i]);
            }
            p.Controls.Add(access);

            void LayoutDashboard()
            {
                int availableWidth = Math.Max(1, p.ClientSize.Width);
                int availableHeight = Math.Max(1, p.ClientSize.Height);
                int columns = availableWidth >= 820 ? 4 : 2;
                int rows = (kpiCards.Length + columns - 1) / columns;
                const int gap = 16;
                const int kpiHeight = 150;
                int cardWidth = Math.Max(180, (availableWidth - gap * (columns - 1)) / columns);

                for (int i = 0; i < kpiCards.Length; i++)
                {
                    var card = kpiCards[i];
                    card.Location = new Point((i % columns) * (cardWidth + gap), (i / columns) * (kpiHeight + gap));
                    card.Size = new Size(cardWidth, kpiHeight);
                    foreach (Control child in card.Controls)
                    {
                        if (child is Label label && label.AutoSize)
                            label.MaximumSize = new Size(Math.Max(1, cardWidth - 32), 0);
                        else if (child is Label statLabel)
                            statLabel.Width = Math.Max(1, cardWidth - 32);
                    }
                }

                int contentTop = rows * kpiHeight + (rows - 1) * gap + gap;
                int cardHeight = Math.Max(360, availableHeight - contentTop - 8);
                if (availableWidth >= 820)
                {
                    int lowerGap = 16;
                    int queueWidth = (availableWidth - lowerGap) * 2 / 3;
                    int accessWidth = availableWidth - lowerGap - queueWidth;
                    queue.Location = new Point(0, contentTop);
                    queue.Size = new Size(queueWidth, cardHeight);
                    access.Location = new Point(queueWidth + lowerGap, contentTop);
                    access.Size = new Size(accessWidth, cardHeight);
                }
                else
                {
                    queue.Location = new Point(0, contentTop);
                    queue.Size = new Size(availableWidth, cardHeight);
                    access.Location = new Point(0, contentTop + cardHeight + gap);
                    access.Size = new Size(availableWidth, Math.Max(250, permissionLabels[^1].Bottom + 24));
                }

                var queueSubtitle = queue.Controls.OfType<Label>().FirstOrDefault(label => Equals(label.Tag, "CardSubtitle"));
                queueGrid.Location = new Point(16, (queueSubtitle?.Bottom ?? 46) + 16);
                queueGrid.Size = new Size(Math.Max(1, queue.ClientSize.Width - 32), Math.Max(120, queue.ClientSize.Height - queueGrid.Top - 16));

                var accessSubtitle = access.Controls.OfType<Label>().FirstOrDefault(label => Equals(label.Tag, "CardSubtitle"));
                int permissionY = 76 + Math.Max(0, (accessSubtitle?.Bottom ?? 46) + 16 - 62);
                int permissionWidth = Math.Max(1, access.ClientSize.Width - 32);
                foreach (var label in permissionLabels)
                {
                    label.MaximumSize = new Size(permissionWidth, 0);
                    label.Location = new Point(16, permissionY);
                    permissionY = label.Bottom + 14;
                }
                if (availableWidth < 820)
                    access.Height = Math.Max(access.Height, permissionY + 8);
            }

            p.SizeChanged += (s, e) => LayoutDashboard();
            LayoutDashboard();
            return p;
        }

        private Control BuildScholarshipsView()
        {
            var p = new Panel { AutoScroll = true };
            var scholarships = _repo.GetScholarships();
            var gridCard = CreateCard(0, 0, 760, 560, "Scholarships (Moderator · View only)", "Select a scholarship row to view requirements and eligibility.");
            var grid = CreateModeratorGrid(new Point(16, 62), new Size(728, 480), scholarships);
            gridCard.Controls.Add(grid);
            p.Controls.Add(gridCard);

            var detail = CreateCard(778, 0, 374, 560, "Scholarship details", "Select a row from the table");
            var lblInfo = CreateModeratorWrappedLabel(
                "Select a scholarship row to inspect full details.",
                new Font("Segoe UI", 9.2f),
                ThemeManager.TextPrimary,
                340,
                new Point(16, 66));
            detail.Controls.Add(lblInfo);

            grid.SelectionChanged += (s, e) =>
            {
                if (grid.CurrentRow?.DataBoundItem is ScholarshipItem item)
                {
                    detail.Controls.OfType<Label>().First(l => Equals(l.Tag, "CardSubtitle")).Text = item.Title;
                    lblInfo.Text = $@"Sponsor: {item.Provider}
Status: {item.Status}
Deadline: {item.Deadline}
Eligibility: {DatabaseRepository.FormatScholarshipEligibility(item.WhoCanApply)}
Requirements: {item.Requirements}

Description:
{item.Description}

Read only. Only admins can modify scholarships.";
                }
            };

            p.Controls.Add(detail);
            ConfigureResponsiveTablePage(p, gridCard, grid, detail);
            return p;
        }

        private Control BuildApplicantsView()
        {
            var p = new Panel { AutoScroll = true };
            var dt = _repo.GetTableOrFallback("Applicant");
            var listCard = CreateCard(0, 0, 760, 560, "Applicants (Moderator · Read / Update)", "Select an applicant row to view or update details");
            var grid = CreateModeratorGrid(new Point(16, 62), new Size(728, 480), dt);
            listCard.Controls.Add(grid);
            p.Controls.Add(listCard);

            var prof = CreateCard(778, 0, 374, 560, "Applicant profile", "Select a row from the table");
            var profileDetails = CreateModeratorWrappedLabel(
                "Select an applicant to view academic and family background.",
                new Font("Segoe UI", 9.2f),
                ThemeManager.TextPrimary,
                340,
                new Point(16, 66));
            prof.Controls.Add(profileDetails);

            int selectedApplicantId = 1;
            string selectedName = "";
            int selectedAge = 19;
            string selectedContact = "";
            string selectedProgram = "";
            decimal selectedGpa = 1.50m;
            string selectedSchool = "";
            string selectedFamily = "";

            grid.SelectionChanged += (s, e) =>
            {
                if (grid.CurrentRow?.DataBoundItem is System.Data.DataRowView drv)
                {
                    selectedApplicantId = Convert.ToInt32(drv["applicant_id"]);
                    selectedName = drv["applicant_name"]?.ToString() ?? "";
                    selectedAge = drv["applicant_age"] is DBNull ? 0 : Convert.ToInt32(drv["applicant_age"]);
                    selectedContact = drv["applicant_contact_info"]?.ToString() ?? "";
                    selectedProgram = drv["applicant_program"]?.ToString() ?? "";
                    selectedGpa = drv["applicant_gpa"] is DBNull ? 0m : Convert.ToDecimal(drv["applicant_gpa"]);
                    selectedSchool = drv["current_school"]?.ToString() ?? "";
                    selectedFamily = drv["family_background"]?.ToString() ?? "";

                    prof.Controls.OfType<Label>().First(l => Equals(l.Tag, "CardSubtitle")).Text = $"{selectedName} (#{selectedApplicantId})";
                    profileDetails.Text = $@"Age: {selectedAge}
Contact: {selectedContact}
Program: {selectedProgram}
GPA: {selectedGpa:F2} (1.00 is best)
School: {selectedSchool}

Family Background:
{selectedFamily}";
                }
            };

            var btnUpd = new Button
            {
                Text = "Verify & Save Note",
                Location = new Point(16, 396),
                Size = new Size(165, 36),
                BackColor = ThemeManager.BrandPrimary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };
            btnUpd.FlatAppearance.BorderSize = 0;
            btnUpd.Click += (s, e) =>
            {
                if (!string.IsNullOrWhiteSpace(selectedName))
                {
                    var res = _repo.UpdateApplicantInSql(selectedApplicantId, selectedName, selectedAge, selectedContact, selectedProgram, selectedGpa, selectedSchool, selectedFamily);
                    MessageBox.Show(res.Message, "Moderator Update");
                }
            };
            prof.Controls.Add(btnUpd);
            p.Controls.Add(prof);
            ConfigureResponsiveTablePage(p, listCard, grid, prof);
            return p;
        }

        private Control BuildApplicationsView()
        {
            var p = new Panel { AutoScroll = true };
            var apps = _repo.GetApplications();
            var documents = _repo.GetDocuments();
            var listCard = CreateCard(0, 0, 760, 560, "Applications (Moderator · Read / Update)", "Review Applicant information, document verification, and Validator findings before deciding");
            var grid = CreateModeratorGrid(new Point(16, 62), new Size(728, 480), apps);
            ConfigureGridColumns(grid,
                ("Code", "Application"), ("Applicant", "Applicant"), ("Program", "Program"),
                ("Scholarship", "Scholarship"), ("Submitted", "Submitted"), ("Status", "Status"));
            listCard.Controls.Add(grid);
            p.Controls.Add(listCard);

            var rev = CreateCard(778, 0, 374, 560, "Review application", "Select an application");
            rev.AutoScroll = true;
            var applicationDetails = CreateModeratorWrappedLabel(
                "Select an application row to review the Applicant record and Validator findings.",
                new Font("Segoe UI", 9.2f), ThemeManager.TextPrimary, 340, new Point(16, 66));
            rev.Controls.Add(applicationDetails);
            var cmbDecision = new ComboBox
            {
                Location = new Point(16, 250), Size = new Size(340, 30),
                DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 9.5f)
            };
            cmbDecision.Items.AddRange(new object[] { "Pending", "Under Review", "Approved", "Rejected" });
            cmbDecision.SelectedIndex = 0;
            rev.Controls.Add(cmbDecision);
            var txtRemarks = new TextBox
            {
                Location = new Point(16, 292), Size = new Size(340, 100), Multiline = true,
                WordWrap = true, ScrollBars = ScrollBars.Vertical,
                PlaceholderText = "Decision remarks or feedback for the Applicant",
                Font = new Font("Segoe UI", 9f), BackColor = ThemeManager.InputBg, ForeColor = ThemeManager.TextPrimary
            };
            rev.Controls.Add(txtRemarks);

            var btnApprove = new Button
            {
                Text = "Save status and notify Applicant", Location = new Point(16, 404), Size = new Size(260, 38),
                BackColor = ThemeManager.BrandPrimary, ForeColor = Color.White, FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), Cursor = Cursors.Hand
            };
            btnApprove.FlatAppearance.BorderSize = 0;
            btnApprove.Click += (s, e) =>
            {
                if (grid.CurrentRow?.DataBoundItem is not ApplicationItem selectedApplication)
                {
                    MessageBox.Show("Select an application before saving a decision.", "Moderator", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                try
                {
                    _repo.UpdateApplicationStatus(AuthenticatedAccountId, selectedApplication.Code, cmbDecision.Text, txtRemarks.Text.Trim());
                    MessageBox.Show($"Application {selectedApplication.Code} saved and the Applicant was notified.", "Moderator", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    NavigateTo("Applications");
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Application decision", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            rev.Controls.Add(btnApprove);
            p.Controls.Add(rev);

            void SelectApplication(ApplicationItem app)
            {
                rev.Controls.OfType<Label>().First(label => Equals(label.Tag, "CardSubtitle")).Text = $"{app.Code} · {app.Applicant}";
                var applicantDocuments = documents.Where(document => document.ApplicantId == app.ApplicantId &&
                    (!document.ApplicationId.HasValue || document.ApplicationId.Value == app.ApplicationId)).ToList();
                string documentStatus = applicantDocuments.Count == 0
                    ? "No submitted documents are linked to this application."
                    : string.Join(Environment.NewLine, applicantDocuments.Select(document =>
                        $"• {document.DocType}: {document.Status}" +
                        (string.IsNullOrWhiteSpace(document.Feedback) ? string.Empty : $" — Validator: {document.Feedback}")));
                bool allVerified = applicantDocuments.Count > 0 && applicantDocuments.All(document =>
                    document.Status.Equals("Verified", StringComparison.OrdinalIgnoreCase) ||
                    document.Status.Equals("Validated", StringComparison.OrdinalIgnoreCase) ||
                    document.Status.Equals("Reviewed", StringComparison.OrdinalIgnoreCase));
                string personalInfo;
                try
                {
                    var profile = _repo.GetApplicantProfileForStaff(AuthenticatedAccountId, PortalRole.Moderator, app.ApplicantId);
                    personalInfo = $"Age: {profile.Age} · Contact: {profile.Contact}\nGPA: {profile.Gpa:F2} (1.00 is best) · School: {profile.School}\nFamily background: {profile.FamilyBg}";
                }
                catch (InvalidOperationException ex)
                {
                    personalInfo = $"Applicant information unavailable: {ex.Message}";
                }
                applicationDetails.Text = $@"APPLICANT INFORMATION
{app.Applicant} · Applicant ID #{app.ApplicantId}
{personalInfo}

APPLICATION
Program: {app.Program}
Scholarship: {app.Scholarship}
Submitted: {app.Submitted}
Current status: {app.Status}
Current remarks: {app.ReviewerNotes}

DOCUMENT VERIFICATION
{applicantDocuments.Count} submitted document(s). {(allVerified ? "All submitted documents are verified." : "Not all submitted documents are verified.")}
{documentStatus}";
                txtRemarks.Text = string.Empty;
                if (cmbDecision.Items.Contains(app.Status))
                    cmbDecision.SelectedItem = app.Status;
                LayoutReviewPanel();
            }

            void LayoutReviewPanel()
            {
                int width = Math.Max(1, rev.ClientSize.Width - 32);
                applicationDetails.MaximumSize = new Size(width, 0);
                applicationDetails.Location = new Point(16, (rev.Controls.OfType<Label>().FirstOrDefault(label => Equals(label.Tag, "CardSubtitle"))?.Bottom ?? 46) + 14);
                cmbDecision.SetBounds(16, applicationDetails.Bottom + 14, width, 30);
                txtRemarks.SetBounds(16, cmbDecision.Bottom + 12, width, 100);
                btnApprove.SetBounds(16, txtRemarks.Bottom + 12, width, 42);
                rev.AutoScrollMinSize = new Size(0, btnApprove.Bottom + 16);
            }

            grid.SelectionChanged += (s, e) =>
            {
                if (grid.CurrentRow?.DataBoundItem is ApplicationItem app)
                    SelectApplication(app);
            };
            rev.SizeChanged += (s, e) => LayoutReviewPanel();
            if (apps.Count > 0)
            {
                grid.ClearSelection();
                if (grid.Rows.Count > 0)
                {
                    grid.Rows[0].Selected = true;
                    if (grid.Columns.Count > 0)
                        grid.CurrentCell = grid.Rows[0].Cells.Cast<DataGridViewCell>().First(cell => cell.Visible);
                }
                SelectApplication(apps[0]);
            }
            ConfigureResponsiveTablePage(p, listCard, grid, rev);
            return p;
        }

        private Control BuildDocumentsView()
        {
            var p = new Panel { AutoScroll = true };
            var card = CreateCard(0, 0, 1152, 560, "Documents (Moderator · View only)", "Live records from dbo.Document");
            var grid = CreateModeratorGrid(new Point(16, 62), new Size(1120, 480), _repo.GetDocuments());
            grid.Tag = "NotificationSection";
            grid.ScrollBars = ScrollBars.Vertical;
            card.Controls.Add(grid);
            p.Controls.Add(card);
            ConfigureResponsiveTablePage(p, card, grid, 720);
            return p;
        }

        private Control BuildNotificationsView()
        {
            var items = _repo.GetNotifications(PortalRole.Moderator, AuthenticatedAccountId);
            return CreateRoleNotificationsView(
                items,
                () => _repo.GetNotifications(PortalRole.Moderator, AuthenticatedAccountId),
                id => _repo.MarkNotificationRead(id, PortalRole.Moderator, AuthenticatedAccountId),
                () => _repo.MarkAllNotificationsRead(PortalRole.Moderator, AuthenticatedAccountId));
        }

        private static DataGridView CreateModeratorGrid(Point location, Size size, object dataSource, bool responsive = true)
        {
            return new DataGridView
            {
                Location = location,
                Size = size,
                Anchor = responsive ? AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right : AnchorStyles.Top | AnchorStyles.Left,
                Tag = responsive ? "ResponsiveTable" : null,
                BackgroundColor = ThemeManager.CardBg,
                BorderStyle = BorderStyle.FixedSingle,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = ThemeManager.BorderColor,
                RowHeadersVisible = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
                DefaultCellStyle =
                {
                    BackColor = ThemeManager.CardBg,
                    ForeColor = ThemeManager.TextPrimary,
                    Padding = new Padding(6, 4, 6, 4),
                    WrapMode = DataGridViewTriState.True
                },
                AlternatingRowsDefaultCellStyle = { BackColor = ThemeManager.InputBg },
                ColumnHeadersDefaultCellStyle =
                {
                    BackColor = ThemeManager.InputBg,
                    ForeColor = ThemeManager.TextPrimary,
                    Padding = new Padding(6, 4, 6, 4),
                    WrapMode = DataGridViewTriState.True
                },
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                ScrollBars = ScrollBars.Both,
                DataSource = dataSource
            };
        }

        private static Label CreateModeratorWrappedLabel(string text, Font font, Color color, int maxWidth, Point location)
        {
            return new Label
            {
                Text = text,
                ForeColor = color,
                Font = font,
                AutoSize = true,
                MaximumSize = new Size(maxWidth, 0),
                Location = location
            };
        }
    }
}
