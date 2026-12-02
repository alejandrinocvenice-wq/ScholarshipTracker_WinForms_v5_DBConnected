using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using ScholarshipTracker.WinForms.Shared;

namespace ScholarshipTracker.WinForms.Portals.Admin
{
    public class AdminPortalForm : RoleWorkspaceForm
    {
        private readonly DatabaseRepository _repo = new();

        public AdminPortalForm(string name, string initials)
            : base("Admin", name, initials) { }

        protected override IEnumerable<(string Section, string Key, string Label)> GetNavigationItems() => new[]
        {
            ("Workspace", "Dashboard", "Dashboard"),
            ("Workspace", "Scholarships", "Scholarships"),
            ("Workspace", "Moderators", "Moderators"),
            ("Workspace", "Validators", "Validators"),
            ("Workspace", "Applicants", "Applicants"),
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
                ("ApplicantsCount", "Applications"));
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
                txtElig.Text = item?.WhoCanApply ?? "GPA > 2.00";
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
                string linked = selected.ApplicantsCount > 0 ? $" Its {selected.ApplicantsCount} application(s) will also be removed." : "";
                if (MessageBox.Show($"Delete scholarship '{selected.Title}'?{linked} This action cannot be undone.", "Delete scholarship?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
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
                ("applicant_gpa", "GPA"),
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
                if (!TryParseGpa(txtGpa.Text, out decimal gpa) || gpa < 1.00m || gpa > 5.00m) { Warn("GPA must be a number between 1.00 and 5.00.", txtGpa); return; }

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
                    new EditorRow(("Age", txtAge), ("GPA", txtGpa)),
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
        // NOTIFICATIONS
        // ====================================================================
        private Control BuildNotificationsCrud()
        {
            var items = _repo.GetNotifications(PortalRole.Admin);
            return CreateRoleNotificationsView(items, (details, context) =>
            {
                foreach (Control control in details.Controls)
                {
                    if (Equals(control.Tag, "NotificationCategory") || Equals(control.Tag, "NotificationStatus") ||
                        Equals(control.Tag, "NotificationReceived") || Equals(control.Tag, "NotificationMessage"))
                    {
                        control.Visible = false;
                    }
                }

                var txtTitle = MakeTextBox(120);
                var txtCategory = MakeTextBox(60);
                var txtMessage = MakeTextBox(1000, multiline: true, height: 150);
                txtMessage.ScrollBars = ScrollBars.Vertical;

                var btnNew = MakeButton("+ New notification", ThemeManager.BrandSoftBg, ThemeManager.BrandPrimary, 200, 34);
                var btnSave = MakeButton("Save changes", ThemeManager.BrandPrimary, Color.White, 140, 36);
                var btnDelete = MakeButton("Delete", ThemeManager.DangerBg, ThemeManager.DangerFg, 100, 36);
                bool isNew = false;

                void LoadEditor(NotificationItem? item, bool newMode)
                {
                    isNew = newMode || item is null;
                    txtTitle.Text = isNew ? "" : item!.Title;
                    txtCategory.Text = isNew ? "System activity" : item!.Category;
                    txtMessage.Text = isNew ? "" : item!.Message;
                    btnSave.Text = isNew ? "Publish notification" : "Save changes";
                    btnDelete.Enabled = !isNew;
                }

                btnNew.Click += (s, e) =>
                {
                    LoadEditor(null, true);
                    txtTitle.Focus();
                };

                btnSave.Click += (s, e) =>
                {
                    string title = txtTitle.Text.Trim();
                    if (title.Length == 0) { Warn("Please enter a notification title.", txtTitle); return; }
                    string category = string.IsNullOrWhiteSpace(txtCategory.Text) ? "System activity" : txtCategory.Text.Trim();

                    NotificationItem? selected = context.SelectedItem;
                    if (isNew || selected is null)
                        _repo.AddOrUpdateSystemNotification(new NotificationItem(0, 7, title, txtMessage.Text.Trim(), category, "Just now", true));
                    else
                        _repo.AddOrUpdateSystemNotification(
                            new NotificationItem(selected.NotificationId, selected.ApplicantId, title, txtMessage.Text.Trim(), category, "Updated just now", true), selected);
                    NavigateTo("Notifications");
                };

                btnDelete.Click += (s, e) =>
                {
                    NotificationItem? selected = context.SelectedItem;
                    if (!isNew && selected is not null &&
                        MessageBox.Show($"Delete notification '{selected.Title}'?", "Delete notification?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                    {
                        _repo.DeleteSystemNotification(selected);
                        NavigateTo("Notifications");
                    }
                };

                // The first notification is selected before this callback runs, so the editor has to be
                // filled explicitly; later selections arrive through the event.
                context.SelectionChanged += item => LoadEditor(item, false);

                BuildEditorLayout(details,
                    new[]
                    {
                        new EditorRow(("Title", txtTitle)),
                        new EditorRow(("Category", txtCategory)),
                        new EditorRow(("Message", txtMessage))
                    },
                    btnSave, btnDelete, btnNew);

                LoadEditor(context.SelectedItem, false);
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
