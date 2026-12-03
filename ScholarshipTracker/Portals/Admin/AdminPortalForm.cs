using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ScholarshipTracker.WinForms.Shared;

namespace ScholarshipTracker.WinForms.Portals.Admin
{
    public class AdminPortalForm : RoleWorkspaceForm
    {
        private readonly DatabaseRepository _repo = new();

        public AdminPortalForm(string name, string initials, long authenticatedAccountId)
            : base("Admin", name, initials, authenticatedAccountId) { }

        protected override IEnumerable<(string Section, string Key, string Label)> GetNavigationItems() => new[]
        {
            ("Workspace", "Dashboard", "Dashboard"),
            ("Workspace", "Scholarships", "Scholarships"),
            ("Workspace", "Moderators", "Moderators"),
            ("Workspace", "Validators", "Validators"),
            ("Workspace", "Applicants", "Applicants"),
            ("Workspace", "Validator Reports", "Validator Reports"),
            ("Workspace", "Activity Monitoring", "Activity Monitoring"),
            ("Workspace", "Security Notifications", "Security Notifications"),
            ("Workspace", "Notifications", "Notifications")
        };

        protected override Control BuildPageContent(string navKey)
        {
            return navKey switch
            {
                "Scholarships" => BuildScholarshipsCrud(),
                "Moderators" => BuildStaffCrud("Moderators", "Moderator", _repo.GetModerators()),
                "Validators" => BuildStaffCrud("Validators", "Validator", _repo.GetValidators()),
                "Applicants" => BuildApplicantsSqlCrud(),
                "Validator Reports" => BuildValidatorReportsView(),
                "Activity Monitoring" => BuildActivityMonitoringView(),
                "Security Notifications" => BuildSecurityNotificationsView(),
                "Notifications" => BuildNotificationsCrud(),
                _ => BuildDashboardView()
            };
        }

        // ====================================================================
        // DASHBOARD
        // ====================================================================
        private Control BuildDashboardView()
        {
            var p = new Panel { AutoScroll = true };
            var sch = _repo.GetScholarships();
            var mods = _repo.GetModerators();
            var vals = _repo.GetValidators();
            var appsDt = _repo.GetTableOrFallback("Applicant");
            bool isSql = _repo.TestConnection(out string dbStatus);
            int openCount = sch.Count(s => s.Status.Equals("Open", StringComparison.OrdinalIgnoreCase));

            string[][] kpis =
            {
                new[] { "TOTAL SCHOLARSHIPS", sch.Count.ToString(), $"{openCount} open · {sch.Count - openCount} closed" },
                new[] { "MODERATORS", mods.Count.ToString(), $"{mods.Count(m => m.Status == "Active")} active accounts" },
                new[] { "VALIDATORS", vals.Count.ToString(), $"{vals.Count(v => v.Status == "Active")} active accounts" },
                new[] { "APPLICANTS", appsDt.Rows.Count.ToString(), isSql ? "Live SQL Server" : "Seeded DB fallback" }
            };

            // KPI row: the four cards share the page width instead of using fixed 290px steps,
            // which overflowed the content area (and forced a horizontal scrollbar) on normal window sizes.
            const int kpiHeight = 112;
            const int gap = 16;
            var kpiCards = new List<Panel>();
            foreach (var kpi in kpis)
            {
                var c = CreateCard(0, 0, 220, kpiHeight);
                c.Controls.Add(new Label { Text = kpi[0], ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 7.8f, FontStyle.Bold), AutoEllipsis = true, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Size = new Size(188, 18), Location = new Point(16, 14) });
                c.Controls.Add(new Label { Text = kpi[1], ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 20f, FontStyle.Bold), AutoEllipsis = true, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Size = new Size(188, 36), Location = new Point(16, 34) });
                c.Controls.Add(new Label { Text = kpi[2], ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 8.2f), AutoEllipsis = true, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Size = new Size(188, 30), Location = new Point(16, 74) });
                c.Tag = "LayoutAdjusted";
                p.Controls.Add(c);
                kpiCards.Add(c);
            }

            void LayoutKpis()
            {
                int width = Math.Max(1, p.ClientSize.Width);
                int cardWidth = Math.Max(120, (width - gap * (kpiCards.Count - 1)) / kpiCards.Count);
                for (int i = 0; i < kpiCards.Count; i++)
                    kpiCards[i].SetBounds(i * (cardWidth + gap), 0, cardWidth, kpiHeight);
            }
            p.SizeChanged += (s, e) => LayoutKpis();
            LayoutKpis();

            var schCard = CreateCard(0, kpiHeight + gap, 760, 320, "Scholarship activity (dbo.Scholarship)", dbStatus);
            var scholarshipGrid = CreateDataGrid(sch);
            ConfigureGridColumns(scholarshipGrid,
                ("Title", "Scholarship"),
                ("Provider", "Sponsor"),
                ("Status", "Status"),
                ("Deadline", "Deadline"),
                ("ApplicantsCount", "Applications"),
                ("Applied", "Has applications"));
            schCard.Controls.Add(scholarshipGrid);
            p.Controls.Add(schCard);

            var staffCard = CreateCard(778, kpiHeight + gap, 374, 320, "Staff overview", "Moderators & Validators from DB");
            BuildStaffOverview(staffCard, mods, vals);
            p.Controls.Add(staffCard);

            ConfigureResponsiveTablePage(p, schCard, scholarshipGrid, staffCard);
            return p;
        }

        /// <summary>
        /// Fills the "Staff overview" card with up to four moderators and four validators.
        /// Rows are positioned from the card width/heading height so nothing is clipped when the card is resized.
        /// </summary>
        private void BuildStaffOverview(Panel card, List<StaffAccountItem> mods, List<StaffAccountItem> vals)
        {
            card.Tag = "LayoutAdjusted";
            card.AutoScroll = true;

            const int perGroup = 4;
            var steps = new List<Func<int, int, int>>();

            void AddGroup(string heading, List<StaffAccountItem> people)
            {
                var header = new Label
                {
                    Text = $"{heading.ToUpperInvariant()} · {people.Count}",
                    ForeColor = ThemeManager.TextSecondary,
                    Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                    AutoSize = false,
                    Height = 18
                };
                card.Controls.Add(header);
                steps.Add((y, width) =>
                {
                    header.SetBounds(16, y, width, 18);
                    return y + 24;
                });

                if (people.Count == 0)
                {
                    var none = new Label { Text = "No accounts yet.", ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 8.5f), AutoSize = false, Height = 20 };
                    card.Controls.Add(none);
                    steps.Add((y, width) =>
                    {
                        none.SetBounds(16, y, width, 20);
                        return y + 28;
                    });
                    return;
                }

                foreach (var person in people.Take(perGroup))
                {
                    var name = new Label { Text = person.Name, ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 9f, FontStyle.Bold), AutoEllipsis = true, AutoSize = false, Height = 20 };
                    var meta = new Label { Text = person.Email, ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 8.2f), AutoEllipsis = true, AutoSize = false, Height = 18 };
                    var badge = CreateStatusBadge(person.Status, 0, 0);
                    card.Controls.Add(name);
                    card.Controls.Add(meta);
                    card.Controls.Add(badge);
                    steps.Add((y, width) =>
                    {
                        name.SetBounds(16, y, Math.Max(1, width - badge.Width - 8), 20);
                        badge.Location = new Point(16 + width - badge.Width, y);
                        meta.SetBounds(16, y + 20, width, 18);
                        return y + 46;
                    });
                }

                if (people.Count > perGroup)
                {
                    var more = new Label { Text = $"+ {people.Count - perGroup} more in the {heading} page", ForeColor = ThemeManager.BrandPrimary, Font = new Font("Segoe UI", 8.2f, FontStyle.Bold), AutoSize = false, Height = 18 };
                    card.Controls.Add(more);
                    steps.Add((y, width) =>
                    {
                        more.SetBounds(16, y, width, 18);
                        return y + 26;
                    });
                }
                steps.Add((y, width) => y + 8);
            }

            AddGroup("Moderators", mods);
            AddGroup("Validators", vals);

            bool busy = false;
            void LayoutRows()
            {
                if (busy) return;
                busy = true;
                try
                {
                    card.AutoScrollPosition = Point.Empty;
                    var anchor = card.Controls.OfType<Label>().FirstOrDefault(l => Equals(l.Tag, "CardSubtitle"))
                                 ?? card.Controls.OfType<Label>().FirstOrDefault(l => Equals(l.Tag, "CardTitle"));
                    // Two passes: showing the vertical scrollbar narrows the client area, so lay out again at the new width.
                    for (int pass = 0; pass < 2; pass++)
                    {
                        int y = (anchor?.Bottom ?? 40) + 14;
                        int width = Math.Max(80, card.ClientSize.Width - 32);
                        foreach (var step in steps)
                            y = step(y, width);
                        card.AutoScrollMinSize = new Size(0, y + 8);
                        if (Math.Max(80, card.ClientSize.Width - 32) == width)
                            break;
                    }
                }
                finally { busy = false; }
            }

            card.ClientSizeChanged += (s, e) => LayoutRows();
            LayoutRows();
        }

        // ====================================================================
        // SCHOLARSHIPS
        // ====================================================================
        private Control BuildScholarshipsCrud()
        {
            var p = new Panel { AutoScroll = true };
            var items = _repo.GetScholarships();
            ScholarshipItem? selected = items.Count > 0 ? items[0] : null;

            var txtTitle = MakeTextBox(100);
            var txtProvider = MakeTextBox(100);
            var txtElig = MakeTextBox(1000);
            var txtReqs = MakeTextBox(1000);
            var dtpDeadline = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd", Font = new Font("Segoe UI", 9.5f) };
            var cmbStatus = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 9.5f), BackColor = ThemeManager.InputBg, ForeColor = ThemeManager.TextPrimary };
            cmbStatus.Items.AddRange(new object[] { "Open", "Close" });
            var txtDesc = MakeTextBox(1000, multiline: true, height: 84);

            var btnAdd = MakeButton("+ Add scholarship", ThemeManager.BrandPrimary, Color.White, 185, 34);
            btnAdd.Location = new Point(0, 0);
            var btnSave = MakeButton("Save changes", ThemeManager.BrandPrimary, Color.White, 140, 36);
            var btnDel = MakeButton("Delete", ThemeManager.DangerBg, ThemeManager.DangerFg, 100, 36);

            void LoadIntoEditor(ScholarshipItem? item)
            {
                selected = item;
                txtTitle.Text = item?.Title ?? "";
                txtProvider.Text = item?.Provider ?? "";
                txtElig.Text = item?.WhoCanApply ?? "GPA <= 2.00 (lower is better)";
                txtReqs.Text = item?.Requirements ?? "TOR, Valid ID";
                dtpDeadline.Value = ParseDate(item?.Deadline, DateTime.Today.AddMonths(2), dtpDeadline);
                cmbStatus.SelectedItem = item is not null && item.Status.Equals("Close", StringComparison.OrdinalIgnoreCase) ? "Close" : "Open";
                txtDesc.Text = item?.Description ?? "";
                btnSave.Text = item is null ? "Create scholarship" : "Save changes";
                btnDel.Enabled = item is not null;
            }

            var grid = CreateDataGrid(items);
            ConfigureGridColumns(grid,
                ("ScholarshipId", "ID"),
                ("Title", "Scholarship"),
                ("Provider", "Sponsor"),
                ("Status", "Status"),
                ("Deadline", "Deadline"),
                ("WhoCanApply", "Eligibility"),
                ("ApplicantsCount", "Applications"));

            bool suppress = false;
            grid.SelectionChanged += (s, e) =>
            {
                if (!suppress && grid.CurrentRow?.DataBoundItem is ScholarshipItem row)
                    LoadIntoEditor(row);
            };
            grid.CellClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].DataBoundItem is ScholarshipItem row)
                    LoadIntoEditor(row);
            };

            // "Add" starts a blank record. (It used to insert whatever was in the editor, i.e. a silent
            // duplicate of the currently selected scholarship.)
            btnAdd.Click += (s, e) =>
            {
                suppress = true;
                grid.ClearSelection();
                grid.CurrentCell = null;
                suppress = false;
                LoadIntoEditor(null);
                txtTitle.Focus();
            };

            btnSave.Click += (s, e) =>
            {
                string title = txtTitle.Text.Trim();
                string provider = txtProvider.Text.Trim();
                if (title.Length == 0) { Warn("Please enter the scholarship title.", txtTitle); return; }
                if (provider.Length == 0) { Warn("Please enter the sponsor / provider.", txtProvider); return; }

                string desc = txtDesc.Text.Trim();
                var candidate = new ScholarshipItem(
                    selected?.ScholarshipId ?? 0, title, CategoryFor(provider), cmbStatus.Text, provider, "Philippines",
                    desc, txtElig.Text.Trim(), txtReqs.Text.Trim(), dtpDeadline.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    desc, selected?.ApplicantsCount ?? 0, false);

                var result = selected is null
                    ? _repo.AddScholarship(candidate)
                    : _repo.UpdateScholarship(selected.Title, candidate, selected.ScholarshipId);
                if (!result.Ok)
                {
                    MessageBox.Show(result.Message, "Scholarships", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                NavigateTo("Scholarships");
            };

            btnDel.Click += (s, e) =>
            {
                if (selected is null) return;
                string linked = selected.ApplicantsCount > 0 ? $" It has {selected.ApplicantsCount} linked application(s), which will be preserved." : "";
                if (MessageBox.Show($"Close and archive scholarship '{selected.Title}'?{linked} It will no longer be available as an open listing.", "Archive scholarship?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return;

                var result = _repo.DeleteScholarship(selected.Title, selected.ScholarshipId);
                if (!result.Ok)
                {
                    MessageBox.Show(result.Message, "Scholarships", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                NavigateTo("Scholarships");
            };

            var tableCard = CreateCard(0, 46, 760, 440, "Scholarships (dbo.Scholarship · Full CRUD)", "Click a row to edit or delete in ScholarshipTrackerDB");
            tableCard.Controls.Add(grid);

            var side = CreateCard(778, 46, 374, 440, "Scholarship editor", "Insert, update, or delete record");
            BuildEditorLayout(side,
                new[]
                {
                    new EditorRow(("Title", txtTitle)),
                    new EditorRow(("Sponsor / provider", txtProvider)),
                    new EditorRow(("Eligibility", txtElig)),
                    new EditorRow(("Requirements", txtReqs)),
                    new EditorRow(("Deadline", dtpDeadline), ("Status", cmbStatus)),
                    new EditorRow(("Description", txtDesc))
                },
                btnSave, btnDel);

            LoadIntoEditor(selected);

            p.Controls.Add(btnAdd);
            p.Controls.Add(tableCard);
            p.Controls.Add(side);
            ConfigureResponsiveTablePage(p, tableCard, grid, side);
            return p;
        }

        // ====================================================================
        // MODERATORS / VALIDATORS
        // ====================================================================
        private Control BuildStaffCrud(string navKey, string roleLabel, List<StaffAccountItem> list)
        {
            var p = new Panel { AutoScroll = true };
            string role = roleLabel.ToLowerInvariant();
            StaffAccountItem? selected = list.Count > 0 ? list[0] : null;

            var txtName = MakeTextBox(100);
            var txtEmail = MakeTextBox(150);
            var cmbStatus = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 9.5f), BackColor = ThemeManager.InputBg, ForeColor = ThemeManager.TextPrimary };
            cmbStatus.Items.AddRange(new object[] { "Active", "Inactive" });

            var btnAdd = MakeButton($"+ Add {role}", ThemeManager.BrandPrimary, Color.White, 185, 34);
            btnAdd.Location = new Point(0, 0);
            var btnSave = MakeButton("Save changes", ThemeManager.BrandPrimary, Color.White, 140, 36);
            var btnDel = MakeButton("Delete", ThemeManager.DangerBg, ThemeManager.DangerFg, 100, 36);

            void LoadIntoEditor(StaffAccountItem? item)
            {
                selected = item;
                txtName.Text = item?.Name ?? "";
                txtEmail.Text = item?.Email ?? "";
                cmbStatus.SelectedItem = item is not null && item.Status.Equals("Inactive", StringComparison.OrdinalIgnoreCase) ? "Inactive" : "Active";
                btnSave.Text = item is null ? $"Create {role}" : "Save changes";
                btnDel.Enabled = item is not null;
            }

            var grid = CreateDataGrid(list);
            ConfigureGridColumns(grid,
                ("Id", "ID"),
                ("Name", "Name"),
                ("Email", "Email"),
                ("Status", "Status"));

            bool suppress = false;
            grid.SelectionChanged += (s, e) =>
            {
                if (!suppress && grid.CurrentRow?.DataBoundItem is StaffAccountItem item)
                    LoadIntoEditor(item);
            };
            grid.CellClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].DataBoundItem is StaffAccountItem item)
                    LoadIntoEditor(item);
            };

            btnAdd.Click += (s, e) =>
            {
                suppress = true;
                grid.ClearSelection();
                grid.CurrentCell = null;
                suppress = false;
                LoadIntoEditor(null);
                txtName.Focus();
            };

            btnSave.Click += (s, e) =>
            {
                string name = txtName.Text.Trim();
                string email = txtEmail.Text.Trim();
                if (name.Length == 0) { Warn($"Please enter the {role}'s full name.", txtName); return; }
                if (!IsValidEmail(email)) { Warn("Please enter a valid email address (for example name@scholarship.edu.ph).", txtEmail); return; }
                if (list.Any(x => !ReferenceEquals(x, selected) &&
                                  (x.Name.Equals(name, StringComparison.OrdinalIgnoreCase) || x.Email.Equals(email, StringComparison.OrdinalIgnoreCase))))
                {
                    Warn($"Another {role} already uses that name or email.", txtName);
                    return;
                }

                var item = new StaffAccountItem(
                    selected?.Id ?? 0, MakeInitials(name), name, email, selected?.Contact ?? "", roleLabel,
                    cmbStatus.Text, selected?.MetricCount ?? 0, selected?.MetricLabel ?? "0 records");
                var result = _repo.UpsertStaff(list, item, selected?.Name);
                if (!result.Ok)
                {
                    MessageBox.Show(result.Message, navKey, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                NavigateTo(navKey);
            };

            btnDel.Click += (s, e) =>
            {
                if (selected is null) return;
                if (MessageBox.Show($"Delete {role} '{selected.Name}'?", $"Delete {role}?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return;
                _repo.DeleteStaff(list, selected.Name, roleLabel);
                NavigateTo(navKey);
            };

            var tableCard = CreateCard(0, 46, 760, 440, $"{navKey} (dbo.{roleLabel} · Full CRUD)", $"Manage {role} accounts in SQL Server");
            tableCard.Controls.Add(grid);

            var side = CreateCard(778, 46, 374, 440, $"{roleLabel} editor", "Update or remove account");
            BuildEditorLayout(side,
                new[]
                {
                    new EditorRow(("Full name", txtName)),
                    new EditorRow(("Email", txtEmail)),
                    new EditorRow(("Account status", cmbStatus))
                },
                btnSave, btnDel);

            LoadIntoEditor(selected);

            p.Controls.Add(btnAdd);
            p.Controls.Add(tableCard);
            p.Controls.Add(side);
            ConfigureResponsiveTablePage(p, tableCard, grid, side);
            return p;
        }

        // ====================================================================
        // APPLICANTS
        // ====================================================================
        private Control BuildApplicantsSqlCrud()
        {
            var p = new Panel { AutoScroll = true };
            var dt = _repo.GetTableOrFallback("Applicant");
            int? selectedId = null;

            var txtName = MakeTextBox(100);
            var txtAge = MakeTextBox(3);
            var txtGpa = MakeTextBox(4);
            var txtContact = MakeTextBox(150);
            var txtProg = MakeTextBox(200);
            var txtSchool = MakeTextBox(250);
            var txtFamily = MakeTextBox(500, multiline: true, height: 64);

            var btnAdd = MakeButton("+ Add applicant", ThemeManager.BrandPrimary, Color.White, 185, 34);
            btnAdd.Location = new Point(0, 0);
            var btnSave = MakeButton("Save changes", ThemeManager.BrandPrimary, Color.White, 140, 36);
            var btnDel = MakeButton("Delete", ThemeManager.DangerBg, ThemeManager.DangerFg, 100, 36);

            void LoadRow(DataRowView? row)
            {
                selectedId = row is null ? null : Convert.ToInt32(row["applicant_id"]);
                txtName.Text = row?["applicant_name"]?.ToString() ?? "";
                txtAge.Text = row?["applicant_age"]?.ToString() ?? "19";
                txtGpa.Text = row is not null && row["applicant_gpa"] is decimal gpaValue ? gpaValue.ToString("0.00", CultureInfo.InvariantCulture) : "1.75";
                txtContact.Text = row?["applicant_contact_info"]?.ToString() ?? "";
                txtProg.Text = row?["applicant_program"]?.ToString() ?? "BS Information Technology";
                txtSchool.Text = row?["current_school"]?.ToString() ?? "Pamantasan ng Lungsod ng Valenzuela";
                txtFamily.Text = row?["family_background"]?.ToString() ?? "";
                btnSave.Text = row is null ? "Create applicant" : "Save changes";
                btnDel.Enabled = row is not null;
            }

            var grid = CreateDataGrid(dt);
            ConfigureGridColumns(grid,
                ("applicant_id", "ID"),
                ("applicant_name", "Name"),
                ("applicant_age", "Age"),
                ("applicant_gpa", "GPA (1.00 best)"),
                ("applicant_program", "Program"),
                ("applicant_contact_info", "Contact"),
                ("current_school", "School"));

            bool suppress = false;
            grid.SelectionChanged += (s, e) =>
            {
                if (!suppress && grid.CurrentRow?.DataBoundItem is DataRowView drv)
                    LoadRow(drv);
            };
            grid.CellClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].DataBoundItem is DataRowView drv)
                    LoadRow(drv);
            };

            btnAdd.Click += (s, e) =>
            {
                suppress = true;
                grid.ClearSelection();
                grid.CurrentCell = null;
                suppress = false;
                LoadRow(null);
                txtName.Focus();
            };

            btnSave.Click += (s, e) =>
            {
                string name = txtName.Text.Trim();
                if (name.Length == 0) { Warn("Please enter the applicant's name.", txtName); return; }
                if (!int.TryParse(txtAge.Text.Trim(), out int age) || age < 15 || age > 100) { Warn("Age must be a whole number between 15 and 100.", txtAge); return; }
                if (!TryParseGpa(txtGpa.Text, out decimal gpa) || gpa < 1.00m || gpa > 5.00m) { Warn("GPA must be a number between 1.00 and 5.00. Lower numerical grades are better; scholarship thresholds determine eligibility.", txtGpa); return; }

                var res = selectedId.HasValue
                    ? _repo.UpdateApplicantInSql(selectedId.Value, name, age, txtContact.Text.Trim(), txtProg.Text.Trim(), gpa, txtSchool.Text.Trim(), txtFamily.Text.Trim())
                    : _repo.InsertApplicantToSql(name, age, txtContact.Text.Trim(), txtProg.Text.Trim(), gpa, txtSchool.Text.Trim(), txtFamily.Text.Trim());

                // "SavedToSql == false" is also the normal offline-fallback result, which is a success
                // for the session table; a rejected save (duplicate/too long) is the only real failure.
                bool applied = res.SavedToSql || res.Message.Contains("local session", StringComparison.OrdinalIgnoreCase);
                MessageBox.Show(res.Message, "Applicant SQL", MessageBoxButtons.OK, applied ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                if (applied)
                    NavigateTo("Applicants");
            };

            btnDel.Click += (s, e) =>
            {
                if (!selectedId.HasValue) return;
                if (MessageBox.Show($"Delete applicant #{selectedId.Value} ({txtName.Text.Trim()})? Their applications, documents and notifications will be deleted too.", "Delete applicant?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return;

                var res = _repo.DeleteApplicantFromSql(selectedId.Value);
                bool applied = res.DeletedFromSql || res.Message.Contains("local session", StringComparison.OrdinalIgnoreCase);
                MessageBox.Show(res.Message, "Applicant SQL", MessageBoxButtons.OK, applied ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                if (applied)
                    NavigateTo("Applicants");
            };

            var tableCard = CreateCard(0, 46, 760, 440, "Applicants (ScholarshipTrackerDB.dbo.Applicant)", "Connected to SQL Server with automatic seed fallback");
            tableCard.Controls.Add(grid);

            var side = CreateCard(778, 46, 374, 440, "SQL Applicant record", "Insert, update, or delete applicant row");
            BuildEditorLayout(side,
                new[]
                {
                    new EditorRow(("Full name", txtName)),
                    new EditorRow(("Age", txtAge), ("GPA (1.00 best; 1.00–5.00 scale)", txtGpa)),
                    new EditorRow(("Contact", txtContact)),
                    new EditorRow(("Program", txtProg)),
                    new EditorRow(("Current school", txtSchool)),
                    new EditorRow(("Family background", txtFamily))
                },
                btnSave, btnDel);

            if (dt.DefaultView.Count > 0)
                LoadRow(dt.DefaultView[0]);
            else
                LoadRow(null);

            p.Controls.Add(btnAdd);
            p.Controls.Add(tableCard);
            p.Controls.Add(side);
            ConfigureResponsiveTablePage(p, tableCard, grid, side);
            return p;
        }

        // ====================================================================
        // VALIDATOR REPORTS, AUDIT MONITORING, AND BROADCAST NOTIFICATIONS
        // ====================================================================
        private Control BuildValidatorReportsView()
        {
            var page = new Panel { AutoScroll = true };
            var reports = _repo.GetValidatorReports(AuthenticatedAccountId);
            var listCard = CreateCard(0, 0, 700, 560, "Validator reports", "Allegations require Admin investigation; reports do not prove fraud");
            var grid = CreateDataGrid(reports);
            ConfigureGridColumns(grid, ("ReportId", "Report"), ("Applicant", "Applicant"), ("Validator", "Reported by"),
                ("Reason", "Reason"), ("Status", "Status"), ("Submitted", "Submitted"));
            listCard.Controls.Add(grid);
            page.Controls.Add(listCard);

            var detailsCard = CreateCard(716, 0, 436, 560, "Investigation review", "Select a report");
            detailsCard.AutoScroll = true;
            var details = new TextBox
            {
                Location = new Point(16, 62), Size = new Size(404, 152), Multiline = true, ReadOnly = true,
                WordWrap = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Segoe UI", 8.8f),
                BackColor = ThemeManager.CardBg, ForeColor = ThemeManager.TextPrimary
            };
            var status = new ComboBox { Location = new Point(16, 224), Size = new Size(404, 30), DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 9f) };
            status.Items.AddRange(new object[] { "Submitted", "Under Investigation", "Resolved", "Dismissed" });
            var outcome = new TextBox { Location = new Point(16, 264), Size = new Size(404, 86), Multiline = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, PlaceholderText = "Admin findings, decision, and reason", Font = new Font("Segoe UI", 8.8f), BackColor = ThemeManager.InputBg, ForeColor = ThemeManager.TextPrimary };
            var notifyApplicant = new CheckBox { Text = "Notify Applicant if placed under investigation", Location = new Point(16, 354), Size = new Size(404, 34), ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 8f) };
            var save = MakeButton("Save investigation outcome", ThemeManager.BrandPrimary, Color.White, 404, 38);
            save.Location = new Point(16, 392);
            var suspend = MakeButton("Suspend Applicant account", ThemeManager.DangerBg, ThemeManager.DangerFg, 196, 38);
            suspend.Location = new Point(16, 438);
            var reactivate = MakeButton("Reactivate account", ThemeManager.SuccessBg, ThemeManager.SuccessFg, 196, 38);
            reactivate.Location = new Point(224, 438);
            var downloadEvidence = MakeButton("Download evidence", ThemeManager.BrandSoftBg, ThemeManager.BrandPrimary, 180, 34);
            downloadEvidence.Location = new Point(16, 484);
            detailsCard.Controls.AddRange(new Control[] { details, status, outcome, notifyApplicant, save, suspend, reactivate, downloadEvidence });
            page.Controls.Add(detailsCard);
            ValidatorReportItem? selected = null;

            void SelectReport(ValidatorReportItem report)
            {
                selected = report;
                string applicantProfile;
                try
                {
                    var profile = _repo.GetApplicantProfileForStaff(AuthenticatedAccountId, PortalRole.Admin, report.ApplicantId);
                    applicantProfile = $"Name: {profile.Name}; Age: {profile.Age}; Contact: {profile.Contact}; Program: {profile.Program}; GPA: {profile.Gpa:F2} (1.00 is best); School: {profile.School}; Family: {profile.FamilyBg}";
                }
                catch (InvalidOperationException ex)
                {
                    applicantProfile = $"Applicant profile unavailable: {ex.Message}";
                }
                detailsCard.Controls.OfType<Label>().First(label => Equals(label.Tag, "CardSubtitle")).Text = $"Report #{report.ReportId} · {report.Applicant}";
                details.Text = $@"ALLEGATION — NOT A FINDING
Submitted: {report.Submitted}
Reporting Validator: {report.Validator}
Applicant: {report.Applicant} (#{report.ApplicantId})
Related document ID: {(report.DocumentId?.ToString() ?? "None")}

Applicant record:
{applicantProfile}

Reason: {report.Reason}
Details: {report.Details}
Evidence notes: {(string.IsNullOrWhiteSpace(report.EvidenceText) ? "None provided" : report.EvidenceText)}
Evidence file: {(string.IsNullOrWhiteSpace(report.EvidenceFileName) ? "None attached" : report.EvidenceFileName)}
Current status: {report.Status}
Prior Admin outcome: {report.Outcome}";
                status.SelectedItem = report.Status;
                outcome.Text = report.Outcome;
                notifyApplicant.Checked = report.Status == "Under Investigation";
                downloadEvidence.Enabled = report.EvidenceContent is { Length: > 0 };
            }

            grid.SelectionChanged += (s, e) =>
            {
                if (grid.CurrentRow?.DataBoundItem is ValidatorReportItem report)
                    SelectReport(report);
            };
            if (reports.Count > 0)
            {
                grid.ClearSelection();
                grid.Rows[0].Selected = true;
                if (grid.Columns.Count > 0) grid.CurrentCell = grid.Rows[0].Cells.Cast<DataGridViewCell>().First(cell => cell.Visible);
                SelectReport(reports[0]);
            }
            save.Click += (s, e) =>
            {
                if (selected is null) { MessageBox.Show("Select a report first.", "Admin", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                if (notifyApplicant.Checked && status.Text == "Under Investigation" && string.IsNullOrWhiteSpace(outcome.Text))
                {
                    MessageBox.Show("Provide the reason and relevant details before notifying the Applicant.", "Admin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                try
                {
                    _repo.UpdateValidatorReport(AuthenticatedAccountId, selected.ReportId, status.Text, outcome.Text.Trim(), notifyApplicant.Checked);
                    MessageBox.Show("Investigation status and outcome saved.", "Admin", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    NavigateTo("Validator Reports");
                }
                catch (InvalidOperationException ex)
                {
                    MessageBox.Show(ex.Message, "Admin report review", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            suspend.Click += (s, e) =>
            {
                if (selected is null) { MessageBox.Show("Select a report and Applicant first.", "Admin", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                if (string.IsNullOrWhiteSpace(outcome.Text)) { MessageBox.Show("Record the authorized Admin decision and reason before suspension.", "Admin", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                if (MessageBox.Show($"Suspend {selected.Applicant}'s account based on your Admin decision? A Validator report alone is not sufficient.", "Confirm Admin account action", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                try
                {
                    _repo.SetApplicantAccountActive(AuthenticatedAccountId, selected.ApplicantId, false, outcome.Text.Trim());
                    MessageBox.Show("Applicant account suspended by Admin decision.", "Admin", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    NavigateTo("Validator Reports");
                }
                catch (InvalidOperationException ex) { MessageBox.Show(ex.Message, "Admin account action", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            };
            reactivate.Click += (s, e) =>
            {
                if (selected is null) { MessageBox.Show("Select an Applicant report first.", "Admin", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                if (string.IsNullOrWhiteSpace(outcome.Text)) { MessageBox.Show("Record the reason for reactivation.", "Admin", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                try
                {
                    _repo.SetApplicantAccountActive(AuthenticatedAccountId, selected.ApplicantId, true, outcome.Text.Trim());
                    MessageBox.Show("Applicant account reactivated.", "Admin", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    NavigateTo("Validator Reports");
                }
                catch (InvalidOperationException ex) { MessageBox.Show(ex.Message, "Admin account action", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            };
            downloadEvidence.Click += (s, e) =>
            {
                if (selected?.EvidenceContent is not { Length: > 0 } content) return;
                using var dialog = new SaveFileDialog { FileName = Path.GetFileName(selected.EvidenceFileName), Title = "Save report evidence" };
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    try { File.WriteAllBytes(dialog.FileName, content); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { MessageBox.Show(ex.Message, "Evidence download", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                }
            };
            detailsCard.SizeChanged += (s, e) =>
            {
                int width = Math.Max(1, detailsCard.ClientSize.Width - 32);
                details.Width = status.Width = outcome.Width = notifyApplicant.Width = save.Width = width;
                suspend.Width = reactivate.Width = Math.Max(1, (width - 8) / 2);
                reactivate.Left = suspend.Right + 8;
                details.Height = Math.Max(180, Math.Min(260, detailsCard.ClientSize.Height / 2));
                status.Top = details.Bottom + 10;
                outcome.Top = status.Bottom + 10;
                notifyApplicant.Top = outcome.Bottom + 8;
                save.Top = notifyApplicant.Bottom + 8;
                suspend.Top = reactivate.Top = save.Bottom + 8;
                downloadEvidence.Top = suspend.Bottom + 8;
                detailsCard.AutoScrollMinSize = new Size(0, downloadEvidence.Bottom + 12);
            };
            ConfigureResponsiveTablePage(page, listCard, grid, detailsCard);
            return page;
        }

        private Control BuildActivityMonitoringView()
        {
            var page = new Panel { AutoScroll = true };
            var records = _repo.GetWorkflowActivity(AuthenticatedAccountId, string.Empty, null, string.Empty, null, null);
            var currentDocuments = _repo.GetDocuments();
            var currentApplications = _repo.GetApplications();
            int recordedDocumentReviews = records.Count(item => item.ActivityType == "Document verification/review");
            int recordedApplicationDecisions = records.Count(item => item.ActivityType == "Application status changed");
            string currentStatusSummary = $"Recorded Validator document reviews: {recordedDocumentReviews} · Moderator application decisions: {recordedApplicationDecisions}. Current documents — pending: {currentDocuments.Count(item => item.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase) || item.Status.Equals("Submitted", StringComparison.OrdinalIgnoreCase))}, completed: {currentDocuments.Count(item => item.Status.Equals("Verified", StringComparison.OrdinalIgnoreCase) || item.Status.Equals("Validated", StringComparison.OrdinalIgnoreCase) || item.Status.Equals("Reviewed", StringComparison.OrdinalIgnoreCase))}, returned: {currentDocuments.Count(item => item.Status.Equals("Returned for Correction", StringComparison.OrdinalIgnoreCase))}. Applications — pending: {currentApplications.Count(item => item.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase))}, approved: {currentApplications.Count(item => item.Status.Equals("Approved", StringComparison.OrdinalIgnoreCase))}, rejected: {currentApplications.Count(item => item.Status.Equals("Rejected", StringComparison.OrdinalIgnoreCase))}.";
            var filterCard = CreateCard(0, 0, 1152, 142, "Staff activity monitoring", "Filter actual Validator and Moderator actions by role, user, activity, and date");
            var role = new ComboBox { Location = new Point(16, 78), Size = new Size(150, 30), DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 9f) };
            role.Items.Add("All roles"); role.Items.AddRange(new object[] { "Validator", "Moderator", "Admin" }); role.SelectedIndex = 0;
            var user = new ComboBox { Location = new Point(176, 78), Size = new Size(210, 30), DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 9f) };
            user.Items.Add("All users"); user.SelectedIndex = 0;
            var activityType = new ComboBox { Location = new Point(396, 78), Size = new Size(230, 30), DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 9f) };
            activityType.Items.Add("All activity"); activityType.SelectedIndex = 0;
            var from = new DateTimePicker { Location = new Point(636, 78), Size = new Size(150, 30), ShowCheckBox = true, Checked = false, Format = DateTimePickerFormat.Short };
            var to = new DateTimePicker { Location = new Point(796, 78), Size = new Size(150, 30), ShowCheckBox = true, Checked = false, Format = DateTimePickerFormat.Short };
            var refresh = MakeButton("Apply filters", ThemeManager.BrandPrimary, Color.White, 150, 32);
            refresh.Location = new Point(962, 77);
            filterCard.Controls.AddRange(new Control[] { role, user, activityType, from, to, refresh });

            var tableCard = CreateCard(0, 158, 1152, 560, "Activity records", currentStatusSummary);
            var grid = CreateDataGrid(records);
            ConfigureGridColumns(grid, ("CreatedAt", "Date"), ("Role", "Role"), ("Actor", "User"),
                ("ActivityType", "Activity"), ("Target", "Target"), ("Status", "Status"), ("Details", "Details"));
            tableCard.Controls.Add(grid);
            page.Controls.AddRange(new Control[] { filterCard, tableCard });

            var userItems = records.Select(item => new { item.ActorAccountId, Label = $"{item.Actor} (#{item.ActorAccountId})" })
                .DistinctBy(item => item.ActorAccountId).ToList();
            foreach (var item in userItems) user.Items.Add(item.Label);
            foreach (string value in records.Select(item => item.ActivityType).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(value => value)) activityType.Items.Add(value);
            void ApplyFilters()
            {
                string roleFilter = role.SelectedIndex <= 0 ? string.Empty : role.Text;
                long? actorId = null;
                if (user.SelectedIndex > 0 && user.SelectedIndex - 1 < userItems.Count)
                    actorId = userItems[user.SelectedIndex - 1].ActorAccountId;
                string activityFilter = activityType.SelectedIndex <= 0 ? string.Empty : activityType.Text;
                DateTime? fromDate = from.Checked ? from.Value.Date : null;
                DateTime? toDate = to.Checked ? to.Value.Date : null;
                if (fromDate.HasValue && toDate.HasValue && fromDate.Value > toDate.Value)
                {
                    MessageBox.Show("The start date must not be later than the end date.", "Activity filters", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                try
                {
                    grid.DataSource = _repo.GetWorkflowActivity(AuthenticatedAccountId, roleFilter, actorId, activityFilter, fromDate, toDate);
                    ConfigureGridColumns(grid, ("CreatedAt", "Date"), ("Role", "Role"), ("Actor", "User"),
                        ("ActivityType", "Activity"), ("Target", "Target"), ("Status", "Status"), ("Details", "Details"));
                }
                catch (InvalidOperationException ex) { MessageBox.Show(ex.Message, "Activity monitoring", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
            refresh.Click += (s, e) => ApplyFilters();
            return page;
        }

        private Control BuildSecurityNotificationsView()
        {
            var page = new Panel { AutoScroll = true };
            var card = CreateCard(0, 0, 760, 560, "System security notification", "Broadcast an actual security notice to selected active roles");
            card.AutoScroll = true;
            var title = new TextBox { Location = new Point(16, 82), Size = new Size(680, 32), MaxLength = 200, Font = new Font("Segoe UI", 9.5f), BackColor = ThemeManager.InputBg, ForeColor = ThemeManager.TextPrimary };
            var message = new TextBox { Location = new Point(16, 142), Size = new Size(680, 150), Multiline = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Segoe UI", 9f), BackColor = ThemeManager.InputBg, ForeColor = ThemeManager.TextPrimary, PlaceholderText = "Describe the concern, relevant dates, and recommended protective steps." };
            var roles = new CheckedListBox { Location = new Point(16, 332), Size = new Size(680, 132), CheckOnClick = true, Font = new Font("Segoe UI", 9f), BackColor = ThemeManager.CardBg, ForeColor = ThemeManager.TextPrimary };
            foreach (PortalRole targetRole in Enum.GetValues<PortalRole>()) roles.Items.Add(targetRole, true);
            var send = MakeButton("Send notification to selected roles", ThemeManager.BrandPrimary, Color.White, 680, 42);
            send.Location = new Point(16, 480);
            card.Controls.AddRange(new Control[]
            {
                new Label { Text = "Notification title", Location = new Point(16, 58), AutoSize = true, ForeColor = ThemeManager.TextPrimary }, title,
                new Label { Text = "Message and relevant details", Location = new Point(16, 118), AutoSize = true, ForeColor = ThemeManager.TextPrimary }, message,
                new Label { Text = "Recipients", Location = new Point(16, 308), AutoSize = true, ForeColor = ThemeManager.TextPrimary }, roles, send
            });
            send.Click += (s, e) =>
            {
                var selectedRoles = roles.CheckedItems.Cast<PortalRole>().ToArray();
                try
                {
                    int sentCount = _repo.SendAdminBroadcastNotifications(AuthenticatedAccountId, selectedRoles, title.Text.Trim(), message.Text.Trim());
                    MessageBox.Show($"Notification delivered to {sentCount} active account(s) across the selected roles.", "Security notification", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    title.Clear(); message.Clear();
                }
                catch (InvalidOperationException ex) { MessageBox.Show(ex.Message, "Security notification", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            };
            page.Controls.Add(card);
            void LayoutBroadcastForm()
            {
                card.Width = Math.Max(400, page.ClientSize.Width - 16);
                int fieldWidth = Math.Max(1, card.ClientSize.Width - 32);
                title.Width = message.Width = roles.Width = send.Width = fieldWidth;
                roles.Height = 132;
                send.Top = roles.Bottom + 16;
                card.AutoScrollMinSize = new Size(0, send.Bottom + 20);
            }
            page.SizeChanged += (s, e) => LayoutBroadcastForm();
            card.SizeChanged += (s, e) => LayoutBroadcastForm();
            LayoutBroadcastForm();
            return page;
        }

        // ====================================================================
        // NOTIFICATIONS
        // ====================================================================
        private Control BuildNotificationsCrud()
        {
            return CreateRoleNotificationsView(
                _repo.GetNotifications(PortalRole.Admin, AuthenticatedAccountId),
                () => _repo.GetNotifications(PortalRole.Admin, AuthenticatedAccountId),
                id => _repo.MarkNotificationRead(id, PortalRole.Admin, AuthenticatedAccountId),
                () => _repo.MarkAllNotificationsRead(PortalRole.Admin, AuthenticatedAccountId),
                (detailCard, ctx) =>
                {
                    var btnCompose = MakeButton("Send New Broadcast Notification", ThemeManager.BrandPrimary, Color.White, 250, 36);
                    btnCompose.Location = new Point(18, 464);
                    btnCompose.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
                    btnCompose.Click += (s, e) => NavigateTo("Security Notifications");
                    detailCard.Controls.Add(btnCompose);
                });
        }

        // ====================================================================
        // Shared editor / grid helpers
        // ====================================================================
        private sealed class EditorRow
        {
            public EditorRow(params (string Label, Control Input)[] cells) { Cells = cells; }
            public (string Label, Control Input)[] Cells { get; }
        }

        /// <summary>
        /// Adds labelled fields and the primary/secondary buttons to an editor card and keeps them laid out
        /// (full card width, stacked under the card heading, scrolling if the card is short) whenever the card resizes.
        /// </summary>
        private static void BuildEditorLayout(Panel card, IReadOnlyList<EditorRow> rows, Button primary, Button secondary, Button? topButton = null)
        {
            card.Tag = "LayoutAdjusted";
            card.AutoScroll = true;

            var labelRows = new List<Label[]>();
            foreach (var row in rows)
            {
                var labels = new Label[row.Cells.Length];
                for (int i = 0; i < row.Cells.Length; i++)
                {
                    labels[i] = new Label
                    {
                        Text = row.Cells[i].Label,
                        AutoSize = false,
                        Height = 18,
                        ForeColor = ThemeManager.TextSecondary,
                        BackColor = Color.Transparent,
                        Font = new Font("Segoe UI", 8.2f, FontStyle.Bold)
                    };
                    card.Controls.Add(labels[i]);
                    card.Controls.Add(row.Cells[i].Input);
                }
                labelRows.Add(labels);
            }
            if (topButton is not null)
                card.Controls.Add(topButton);
            card.Controls.Add(primary);
            card.Controls.Add(secondary);

            bool busy = false;
            void ApplyLayout()
            {
                if (busy) return;
                busy = true;
                try
                {
                    card.AutoScrollPosition = Point.Empty;
                    var anchor = card.Controls.OfType<Label>().FirstOrDefault(l => Equals(l.Tag, "CardSubtitle"))
                                 ?? card.Controls.OfType<Label>().FirstOrDefault(l => Equals(l.Tag, "CardTitle"));
                    // Two passes: showing the vertical scrollbar narrows the client area, so lay out again at the new width.
                    for (int pass = 0; pass < 2; pass++)
                    {
                        int y = (anchor?.Bottom ?? 40) + 14;
                        int width = Math.Max(120, card.ClientSize.Width - 32);
                        const int columnGap = 10;

                        if (topButton is not null)
                        {
                            topButton.SetBounds(16, y, width, 34);
                            y += 34 + 12;
                        }

                        for (int r = 0; r < rows.Count; r++)
                        {
                            var cells = rows[r].Cells;
                            int cellWidth = (width - columnGap * (cells.Length - 1)) / cells.Length;
                            int rowHeight = 0;
                            for (int c = 0; c < cells.Length; c++)
                            {
                                int x = 16 + c * (cellWidth + columnGap);
                                var input = cells[c].Input;
                                labelRows[r][c].SetBounds(x, y, cellWidth, 18);
                                input.SetBounds(x, y + 20, cellWidth, input.Height);
                                rowHeight = Math.Max(rowHeight, input.Height);
                            }
                            y += 20 + rowHeight + 10;
                        }

                        y += 6;
                        int primaryWidth = (width - 8) * 3 / 5;
                        primary.SetBounds(16, y, primaryWidth, 36);
                        secondary.SetBounds(16 + primaryWidth + 8, y, width - primaryWidth - 8, 36);
                        card.AutoScrollMinSize = new Size(0, y + 36 + 16);
                        if (Math.Max(120, card.ClientSize.Width - 32) == width)
                            break;
                    }
                }
                finally { busy = false; }
            }

            card.ClientSizeChanged += (s, e) => ApplyLayout();
            ApplyLayout();
        }

        private static DataGridView CreateDataGrid(object dataSource) => new DataGridView
        {
            Location = new Point(16, 62),
            Size = new Size(728, 360),
            BackgroundColor = ThemeManager.CardBg,
            BorderStyle = BorderStyle.FixedSingle,
            RowHeadersVisible = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            DataSource = dataSource
        };

        private static TextBox MakeTextBox(int maxLength, bool multiline = false, int height = 0)
        {
            var box = new TextBox
            {
                MaxLength = maxLength,
                Font = new Font("Segoe UI", 9.5f),
                BackColor = ThemeManager.InputBg,
                ForeColor = ThemeManager.TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Multiline = multiline,
                AcceptsReturn = multiline
            };
            if (multiline)
            {
                box.ScrollBars = ScrollBars.Vertical;
                box.Height = height > 0 ? height : 80;
            }
            return box;
        }

        private static Button MakeButton(string text, Color back, Color fore, int width, int height)
        {
            var button = new Button
            {
                Text = text,
                Size = new Size(width, height),
                BackColor = back,
                ForeColor = fore,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderSize = 0;
            return button;
        }

        private static void Warn(string message, Control? focus = null)
        {
            MessageBox.Show(message, "Please check the form", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            focus?.Focus();
        }

        private static DateTime ParseDate(string? text, DateTime fallback, DateTimePicker picker)
        {
            if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) &&
                parsed >= picker.MinDate && parsed <= picker.MaxDate)
                return parsed.Date;
            return fallback;
        }

        private static bool TryParseGpa(string text, out decimal gpa)
        {
            string trimmed = text.Trim();
            return decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.CurrentCulture, out gpa) ||
                   decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out gpa);
        }

        private static bool IsValidEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return false;
            try
            {
                var address = new System.Net.Mail.MailAddress(email);
                return address.Address == email && email.IndexOf('.', email.IndexOf('@')) > 0;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        // Matches how DatabaseRepository.GetScholarships derives the category from the sponsor.
        private static string CategoryFor(string provider) =>
            provider.Equals("Government", StringComparison.OrdinalIgnoreCase) ? "GOVERNMENT" : "FOUNDATION";

        private static string MakeInitials(string name)
        {
            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2) return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
            return name.Length >= 2 ? name[..2].ToUpperInvariant() : "ST";
        }
    }
}
