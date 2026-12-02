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
Eligibility: {item.WhoCanApply}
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
GPA: {selectedGpa:F2}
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
            var listCard = CreateCard(0, 0, 760, 560, "Applications (Moderator · Read / Update)", "Select an application to approve, reject, or set under review");
            var grid = CreateModeratorGrid(new Point(16, 62), new Size(728, 480), apps);
            listCard.Controls.Add(grid);
            p.Controls.Add(listCard);

            var rev = CreateCard(778, 0, 374, 560, "Review application", "Select an application");
            var applicationDetails = CreateModeratorWrappedLabel(
                "Select a row from the table to review.",
                new Font("Segoe UI", 9.2f),
                ThemeManager.TextPrimary,
                340,
                new Point(16, 66));
            rev.Controls.Add(applicationDetails);

            var cmbDecision = new ComboBox
            {
                Location = new Point(16, 260),
                Size = new Size(340, 30),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5f)
            };
            cmbDecision.Items.AddRange(new object[] { "Pending", "Under Review", "Approved", "Rejected" });
            cmbDecision.SelectedIndex = 2;
            rev.Controls.Add(cmbDecision);

            string selectedCode = apps.Count > 0 ? apps[0].Code : "APP-2026-0001";
            grid.SelectionChanged += (s, e) =>
            {
                if (grid.CurrentRow?.DataBoundItem is ApplicationItem app)
                {
                    selectedCode = app.Code;
                    rev.Controls.OfType<Label>().First(l => Equals(l.Tag, "CardSubtitle")).Text = $"{app.Code} · {app.Applicant}";
                    applicationDetails.Text = $@"Applicant: {app.Applicant}
Program: {app.Program}
Scholarship: {app.Scholarship}
Submitted: {app.Submitted}
Current Status: {app.Status}";
                    if (cmbDecision.Items.Contains(app.Status))
                        cmbDecision.SelectedItem = app.Status;
                }
            };

            var btnApprove = new Button
            {
                Text = "Save status to DB",
                Location = new Point(16, 310),
                Size = new Size(165, 36),
                BackColor = ThemeManager.BrandPrimary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };
            btnApprove.FlatAppearance.BorderSize = 0;
            btnApprove.Click += (s, e) =>
            {
                string status = cmbDecision.Text;
                _repo.UpdateApplicationStatus(selectedCode, status, $"Updated to {status} by Moderator.");
                MessageBox.Show($"Application {selectedCode} updated to '{status}' in ScholarshipTrackerDB.", "Moderator");
                NavigateTo("Applications");
            };
            rev.Controls.Add(btnApprove);
            p.Controls.Add(rev);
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
            ConfigureResponsiveTablePage(p, card, grid, 520);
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
