using System;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ScholarshipTracker.WinForms.Shared;

namespace ScholarshipTracker.WinForms.Portals.Applicant
{
    public class ApplicantPortalForm : RoleWorkspaceForm
    {
        private readonly DatabaseRepository _repo = new();

        public ApplicantPortalForm(AuthenticatedAccount account, string initials)
            : base("Applicant", account.DisplayName, initials, GetAuthenticatedAccountId(account))
        {
        }

        private static long GetAuthenticatedAccountId(AuthenticatedAccount account)
        {
            if (account.AccountId <= 0 || account.Role != PortalRole.Applicant || !account.ApplicantId.HasValue)
                throw new InvalidOperationException("A valid authenticated Applicant account is required to open this workspace.");
            return account.AccountId;
        }

        private ApplicantProfileItem GetCurrentApplicantProfile()
        {
            return _repo.GetApplicantProfile(AuthenticatedAccountId);
        }

        protected override System.Collections.Generic.IEnumerable<(string Section, string Key, string Label)> GetNavigationItems() => new[]
        {
            ("Workspace", "Dashboard", "Dashboard"),
            ("Workspace", "Scholarships", "Scholarships"),
            ("Workspace", "Applications", "Applications"),
            ("Workspace", "Documents", "Documents"),
            ("Workspace", "Notifications", "Notifications"),
            ("Account", "My Profile", "My Profile")
        };

        protected override Control BuildPageContent(string navKey)
        {
            return navKey switch
            {
                "Scholarships" => BuildScholarshipsView(),
                "Applications" => BuildApplicationsView(),
                "Documents" => BuildDocumentsView(),
                "Notifications" => BuildNotificationsView(),
                "My Profile" => BuildProfileView(),
                _ => BuildDashboardView()
            };
        }

        private Control BuildDashboardView()
        {
            var p = new Panel { AutoScroll = true };
            var apps = _repo.GetApplicationsForApplicant(AuthenticatedAccountId);
            var scholarships = _repo.GetScholarships();
            int totalSent = apps.Count;
            int inProgress = apps.Count(a => a.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase) || a.Status.Equals("Under Review", StringComparison.OrdinalIgnoreCase));
            int accepted = apps.Count(a => a.Status.Equals("Approved", StringComparison.OrdinalIgnoreCase) || a.Status.Equals("Accepted", StringComparison.OrdinalIgnoreCase));
            int decided = apps.Count(a => a.Status.Equals("Approved", StringComparison.OrdinalIgnoreCase) || a.Status.Equals("Rejected", StringComparison.OrdinalIgnoreCase));
            int rate = decided > 0 ? (int)Math.Round(accepted * 100.0 / decided) : 0;

            string firstName = UserName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? UserName;
            p.Controls.Add(CreateApplicantWrappedLabel(
                $"Good morning, {firstName}",
                new Font("Segoe UI", 16f, FontStyle.Bold),
                ThemeManager.TextPrimary,
                600,
                new Point(16, 12)));
            p.Controls.Add(CreateApplicantWrappedLabel(
                $"ScholarshipTrackerDB Synced · You have {inProgress} applications in progress.",
                new Font("Segoe UI", 9.5f),
                ThemeManager.TextSecondary,
                720,
                new Point(16, 52)));

            string[][] kpis =
            {
                new[] { "APPLICATIONS SENT", totalSent.ToString(), "Total recorded in dbo.Application" },
                new[] { "IN PROGRESS", inProgress.ToString(), "Pending or Under Review" },
                new[] { "APPROVED", accepted.ToString(), "Approved scholarship grants" },
                new[] { "APPROVAL RATE", $"{rate}%", "Based on decided applications" }
            };
            for (int i = 0; i < kpis.Length; i++)
            {
                var c = CreateCard(16 + i * 282, 92, 266, 144);
                c.Controls.Add(CreateApplicantWrappedLabel(kpis[i][0], new Font("Segoe UI", 7.8f, FontStyle.Bold), ThemeManager.TextSecondary, 234, new Point(16, 14)));
                c.Controls.Add(CreateApplicantWrappedLabel(kpis[i][1], new Font("Segoe UI", 20f, FontStyle.Bold), ThemeManager.TextPrimary, 234, new Point(16, 38)));
                c.Controls.Add(CreateApplicantWrappedLabel(kpis[i][2], new Font("Segoe UI", 8.2f), ThemeManager.TextSecondary, 234, new Point(16, 84)));
                p.Controls.Add(c);
            }

            var latestApp = apps.FirstOrDefault();
            var timelineCard = CreateCard(16, 252, 742, 284, "Latest application timeline",
                latestApp != null ? $"{latestApp.Scholarship} · Submitted {latestApp.Submitted} ({latestApp.Status})" : "No applications yet");
            string[][] steps =
            {
                new[] { "01", "Submitted", latestApp != null ? $"{latestApp.Submitted} · Application received in DB" : "Submit an application" },
                new[] { "02", "Under Review", "Documents checked by Validator & Moderator" },
                new[] { "03", "Decision", $"Current status: {latestApp?.Status ?? "Pending"}" }
            };
            for (int i = 0; i < steps.Length; i++)
            {
                var box = new Panel { Location = new Point(16 + i * 234, 76), Size = new Size(220, 162), BackColor = ThemeManager.InputBg };
                box.Controls.Add(CreateApplicantWrappedLabel(steps[i][0], new Font("Segoe UI", 11f, FontStyle.Bold), ThemeManager.BrandPrimary, 192, new Point(14, 14)));
                box.Controls.Add(CreateApplicantWrappedLabel(steps[i][1], new Font("Segoe UI", 10.5f, FontStyle.Bold), ThemeManager.TextPrimary, 192, new Point(14, 44)));
                box.Controls.Add(CreateApplicantWrappedLabel(steps[i][2], new Font("Segoe UI", 8.5f), ThemeManager.TextSecondary, 192, new Point(14, 78)));
                timelineCard.Controls.Add(box);
            }
            p.Controls.Add(timelineCard);

            var deadCard = CreateCard(776, 252, 350, 340, "Upcoming deadlines", "From dbo.Scholarship");
            var openDeadlines = scholarships.Where(s => s.Status.Equals("Open", StringComparison.OrdinalIgnoreCase)).Take(4).ToList();
            for (int i = 0; i < openDeadlines.Count; i++)
            {
                deadCard.Controls.Add(CreateApplicantWrappedLabel($"• {openDeadlines[i].Title} — {openDeadlines[i].Deadline}", new Font("Segoe UI", 8.8f), ThemeManager.TextPrimary, 318, new Point(16, 76 + i * 54)));
            }
            p.Controls.Add(deadCard);

            var popularCard = CreateCard(16, 608, 742, 240, "Available scholarship programs", "Active programs in ScholarshipTrackerDB");
            var top4 = scholarships.Take(4).ToList();
            for (int i = 0; i < top4.Count; i++)
            {
                int y = 72 + i * 36;
                string shortName = top4[i].Title.Length > 26 ? top4[i].Title[..26] + "…" : top4[i].Title;
                popularCard.Controls.Add(new Label { Text = shortName, ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), Size = new Size(210, 24), Location = new Point(16, y) });
                int barW = Math.Max(80, Math.Min(360, (top4[i].ApplicantsCount + 1) * 90));
                var bar = new Panel { Location = new Point(235, y + 4), Size = new Size(barW, 12), BackColor = ThemeManager.BrandPrimary };
                popularCard.Controls.Add(bar);
                popularCard.Controls.Add(new Label { Text = top4[i].Deadline, ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), Size = new Size(100, 24), Location = new Point(615, y) });
            }
            p.Controls.Add(popularCard);

            var notifCard = CreateCard(776, 608, 350, 310, "Notifications", "Recent updates from dbo.Notifications");
            try
            {
                var notifs = _repo.GetNotifications(PortalRole.Applicant, AuthenticatedAccountId);
                if (notifs.Count == 0)
                    notifCard.Controls.Add(CreateApplicantWrappedLabel("You're all caught up. No notifications yet.", new Font("Segoe UI", 9f), ThemeManager.TextSecondary, 318, new Point(16, 78)));
                for (int i = 0; i < Math.Min(3, notifs.Count); i++)
                {
                    notifCard.Controls.Add(CreateApplicantWrappedLabel(notifs[i].Title, new Font("Segoe UI", 9f, FontStyle.Bold), ThemeManager.TextPrimary, 318, new Point(16, 72 + i * 68)));
                    notifCard.Controls.Add(CreateApplicantWrappedLabel(notifs[i].TimeLabel, new Font("Segoe UI", 8f), ThemeManager.TextSecondary, 318, new Point(16, 102 + i * 68)));
                }
            }
            catch (InvalidOperationException)
            {
                notifCard.Controls.Add(CreateApplicantWrappedLabel("Notifications are temporarily unavailable. You can still use your dashboard and applications.", new Font("Segoe UI", 9f), ThemeManager.TextSecondary, 318, new Point(16, 78)));
            }
            p.Controls.Add(notifCard);

            return p;
        }

        private Control BuildScholarshipsView()
        {
            var p = new Panel { AutoScroll = true, BackColor = ThemeManager.AppBg };

            var filterPanel = new Panel { Location = new Point(0, 0), Size = new Size(1152, 54), BackColor = ThemeManager.InputBg };
            var chips = new[] { "All", "Open", "Close" };
            string currentFilter = "All";
            var cardsContainer = new Panel { Location = new Point(0, 58), Size = new Size(1152, 1800), AutoScroll = false };

            void RenderCards()
            {
                cardsContainer.Controls.Clear();
                var allList = _repo.GetScholarships();
                var list = currentFilter == "All"
                    ? allList
                    : allList.Where(s => s.Status.Equals(currentFilter, StringComparison.OrdinalIgnoreCase)).ToList();

                var statusPanels = new Panel[list.Count];
                var rowHeights = new int[(list.Count + 1) / 2];
                var rowTops = new int[rowHeights.Length];
                int nextRowTop = 8;
                for (int i = 0; i < list.Count; i++)
                {
                    statusPanels[i] = CreateApplicantStatusPanel(list[i].Status, 120);
                    int contentOffset = Math.Max(0, statusPanels[i].Height - 20);
                    rowHeights[i / 2] = Math.Max(rowHeights[i / 2], 235 + contentOffset);
                }
                for (int i = 0; i < rowTops.Length; i++)
                {
                    rowTops[i] = nextRowTop;
                    nextRowTop += rowHeights[i] + 16;
                }
                cardsContainer.Height = Math.Max(600, nextRowTop + 20);

                for (int i = 0; i < list.Count; i++)
                {
                    int col = i % 2;
                    int row = i / 2;
                    var item = list[i];
                    var statusPanel = statusPanels[i];
                    int contentOffset = Math.Max(0, statusPanel.Height - 20);
                    var card = CreateCard(16 + col * 568, rowTops[row], 552, rowHeights[row]);
                    statusPanel.Location = new Point(card.ClientSize.Width - statusPanel.Width - 16, 8);
                    card.Controls.Add(new Label { Text = $"{item.Category} · SPONSOR: {item.Provider}", ForeColor = ThemeManager.BrandPrimary, Font = new Font("Segoe UI", 7.8f, FontStyle.Bold), Size = new Size(statusPanel.Left - 28, 18), Location = new Point(16, 14) });
                    card.Controls.Add(statusPanel);
                    card.Controls.Add(new Label { Text = item.Title, ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 11f, FontStyle.Bold), Size = new Size(510, 38), Location = new Point(16, 36 + contentOffset) });
                    card.Controls.Add(new Label { Text = item.Description, ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 8.5f), Size = new Size(510, 34), Location = new Point(16, 76 + contentOffset) });
                    card.Controls.Add(new Label {                    Text = $"ELIGIBILITY: {DatabaseRepository.FormatScholarshipEligibility(item.WhoCanApply)}", ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), Size = new Size(510, 24), Location = new Point(16, 114 + contentOffset) });
                    card.Controls.Add(new Label { Text = $"REQUIREMENTS: {item.Requirements}", ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 8.3f), Size = new Size(510, 28), Location = new Point(16, 142 + contentOffset) });
                    card.Controls.Add(new Label { Text = $"Deadline: {item.Deadline}", ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), Size = new Size(220, 24), Location = new Point(315, 184 + contentOffset) });

                    var btnDetails = new Button
                    {
                        Text = "View details",
                        Location = new Point(16, 180 + contentOffset),
                        Size = new Size(96, 32),
                        BackColor = ThemeManager.CardBg,
                        ForeColor = ThemeManager.BrandPrimary,
                        FlatStyle = FlatStyle.Flat,
                        Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                        Cursor = Cursors.Hand
                    };
                    btnDetails.FlatAppearance.BorderColor = ThemeManager.BrandPrimary;
                    btnDetails.FlatAppearance.BorderSize = 1;
                    btnDetails.Click += (s, e) => ShowScholarshipDetail(item);
                    card.Controls.Add(btnDetails);

                    bool isClosed = item.Status.Equals("Close", StringComparison.OrdinalIgnoreCase) || item.Status.Equals("Closed", StringComparison.OrdinalIgnoreCase);
                    var btnApply = new Button
                    {
                        Text = isClosed ? "Closed" : "Apply now",
                        Enabled = !isClosed,
                        Location = new Point(118, 180 + contentOffset),
                        Size = new Size(96, 32),
                        BackColor = isClosed ? ThemeManager.InputBg : ThemeManager.BrandPrimary,
                        ForeColor = isClosed ? ThemeManager.TextSecondary : Color.White,
                        FlatStyle = FlatStyle.Flat,
                        Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                        Cursor = isClosed ? Cursors.Default : Cursors.Hand
                    };
                    btnApply.FlatAppearance.BorderSize = 0;
                    btnApply.Click += (s, e) => ShowApplicationForm(item);
                    card.Controls.Add(btnApply);

                    cardsContainer.Controls.Add(card);
                }
            }

            Button[] chipButtons = new Button[chips.Length];
            for (int i = 0; i < chips.Length; i++)
            {
                int idx = i;
                var btn = new Button
                {
                    Text = chips[i],
                    Location = new Point(16 + i * 108, 11),
                    Size = new Size(96, 32),
                    BackColor = idx == 0 ? ThemeManager.BrandPrimary : ThemeManager.CardBg,
                    ForeColor = idx == 0 ? Color.White : ThemeManager.TextPrimary,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btn.FlatAppearance.BorderColor = ThemeManager.BorderColor;
                btn.Click += (s, e) =>
                {
                    foreach (var b in chipButtons) { b.BackColor = ThemeManager.CardBg; b.ForeColor = ThemeManager.TextPrimary; }
                    btn.BackColor = ThemeManager.BrandPrimary;
                    btn.ForeColor = Color.White;
                    currentFilter = chips[idx];
                    RenderCards();
                };
                chipButtons[i] = btn;
                filterPanel.Controls.Add(btn);
            }

            p.Controls.Add(filterPanel);
            p.Controls.Add(cardsContainer);
            RenderCards();
            return p;
        }

        private void ShowScholarshipDetail(ScholarshipItem item)
        {
            var detail = new Form
            {
                Text = $"Scholarship Details — {item.Title}",
                Width = 600,
                Height = 620,
                StartPosition = FormStartPosition.CenterParent,
                BackColor = ThemeManager.AppBg
            };

            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            var titleLabel = new Label { Text = item.Title, ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 15f, FontStyle.Bold), AutoSize = true, MaximumSize = new Size(548, 0), Location = new Point(16, 16) };
            scroll.Controls.Add(titleLabel);
            var providerLabel = new Label { Text = $"Sponsor: {item.Provider} · Status: {item.Status}", ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 9f), AutoSize = true, MaximumSize = new Size(548, 0), Location = new Point(16, titleLabel.Bottom + 8) };
            scroll.Controls.Add(providerLabel);

            int y = providerLabel.Bottom + 14;
            var fields = new[] { ("ELIGIBILITY", DatabaseRepository.FormatScholarshipEligibility(item.WhoCanApply)), ("REQUIREMENTS", item.Requirements), ("DESCRIPTION", item.Description), ("DEADLINE", item.Deadline) };
            foreach (var (label, value) in fields)
            {
                var sectionLabel = new Label { Text = label, ForeColor = ThemeManager.BrandPrimary, Font = new Font("Segoe UI", 8f, FontStyle.Bold), AutoSize = true, Location = new Point(16, y) };
                scroll.Controls.Add(sectionLabel);
                var valueLabel = new Label { Text = value, ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 9f), AutoSize = true, MaximumSize = new Size(548, 0), Location = new Point(16, sectionLabel.Bottom + 6) };
                scroll.Controls.Add(valueLabel);
                y = valueLabel.Bottom + 14;
            }

            var btnApply = new Button { Text = "Apply for this scholarship", Location = new Point(16, y + 8), Size = new Size(548, 40), BackColor = ThemeManager.BrandPrimary, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Cursor = Cursors.Hand };
            btnApply.FlatAppearance.BorderSize = 0;
            btnApply.Click += (s, e) => { ShowApplicationForm(item); detail.Close(); };
            scroll.Controls.Add(btnApply);

            detail.Controls.Add(scroll);
            detail.ShowDialog(this);
        }

        private void ShowApplicationForm(ScholarshipItem item)
        {
            var profile = GetCurrentApplicantProfile();
            if (!DatabaseRepository.IsApplicantGpaEligible(profile.Gpa, item.WhoCanApply, out string eligibilityMessage))
            {
                MessageBox.Show(eligibilityMessage, "Scholarship Eligibility", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Rectangle workingArea = Screen.FromControl(this).WorkingArea;
            int formWidth = Math.Min(960, Math.Max(560, workingArea.Width - 48));
            int formHeight = Math.Min(860, Math.Max(480, workingArea.Height - 64));
            var form = new Form
            {
                Text = $"Apply for {item.Title}",
                ClientSize = new Size(formWidth, formHeight),
                MinimumSize = new Size(Math.Min(680, formWidth), Math.Min(560, formHeight)),
                FormBorderStyle = FormBorderStyle.Sizable,
                StartPosition = FormStartPosition.CenterParent,
                BackColor = ThemeManager.AppBg
            };

            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(20) };
            var title = new Label
            {
                Text = $"Scholarship Application — {item.Title}",
                ForeColor = ThemeManager.TextPrimary,
                Font = new Font("Segoe UI", 17f, FontStyle.Bold),
                Location = new Point(20, 20),
                AutoSize = false
            };
            var card1 = CreateCard(20, 80, 600, 220, "Applicant & Academic Profile (from dbo.Applicant)", $"Applicant ID #{profile.Id}");
            var card1Body = new Label
            {
                Text = $@"Full Name: {profile.Name}    |    Age: {profile.Age}
Program: {profile.Program}    |    GPA: {profile.Gpa:F2} (1.00 is best)
School: {profile.School}
Contact: {profile.Contact}",
                ForeColor = ThemeManager.TextPrimary,
                Font = new Font("Segoe UI", 10.5f),
                Location = new Point(20, 84),
                AutoSize = false
            };
            card1.Controls.Add(card1Body);

            var card2 = CreateCard(20, 320, 600, 230, "Scholarship Requirements", $"Eligibility: {DatabaseRepository.FormatScholarshipEligibility(item.WhoCanApply)}");
            var requirements = new Label
            {
                Text = $"Required Documents: {item.Requirements}",
                ForeColor = ThemeManager.TextPrimary,
                Font = new Font("Segoe UI", 10.5f),
                Location = new Point(20, 84),
                AutoSize = false
            };
            var deadline = new Label
            {
                Text = $"Deadline: {item.Deadline}",
                ForeColor = ThemeManager.TextPrimary,
                Font = new Font("Segoe UI", 10.5f),
                AutoSize = true
            };
            var sponsor = new Label
            {
                Text = $"Sponsor: {item.Provider}",
                ForeColor = ThemeManager.TextPrimary,
                Font = new Font("Segoe UI", 10.5f),
                AutoSize = true
            };
            card2.Controls.AddRange(new Control[] { requirements, deadline, sponsor });
            foreach (Panel card in new[] { card1, card2 })
            {
                GetCardLabel(card, "CardTitle").Font = new Font("Segoe UI", 12f, FontStyle.Bold);
                GetCardLabel(card, "CardSubtitle").Font = new Font("Segoe UI", 10f);
            }

            var chkDeclaration = new CheckBox
            {
                Text = "I confirm that my profile and requirements are accurate for submission to ScholarshipTrackerDB.",
                Font = new Font("Segoe UI", 10.5f),
                ForeColor = ThemeManager.TextPrimary,
                Checked = true,
                AutoSize = false
            };
            var btnSubmit = new Button
            {
                Text = "Submit Application to SQL Database",
                BackColor = ThemeManager.BrandPrimary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSubmit.FlatAppearance.BorderSize = 0;
            btnSubmit.Click += (s, e) =>
            {
                if (!chkDeclaration.Checked)
                {
                    MessageBox.Show("Please check the declaration box before submitting.", "Application");
                    return;
                }

                try
                {
                    var currentProfile = GetCurrentApplicantProfile();
                    if (!DatabaseRepository.IsApplicantGpaEligible(currentProfile.Gpa, item.WhoCanApply, out string message))
                    {
                        MessageBox.Show(message, "Scholarship Eligibility", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    var res = _repo.SubmitApplication(AuthenticatedAccountId, item.ScholarshipId, currentProfile.Name, item.Title);
                    if (!res.SavedToSql)
                    {
                        MessageBox.Show(res.Message, "Application", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    MessageBox.Show(res.Message, "Application Submitted");
                    form.Close();
                    NavigateTo("Applications");
                }
                catch (InvalidOperationException ex)
                {
                    MessageBox.Show(ex.Message, "Application", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            scroll.Controls.AddRange(new Control[] { title, card1, card2, chkDeclaration, btnSubmit });

            Label GetCardLabel(Panel card, string tag)
            {
                return card.Controls.OfType<Label>().First(label => Equals(label.Tag, tag));
            }

            int MeasureHeight(string text, Font font, int width)
            {
                return TextRenderer.MeasureText(text, font, new Size(Math.Max(1, width), int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height + 4;
            }

            void LayoutApplicationForm()
            {
                int contentWidth = Math.Max(300, scroll.ClientSize.Width - scroll.Padding.Horizontal - 40);
                title.Width = contentWidth;
                title.Height = MeasureHeight(title.Text, title.Font, contentWidth);
                int y = title.Bottom + 20;

                foreach (Panel card in new[] { card1, card2 })
                {
                    card.Left = 20;
                    card.Width = contentWidth;
                    Label heading = GetCardLabel(card, "CardTitle");
                    Label subtitle = GetCardLabel(card, "CardSubtitle");
                    heading.Left = 20;
                    heading.Width = contentWidth - 40;
                    heading.Height = MeasureHeight(heading.Text, heading.Font, heading.Width);
                    subtitle.Left = 20;
                    subtitle.Top = heading.Bottom + 5;
                    subtitle.Width = contentWidth - 40;
                    subtitle.Height = MeasureHeight(subtitle.Text, subtitle.Font, subtitle.Width);
                }

                card1.Top = y;
                card1Body.Left = 20;
                card1Body.Top = GetCardLabel(card1, "CardSubtitle").Bottom + 16;
                card1Body.Width = card1.ClientSize.Width - 40;
                card1Body.Height = MeasureHeight(card1Body.Text, card1Body.Font, card1Body.Width);
                card1.Height = card1Body.Bottom + 20;

                card2.Top = card1.Bottom + 18;
                requirements.Left = 20;
                requirements.Top = GetCardLabel(card2, "CardSubtitle").Bottom + 16;
                requirements.Width = card2.ClientSize.Width - 40;
                requirements.Height = MeasureHeight(requirements.Text, requirements.Font, requirements.Width);
                deadline.Left = 20;
                deadline.Top = requirements.Bottom + 10;
                sponsor.Left = 20;
                sponsor.Top = deadline.Bottom + 8;
                card2.Height = sponsor.Bottom + 20;

                chkDeclaration.Left = 20;
                chkDeclaration.Top = card2.Bottom + 18;
                chkDeclaration.Width = contentWidth;
                chkDeclaration.Height = MeasureHeight(chkDeclaration.Text, chkDeclaration.Font, contentWidth - 28) + 10;
                btnSubmit.Left = 20;
                btnSubmit.Top = chkDeclaration.Bottom + 14;
                btnSubmit.Size = new Size(contentWidth, 48);
                scroll.AutoScrollMinSize = new Size(0, btnSubmit.Bottom + 24);
            }

            scroll.Resize += (s, e) => LayoutApplicationForm();
            form.Controls.Add(scroll);
            LayoutApplicationForm();
            form.ShowDialog(this);
        }

        private Control BuildApplicationsView()
        {
            var p = new Panel { AutoScroll = true };
            var apps = _repo.GetApplicationsForApplicant(AuthenticatedAccountId);

            string[][] summary =
            {
                new[] { apps.Count.ToString(), "Total applications" },
                new[] { apps.Count(a => a.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase)).ToString(), "Pending · Awaiting review" },
                new[] { apps.Count(a => a.Status.Equals("Under Review", StringComparison.OrdinalIgnoreCase)).ToString(), "Under Review · Being evaluated" },
                new[] { apps.Count(a => a.Status.Equals("Approved", StringComparison.OrdinalIgnoreCase)).ToString(), "Approved · Granted" }
            };
            for (int i = 0; i < summary.Length; i++)
            {
                var c = CreateCard(16 + i * 282, 16, 266, 128);
                c.Controls.Add(CreateApplicantWrappedLabel(summary[i][0], new Font("Segoe UI", 18f, FontStyle.Bold), ThemeManager.TextPrimary, 234, new Point(16, 14)));
                c.Controls.Add(CreateApplicantWrappedLabel(summary[i][1], new Font("Segoe UI", 8.5f), ThemeManager.TextSecondary, 234, new Point(16, 58)));
                p.Controls.Add(c);
            }

            var filterLabel = new Label { Text = "Filter by status:", ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 9f, FontStyle.Bold), AutoSize = true, Location = new Point(16, 158) };
            p.Controls.Add(filterLabel);

            var cmbStatus = new ComboBox
            {
                Location = new Point(16, 180),
                Size = new Size(250, 28),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9f)
            };
            cmbStatus.Items.AddRange(new object[] { "All statuses", "Pending", "Under Review", "Approved", "Rejected" });
            cmbStatus.SelectedIndex = 0;
            p.Controls.Add(cmbStatus);

            var listHost = new Panel { Location = new Point(0, 218), Size = new Size(1152, 2200) };
            p.Controls.Add(listHost);

            void RenderApplicationRows()
            {
                listHost.Controls.Clear();
                string filter = cmbStatus.Text;
                var filtered = filter == "All statuses"
                    ? apps
                    : apps.Where(a => a.Status.Equals(filter, StringComparison.OrdinalIgnoreCase)).ToList();

                int applicationStartY = 4;
                foreach (var a in filtered)
                {
                    var statusColumn = new Panel
                    {
                        Location = new Point(944, 10),
                        Width = 166,
                        BackColor = ThemeManager.CardBg
                    };
                    var statusBadge = CreateApplicantStatusBadge(a.Status, statusColumn.Width - 12);
                    statusBadge.Location = new Point(6, 8);
                    statusColumn.Controls.Add(statusBadge);

                    var btnDetails = new Button { Text = "View details", Location = new Point(25, statusBadge.Bottom + 12), Size = new Size(116, 30), BackColor = ThemeManager.CardBg, ForeColor = ThemeManager.BrandPrimary, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 8f, FontStyle.Bold), Cursor = Cursors.Hand };
                    btnDetails.FlatAppearance.BorderColor = ThemeManager.BrandPrimary;
                    btnDetails.FlatAppearance.BorderSize = 1;
                    btnDetails.Click += (s, e) => ShowApplicationDetail(a);
                    statusColumn.Controls.Add(btnDetails);
                    statusColumn.Height = btnDetails.Bottom + 8;

                    int rowHeight = Math.Max(118, statusColumn.Height + 20);
                    var row = CreateCard(16, applicationStartY, 1120, rowHeight);
                    row.Controls.Add(CreateApplicantWrappedLabel($"{a.Code} — {a.Scholarship}", new Font("Segoe UI", 10.5f, FontStyle.Bold), ThemeManager.TextPrimary, 870, new Point(16, 10)));
                    row.Controls.Add(CreateApplicantWrappedLabel($"Applicant: {a.Applicant} ({a.Program}) · Submitted {a.Submitted} · Sponsor: {a.Sponsor}", new Font("Segoe UI", 8.5f), ThemeManager.TextSecondary, 870, new Point(16, 48)));
                    row.Controls.Add(statusColumn);
                    listHost.Controls.Add(row);
                    applicationStartY += rowHeight + 10;
                }
                listHost.Height = Math.Max(400, applicationStartY + 20);
            }

            cmbStatus.SelectedIndexChanged += (s, e) => RenderApplicationRows();
            RenderApplicationRows();
            var applicationRefreshTimer = new System.Windows.Forms.Timer { Interval = 5000 };
            applicationRefreshTimer.Tick += (s, e) =>
            {
                if (p.IsDisposed)
                    return;
                try
                {
                    var latest = _repo.GetApplicationsForApplicant(AuthenticatedAccountId);
                    if (!apps.SequenceEqual(latest))
                        NavigateTo("Applications");
                }
                catch (InvalidOperationException ex)
                {
                    MessageBox.Show(ex.Message, "Application updates", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    applicationRefreshTimer.Stop();
                }
            };
            applicationRefreshTimer.Start();
            p.Disposed += (s, e) => applicationRefreshTimer.Dispose();
            return p;
        }

        private void ShowApplicationDetail(ApplicationItem app)
        {
            try
            {
                app = _repo.GetApplicationForApplicant(AuthenticatedAccountId, app.ApplicationId)
                    ?? throw new InvalidOperationException("This application was not found or does not belong to your account.");
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message, "Application unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var detail = new Form
            {
                Text = $"Application Details — {app.Scholarship}",
                Width = 620,
                Height = 620,
                StartPosition = FormStartPosition.CenterParent,
                BackColor = ThemeManager.AppBg
            };

            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            var titleLabel = new Label { Text = app.Scholarship, ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 15f, FontStyle.Bold), AutoSize = true, MaximumSize = new Size(570, 0), Location = new Point(16, 16) };
            scroll.Controls.Add(titleLabel);
            var codeLabel = new Label { Text = $"Application Code: {app.Code}", ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 9f), AutoSize = true, MaximumSize = new Size(570, 0), Location = new Point(16, titleLabel.Bottom + 8) };
            scroll.Controls.Add(codeLabel);

            int y = codeLabel.Bottom + 12;
            var fields = new[] { ("APPLICANT", app.Applicant), ("PROGRAM", app.Program), ("SPONSOR", app.Sponsor), ("SUBMITTED", app.Submitted), ("STATUS", app.Status), ("NOTES", app.ReviewerNotes) };
            foreach (var (label, value) in fields)
            {
                var sectionLabel = new Label { Text = label, ForeColor = ThemeManager.BrandPrimary, Font = new Font("Segoe UI", 8f, FontStyle.Bold), AutoSize = true, Location = new Point(16, y) };
                scroll.Controls.Add(sectionLabel);
                var valueLabel = new Label { Text = value, ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 8.8f), AutoSize = true, MaximumSize = new Size(570, 0), Location = new Point(16, sectionLabel.Bottom + 6) };
                scroll.Controls.Add(valueLabel);
                y = valueLabel.Bottom + 10;
            }

            detail.Controls.Add(scroll);
            detail.ShowDialog(this);
        }

        private Control BuildDocumentsView()
        {
            var p = new Panel { AutoScroll = true };
            var docs = _repo.GetDocumentsForApplicant(AuthenticatedAccountId);
            var applications = _repo.GetApplicationsForApplicant(AuthenticatedAccountId);

            var totalCard = CreateCard(16, 16, 266, 104, $"{docs.Count} Documents in DB", "Your submitted documents");
            var verifiedCard = CreateCard(298, 16, 266, 104, $"{docs.Count(d => d.Status.Equals("Verified", StringComparison.OrdinalIgnoreCase))} Verified", "Approved by Validator");
            var pendingCard = CreateCard(580, 16, 266, 104, $"{docs.Count(d => d.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase) || d.Status.Equals("Submitted", StringComparison.OrdinalIgnoreCase))} Pending", "Awaiting validation");
            p.Controls.AddRange(new Control[] { totalCard, verifiedCard, pendingCard });

            var uploadPanel = new Panel { Location = new Point(16, 132), Size = new Size(1120, 112), BackColor = ThemeManager.InputBg, BorderStyle = BorderStyle.FixedSingle };
            uploadPanel.Controls.Add(new Label { Text = "Document Type:", ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 9f, FontStyle.Bold), AutoSize = true, Location = new Point(24, 16) });
            var cmbDocType = new ComboBox
            {
                Location = new Point(24, 42),
                Size = new Size(230, 32),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5f)
            };
            cmbDocType.Items.AddRange(new object[]
            {
                "Transcript of Records",
                "Certificate of Enrollment",
                "Valid Identification",
                "Income Certificate",
                "Good Moral Certificate",
                "Birth Certificate"
            });
            cmbDocType.SelectedIndex = 0;
            uploadPanel.Controls.Add(cmbDocType);
            uploadPanel.Controls.Add(new Label { Text = "Application:", ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 9f, FontStyle.Bold), AutoSize = true, Location = new Point(274, 16) });
            var cmbApplication = new ComboBox
            {
                Location = new Point(274, 42),
                Size = new Size(570, 32),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5f),
                DisplayMember = "Value",
                ValueMember = "Key"
            };
            foreach (var application in applications)
                cmbApplication.Items.Add(new KeyValuePair<int, string>(application.ApplicationId, $"{application.Code} — {application.Scholarship} ({application.Status})"));
            if (cmbApplication.Items.Count > 0)
                cmbApplication.SelectedIndex = 0;
            else
                cmbApplication.Enabled = false;
            uploadPanel.Controls.Add(cmbApplication);
            uploadPanel.Controls.Add(new Label
            {
                Text = applications.Count == 0 ? "Submit an application before uploading its documents." : "Document files are stored in the database with the selected application.",
                ForeColor = ThemeManager.TextSecondary,
                Font = new Font("Segoe UI", 8f),
                AutoSize = true,
                Location = new Point(274, 78)
            });

            var btnUpload = new Button
            {
                Text = "+ Upload & Save to DB",
                Location = new Point(882, 38),
                Size = new Size(195, 38),
                BackColor = ThemeManager.BrandPrimary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnUpload.FlatAppearance.BorderSize = 0;
            btnUpload.Enabled = true;
            uploadPanel.Controls.Add(btnUpload);
            p.Controls.Add(uploadPanel);

            var grid = new DataGridView
            {
                Location = new Point(16, 252),
                Size = new Size(1120, 340),
                BackgroundColor = ThemeManager.CardBg,
                BorderStyle = BorderStyle.FixedSingle,
                RowHeadersVisible = false,
                ReadOnly = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                DataSource = docs
            };
            ConfigureGridColumns(grid,
                ("FileName", "File name"),
                ("DocType", "Document type"),
                ("Application", "Application"),
                ("Uploaded", "Submitted"),
                ("Status", "Status"),
                ("Feedback", "Validator feedback"),
                ("SizeLabel", "Size"));

            btnUpload.Click += (s, e) =>
            {
                using var ofd = new OpenFileDialog { Filter = "Documents (*.pdf;*.docx;*.jpg;*.png)|*.pdf;*.docx;*.jpg;*.png|All files (*.*)|*.*" };
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    var fi = new FileInfo(ofd.FileName);
                    if (fi.Length > 25 * 1024 * 1024)
                    {
                        MessageBox.Show("Documents must be 25 MB or smaller.", "Document Upload", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    try
                    {
                        string contentType = fi.Extension.ToLowerInvariant() switch
                        {
                            ".pdf" => "application/pdf",
                            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                            ".jpg" or ".jpeg" => "image/jpeg",
                            ".png" => "image/png",
                            _ => "application/octet-stream"
                        };
                        if (cmbApplication.SelectedItem is not KeyValuePair<int, string> selectedApplication)
                            throw new InvalidOperationException("Select one of your applications before uploading a document.");
                        _repo.AddDocument(AuthenticatedAccountId, selectedApplication.Key, fi.Name, contentType, File.ReadAllBytes(fi.FullName), cmbDocType.Text);
                        MessageBox.Show($"'{cmbDocType.Text}' ({fi.Name}) saved to database storage.", "Document Uploaded");
                        NavigateTo("Documents");
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(ex.Message, "Document Upload", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            };

            p.Controls.Add(grid);
            var refreshStatus = new Label
            {
                Text = "Document statuses refresh automatically.",
                Location = new Point(16, 602),
                Size = new Size(1120, 24),
                ForeColor = ThemeManager.TextSecondary,
                Font = new Font("Segoe UI", 8.5f)
            };
            p.Controls.Add(refreshStatus);

            var refreshTimer = new System.Windows.Forms.Timer { Interval = 5000 };
            refreshTimer.Tick += (s, e) =>
            {
                if (p.IsDisposed)
                    return;
                try
                {
                    var latestDocuments = _repo.GetDocumentsForApplicant(AuthenticatedAccountId);
                    grid.DataSource = null;
                    grid.DataSource = latestDocuments;
                    ConfigureGridColumns(grid,
                        ("FileName", "File name"),
                        ("DocType", "Document type"),
                        ("Application", "Application"),
                        ("Uploaded", "Submitted"),
                        ("Status", "Status"),
                        ("Feedback", "Validator feedback"),
                        ("SizeLabel", "Size"));
                    totalCard.Controls.OfType<Label>().First(label => Equals(label.Tag, "CardTitle")).Text = $"{latestDocuments.Count} Documents in DB";
                    verifiedCard.Controls.OfType<Label>().First(label => Equals(label.Tag, "CardTitle")).Text = $"{latestDocuments.Count(document => document.Status.Equals("Verified", StringComparison.OrdinalIgnoreCase))} Verified";
                    pendingCard.Controls.OfType<Label>().First(label => Equals(label.Tag, "CardTitle")).Text = $"{latestDocuments.Count(document => document.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase) || document.Status.Equals("Submitted", StringComparison.OrdinalIgnoreCase))} Pending";
                    refreshStatus.Text = "Document statuses refresh automatically.";
                }
                catch (InvalidOperationException ex)
                {
                    refreshStatus.Text = ex.Message;
                }
            };
            refreshTimer.Start();
            p.Disposed += (s, e) => refreshTimer.Dispose();
            return p;
        }

        private Control BuildNotificationsView()
        {
            try
            {
                var items = _repo.GetNotifications(PortalRole.Applicant, AuthenticatedAccountId);
                return CreateRoleNotificationsView(
                    items,
                    () => _repo.GetNotifications(PortalRole.Applicant, AuthenticatedAccountId),
                    id => _repo.MarkNotificationRead(id, PortalRole.Applicant, AuthenticatedAccountId),
                    () => _repo.MarkAllNotificationsRead(PortalRole.Applicant, AuthenticatedAccountId));
            }
            catch (InvalidOperationException ex)
            {
                var panel = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = ThemeManager.AppBg, Padding = new Padding(24) };
                panel.Controls.Add(CreateApplicantWrappedLabel(
                    "Notifications could not be loaded. Your account and other Applicant features remain available.\r\n\r\nDatabase detail: " + (ex.InnerException?.Message ?? ex.Message),
                    new Font("Segoe UI", 10f), ThemeManager.TextSecondary, 760, new Point(24, 24)));
                return panel;
            }
        }

        private Control BuildProfileView()
        {
            var p = new Panel { AutoScroll = true };
            var profile = GetCurrentApplicantProfile();
            var apps = _repo.GetApplicationsForApplicant(AuthenticatedAccountId);
            var docs = _repo.GetDocumentsForApplicant(AuthenticatedAccountId);

            var head = CreateCard(16, 16, 1120, 108);
            head.Controls.Add(new Label { Text = profile.Name, ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 14f, FontStyle.Bold), AutoSize = true, Location = new Point(20, 20) });
            var profileSubtitle = new Label { Text = $"{profile.Program} · {profile.School}", ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 9f), Size = new Size(460, 20), Location = new Point(20, 56) };
            head.Controls.Add(profileSubtitle);
            var profileStatusPanel = CreateApplicantStatusPanel("Verified", 104);
            profileStatusPanel.Location = new Point(profileSubtitle.Right + 12, 52);
            head.Controls.Add(profileStatusPanel);

            var btnEdit = new Button
            {
                Text = "Edit Profile (SQL DB)",
                Location = new Point(920, 36),
                Size = new Size(175, 36),
                BackColor = ThemeManager.BrandPrimary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnEdit.FlatAppearance.BorderSize = 0;
            btnEdit.Click += (s, e) => OpenEditProfileModal(profile);
            head.Controls.Add(btnEdit);
            p.Controls.Add(head);

            var info = CreateCard(16, 140, 760, 220, "Personal information (dbo.Applicant)", $"Applicant ID #{profile.Id}");
            info.Controls.Add(new Label
            {
                Text = $@"Full Name: {profile.Name}    |    Age: {profile.Age}
Contact Info: {profile.Contact}
Family Background: {profile.FamilyBg}",
                ForeColor = ThemeManager.TextPrimary,
                Font = new Font("Segoe UI", 9.5f),
                Size = new Size(710, 110),
                Location = new Point(18, 74)
            });
            p.Controls.Add(info);

            var acad = CreateCard(16, 376, 760, 200, "Academic details", "Used to evaluate scholarship eligibility");
            acad.Controls.Add(new Label
            {
                Text = $@"Program: {profile.Program}    |    GPA: {profile.Gpa:F2} (1.00 is best)
Current School: {profile.School}",
                ForeColor = ThemeManager.TextPrimary,
                Font = new Font("Segoe UI", 9.5f),
                Size = new Size(710, 95),
                Location = new Point(18, 74)
            });
            p.Controls.Add(acad);

            var sum = CreateCard(792, 140, 344, 220, "Database summary", "Live record counts");
            sum.Controls.Add(new Label
            {
                Text = $@"{apps.Count} Total Applications
{docs.Count} Documents on File
GPA: {profile.Gpa:F2} (1.00 is best)",
                ForeColor = ThemeManager.TextPrimary,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Size = new Size(308, 110),
                Location = new Point(18, 74)
            });
            p.Controls.Add(sum);

            return p;
        }

        private void OpenEditProfileModal(ApplicantProfileItem profile)
        {
            using var dlg = new Form
            {
                Text = $"Edit Profile — {profile.Name}",
                Size = new Size(460, 420),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = ThemeManager.CardBg
            };

            var txtContact = new TextBox { Text = profile.Contact, Location = new Point(24, 52), Size = new Size(390, 28) };
            var txtProgram = new TextBox { Text = profile.Program, Location = new Point(24, 112), Size = new Size(390, 28) };
            var txtGpa = new TextBox { Text = profile.Gpa.ToString("F2"), Location = new Point(24, 172), Size = new Size(390, 28) };
            var txtFamily = new TextBox { Text = profile.FamilyBg, Location = new Point(24, 232), Size = new Size(390, 56), Multiline = true };

            dlg.Controls.Add(new Label { Text = "Contact Info", Location = new Point(24, 30), AutoSize = true, ForeColor = ThemeManager.TextPrimary });
            dlg.Controls.Add(txtContact);
            dlg.Controls.Add(new Label { Text = "Program", Location = new Point(24, 90), AutoSize = true, ForeColor = ThemeManager.TextPrimary });
            dlg.Controls.Add(txtProgram);
            dlg.Controls.Add(new Label { Text = "GPA (1.00 is best; valid scale 1.00–5.00)", Location = new Point(24, 150), AutoSize = true, ForeColor = ThemeManager.TextPrimary });
            dlg.Controls.Add(txtGpa);
            dlg.Controls.Add(new Label { Text = "Family Background", Location = new Point(24, 210), AutoSize = true, ForeColor = ThemeManager.TextPrimary });
            dlg.Controls.Add(txtFamily);

            var btnSave = new Button
            {
                Text = "Save to SQL Server",
                Location = new Point(24, 310),
                Size = new Size(180, 36),
                BackColor = ThemeManager.BrandPrimary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += (s, e) =>
            {
                if (!decimal.TryParse(txtGpa.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal gpa) || gpa < 1.00m || gpa > 5.00m)
                {
                    MessageBox.Show("Enter a GPA from 1.00 to 5.00. Lower numerical grades are better; scholarship requirements determine eligibility.", "Invalid GPA", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtGpa.Focus();
                    return;
                }
                var res = _repo.UpdateApplicantInSql(profile.Id, profile.Name, profile.Age, txtContact.Text.Trim(), txtProgram.Text.Trim(), gpa, profile.School, txtFamily.Text.Trim());
                MessageBox.Show(res.Message, "Profile Updated");
                dlg.Close();
                NavigateTo("My Profile");
            };
            dlg.Controls.Add(btnSave);
            dlg.ShowDialog(this);
        }

        private Label CreateApplicantStatusBadge(string status, int maxWidth)
        {
            var badge = CreateStatusBadge(status, 0, 0);
            badge.Text = status;
            badge.AutoSize = false;
            badge.Width = maxWidth;
            badge.Padding = new Padding(6, 3, 6, 3);
            badge.TextAlign = ContentAlignment.MiddleCenter;
            var textSize = TextRenderer.MeasureText(
                status,
                badge.Font,
                new Size(Math.Max(1, maxWidth - badge.Padding.Horizontal), int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            badge.Height = textSize.Height + badge.Padding.Vertical + 2;
            return badge;
        }

        private Panel CreateApplicantStatusPanel(string status, int width)
        {
            var badge = CreateApplicantStatusBadge(status, width - 12);
            var panel = new Panel
            {
                Size = new Size(width, badge.Height + 12),
                BackColor = ThemeManager.AppBg
            };
            badge.Location = new Point(6, 6);
            panel.Controls.Add(badge);
            return panel;
        }

        private static Label CreateApplicantWrappedLabel(string text, Font font, Color color, int maxWidth, Point location)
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
