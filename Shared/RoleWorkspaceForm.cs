using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ScholarshipTracker.WinForms.Shared
{
    public abstract class RoleWorkspaceForm : Form
    {
        protected Panel SidebarPanel { get; private set; } = null!;
        protected Panel TopHeaderPanel { get; private set; } = null!;
        protected Panel ContentHostPanel { get; private set; } = null!;
        protected Label BreadcrumbLabel { get; private set; } = null!;
        protected Label PageTitleLabel { get; private set; } = null!;
        protected TextBox GlobalSearchBox { get; private set; } = null!;

        private readonly string _rolePrefix;
        protected string UserName { get; }
        protected string UserInitials { get; }
        protected long AuthenticatedAccountId { get; }
        private readonly Dictionary<string, Button> _navButtons = new();
        private string _activeNavKey = "Dashboard";

        protected RoleWorkspaceForm(string rolePrefix, string userName, string userInitials, long authenticatedAccountId)
        {
            if (authenticatedAccountId <= 0)
                throw new InvalidOperationException("A valid authenticated account is required to open this workspace.");

            _rolePrefix = rolePrefix;
            UserName = userName;
            UserInitials = userInitials;
            AuthenticatedAccountId = authenticatedAccountId;

            Text = $"Scholarship Tracker — {rolePrefix} Portal";
            Size = new Size(1460, 920);
            MinimumSize = new Size(1220, 760);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;

            BuildShell();
        }

        protected abstract IEnumerable<(string Section, string Key, string Label)> GetNavigationItems();
        protected abstract Control BuildPageContent(string navKey);

        private void BuildShell()
        {
            while (Controls.Count > 0)
                Controls[0].Dispose();
            BackColor = ThemeManager.AppBg;

            SidebarPanel = new Panel
            {
                Dock = DockStyle.Left,
                Width = 236,
                BackColor = ThemeManager.SidebarBg,
                Padding = new Padding(12)
            };
            SidebarPanel.Paint += (s, e) =>
            {
                using var pen = new Pen(ThemeManager.BorderColor, 1);
                e.Graphics.DrawLine(pen, SidebarPanel.Width - 1, 0, SidebarPanel.Width - 1, SidebarPanel.Height);
            };

            SidebarPanel.Controls.Add(new Label
            {
                Text = "Scholarship",
                ForeColor = ThemeManager.TextPrimary,
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(16, 12)
            });
            SidebarPanel.Controls.Add(new Label
            {
                Text = "TRACKER",
                ForeColor = ThemeManager.BrandPrimary,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(18, 52)
            });

            _navButtons.Clear();
            int y = 82;
            string? lastSec = null;

            foreach (var (section, key, label) in GetNavigationItems())
            {
                if (section != lastSec)
                {
                    SidebarPanel.Controls.Add(new Label
                    {
                        Text = section.ToUpperInvariant(),
                        ForeColor = ThemeManager.TextSecondary,
                        Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
                        AutoSize = true,
                        Location = new Point(16, y)
                    });
                    y += 22;
                    lastSec = section;
                }

                var btn = new Button
                {
                    Text = "   " + label,
                    Tag = key,
                    Location = new Point(10, y),
                    Size = new Size(214, 36),
                    FlatStyle = FlatStyle.Flat,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btn.FlatAppearance.BorderSize = 0;
                btn.Click += (s, e) => NavigateTo(key);
                _navButtons[key] = btn;
                SidebarPanel.Controls.Add(btn);
                y += 40;
            }

            // Bottom block is docked so it can never drift or overlap the nav list,
            // whatever the sidebar height is when the form is first laid out.
            var sidebarFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 172,
                BackColor = Color.Transparent
            };

            var helpBox = new Panel
            {
                Size = new Size(204, 108),
                Location = new Point(2, 6),
                BackColor = ThemeManager.BrandSoftBg
            };
            helpBox.Controls.Add(new Label { Text = "Need help?", ForeColor = ThemeManager.TextPrimary, BackColor = Color.Transparent, Font = new Font("Segoe UI", 9f, FontStyle.Bold), AutoSize = true, Location = new Point(12, 10) });
            helpBox.Controls.Add(new Label { Text = "Visit the scholarship support center for guidance.", ForeColor = ThemeManager.TextSecondary, BackColor = Color.Transparent, Font = new Font("Segoe UI", 8f), Size = new Size(180, 38), Location = new Point(12, 30) });
            var lnkHelp = new LinkLabel { Text = "Open help center →", LinkColor = ThemeManager.BrandPrimary, BackColor = Color.Transparent, Font = new Font("Segoe UI", 8.2f, FontStyle.Bold), AutoSize = true, Location = new Point(12, 76) };
            lnkHelp.Click += (s, e) => MessageBox.Show("Scholarship Support Center: support@scholarshiptracker.ph", "Help Center");
            helpBox.Controls.Add(lnkHelp);

            var btnSignOut = new Button
            {
                Text = "← Sign out",
                Size = new Size(204, 34),
                Location = new Point(2, 122),
                FlatStyle = FlatStyle.Flat,
                ForeColor = ThemeManager.TextSecondary,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSignOut.FlatAppearance.BorderSize = 0;
            btnSignOut.Click += (s, e) => Close();

            sidebarFooter.Controls.Add(helpBox);
            sidebarFooter.Controls.Add(btnSignOut);
            SidebarPanel.Controls.Add(sidebarFooter);

            TopHeaderPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 72,
                BackColor = ThemeManager.SidebarBg
            };
            TopHeaderPanel.Paint += (s, e) =>
            {
                using var pen = new Pen(ThemeManager.BorderColor, 1);
                e.Graphics.DrawLine(pen, 0, TopHeaderPanel.Height - 1, TopHeaderPanel.Width, TopHeaderPanel.Height - 1);
            };

            BreadcrumbLabel = new Label
            {
                Text = $"STUDENT PORTAL / {_rolePrefix.ToUpperInvariant()} / DASHBOARD",
                ForeColor = ThemeManager.TextSecondary,
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(24, 8)
            };
            PageTitleLabel = new Label
            {
                Text = "Dashboard",
                ForeColor = ThemeManager.TextPrimary,
                Font = new Font("Segoe UI", 14.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(24, 32)
            };

            var rightBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 690,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Padding = new Padding(0, 16, 20, 0)
            };

            var btnTheme = new Button
            {
                Text = ThemeManager.IsDarkMode ? "☀ Light  |  [☾ Dark]" : "[☀ Light]  |  ☾ Dark",
                Size = new Size(205, 34),
                Margin = new Padding(6, 0, 0, 0),
                FlatStyle = FlatStyle.Flat,
                BackColor = ThemeManager.InputBg,
                ForeColor = ThemeManager.TextPrimary,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnTheme.FlatAppearance.BorderColor = ThemeManager.BorderColor;
            btnTheme.Click += (s, e) =>
            {
                ThemeManager.IsDarkMode = !ThemeManager.IsDarkMode;
                BuildShell();
            };

            var lblUserBadge = new Label
            {
                Text = $"{UserInitials}  {UserName}",
                Size = new Size(230, 34),
                Margin = new Padding(6, 0, 0, 0),
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = ThemeManager.BrandSoftBg,
                ForeColor = ThemeManager.BrandPrimary,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold)
            };

            // A single-line TextBox ignores Height, so it is wrapped in a 34px host to line up with the buttons.
            GlobalSearchBox = new TextBox
            {
                PlaceholderText = "Search anything...",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5f),
                BackColor = ThemeManager.InputBg,
                ForeColor = ThemeManager.TextPrimary,
                BorderStyle = BorderStyle.None
            };
            var searchHost = new Panel
            {
                Size = new Size(190, 34),
                Margin = new Padding(6, 0, 0, 0),
                Padding = new Padding(10, 8, 10, 0),
                BackColor = ThemeManager.InputBg
            };
            searchHost.Controls.Add(GlobalSearchBox);

            rightBar.Controls.Add(btnTheme);
            rightBar.Controls.Add(lblUserBadge);
            rightBar.Controls.Add(searchHost);

            TopHeaderPanel.Controls.Add(BreadcrumbLabel);
            TopHeaderPanel.Controls.Add(PageTitleLabel);
            TopHeaderPanel.Controls.Add(rightBar);

            ContentHostPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ThemeManager.AppBg,
                Padding = new Padding(24, 18, 24, 18),
                AutoScroll = false
            };

            Controls.Add(ContentHostPanel);
            Controls.Add(TopHeaderPanel);
            Controls.Add(SidebarPanel);

            NavigateTo(_activeNavKey);
        }

        protected void NavigateTo(string key)
        {
            _activeNavKey = key;
            foreach (var kvp in _navButtons)
            {
                bool active = kvp.Key == key;
                kvp.Value.BackColor = active ? ThemeManager.BrandSoftBg : Color.Transparent;
                kvp.Value.ForeColor = active ? ThemeManager.BrandPrimary : ThemeManager.TextSecondary;
            }

            BreadcrumbLabel.Text = $"STUDENT PORTAL / {_rolePrefix.ToUpperInvariant()} / {key.ToUpperInvariant()}";
            PageTitleLabel.Text = key;

            // Dispose the previous page; Controls.Clear() alone leaks every grid, font and handler.
            while (ContentHostPanel.Controls.Count > 0)
                ContentHostPanel.Controls[0].Dispose();
            var view = BuildPageContent(key);
            ConfigureCardSpacing(view);
            ConfigureReadableGrids(view);
            view.Dock = DockStyle.Fill;
            ContentHostPanel.Controls.Add(view);
        }

        private static void ConfigureCardSpacing(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                var title = child.Controls.OfType<Label>().FirstOrDefault(label => Equals(label.Tag, "CardTitle"));
                var subtitle = child.Controls.OfType<Label>().FirstOrDefault(label => Equals(label.Tag, "CardSubtitle"));
                if (title is not null && subtitle is not null && !string.Equals(child.Tag as string, "LayoutAdjusted", StringComparison.Ordinal))
                {
                    int contentOffset = Math.Max(0, subtitle.Bottom + 16 - 62);
                    foreach (Control content in child.Controls)
                    {
                        if (!ReferenceEquals(content, title) && !ReferenceEquals(content, subtitle) && content.Top >= 62)
                            content.Top += contentOffset;
                    }

                    int contentBottom = child.Controls.Cast<Control>()
                        .Where(content => !ReferenceEquals(content, title) && !ReferenceEquals(content, subtitle))
                        .Select(content => content.Bottom)
                        .DefaultIfEmpty(0)
                        .Max();
                    child.Height = Math.Max(child.Height, Math.Max(subtitle.Bottom, contentBottom) + 16);
                    child.Tag = "LayoutAdjusted";
                }

                ConfigureCardSpacing(child);
            }
        }

        private static void ConfigureReadableGrids(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                if (child is DataGridView grid)
                {
                    bool responsiveTable = Equals(grid.Tag, "ResponsiveTable") || Equals(grid.Tag, "ValidatorNotifications") || Equals(grid.Tag, "NotificationSection");
                    if (responsiveTable)
                    {
                        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
                        grid.BorderStyle = BorderStyle.FixedSingle;
                        grid.DataBindingComplete += (s, e) => SetResponsiveGridColumnWidths(grid);
                        SetResponsiveGridColumnWidths(grid);
                    }
                    else
                    {
                        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
                    }
                    grid.BackgroundColor = ThemeManager.CardBg;
                    grid.GridColor = ThemeManager.BorderColor;
                    grid.DefaultCellStyle.BackColor = ThemeManager.CardBg;
                    grid.DefaultCellStyle.ForeColor = ThemeManager.TextPrimary;
                    grid.DefaultCellStyle.SelectionBackColor = ThemeManager.BrandPrimary;
                    grid.DefaultCellStyle.SelectionForeColor = Color.White;
                    grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
                    grid.AlternatingRowsDefaultCellStyle.BackColor = ThemeManager.InputBg;
                    grid.ColumnHeadersDefaultCellStyle.BackColor = ThemeManager.InputBg;
                    grid.ColumnHeadersDefaultCellStyle.ForeColor = ThemeManager.TextPrimary;
                    grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = ThemeManager.InputBg;
                    grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = ThemeManager.TextPrimary;
                    grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
                    grid.EnableHeadersVisualStyles = false;
                    grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
                    grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
                    grid.ScrollBars = Equals(grid.Tag, "NotificationSection") ? ScrollBars.Vertical : ScrollBars.Both;
                }

                ConfigureReadableGrids(child);
            }
        }

        private static void SetResponsiveGridColumnWidths(DataGridView grid)
        {
            foreach (DataGridViewColumn column in grid.Columns)
            {
                if (!column.Visible)
                    continue;

                PrettifyHeader(column);
                int preferredWidth = TextRenderer.MeasureText(column.HeaderText, grid.Font).Width + 24;
                foreach (DataGridViewRow row in grid.Rows)
                {
                    if (row.IsNewRow)
                        continue;

                    string value = Convert.ToString(row.Cells[column.Index].FormattedValue) ?? string.Empty;
                    preferredWidth = Math.Max(preferredWidth, TextRenderer.MeasureText(value, grid.Font).Width + 24);
                }

                // MinimumWidth stops Fill mode from squeezing columns to unreadable slivers;
                // the grid scrolls horizontally instead.
                column.MinimumWidth = 80;
                column.FillWeight = Math.Clamp(preferredWidth, 90, 320);
            }
        }

        /// <summary>
        /// Turns auto-generated headers such as "applicant_name" or "WhoCanApply" into "Applicant Name" / "Who Can Apply".
        /// Headers that were set explicitly are left untouched.
        /// </summary>
        private static void PrettifyHeader(DataGridViewColumn column)
        {
            string source = column.DataPropertyName;
            if (string.IsNullOrEmpty(source) || !string.Equals(column.HeaderText, source, StringComparison.Ordinal))
                return;

            var sb = new System.Text.StringBuilder();
            bool upperNext = true;
            for (int i = 0; i < source.Length; i++)
            {
                char c = source[i];
                if (c == '_' || c == '-')
                {
                    sb.Append(' ');
                    upperNext = true;
                    continue;
                }
                if (i > 0 && char.IsUpper(c) && char.IsLower(source[i - 1]))
                    sb.Append(' ');
                sb.Append(upperNext ? char.ToUpperInvariant(c) : c);
                upperNext = false;
            }
            column.HeaderText = sb.ToString();
        }

        /// <summary>
        /// Keeps only the listed properties visible (in the given order) with friendly headers.
        /// Records such as ScholarshipItem expose a dozen fields; showing them all makes grids unreadable.
        /// </summary>
        protected static void ConfigureGridColumns(DataGridView grid, params (string Property, string Header)[] visibleColumns)
        {
            foreach (DataGridViewColumn column in grid.Columns)
                column.Visible = false;

            int order = 0;
            foreach (var (property, header) in visibleColumns)
            {
                DataGridViewColumn? column = grid.Columns.Cast<DataGridViewColumn>()
                    .FirstOrDefault(c => string.Equals(c.DataPropertyName, property, StringComparison.Ordinal) || string.Equals(c.Name, property, StringComparison.Ordinal));
                if (column is null)
                    continue;
                column.Visible = true;
                column.HeaderText = header;
                column.DisplayIndex = order++;
            }

            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.MultiSelect = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        }

        protected void ConfigureResponsiveTablePage(Panel page, Panel tableCard, DataGridView grid, params Control[] companionCards)
        {
            ConfigureResponsiveTablePage(page, tableCard, grid, int.MaxValue, companionCards);
        }

        protected void ConfigureResponsiveTablePage(Panel page, Panel tableCard, DataGridView grid, int maxCardHeight, params Control[] companionCards)
        {
            page.AutoScroll = true;
            if (!Equals(grid.Tag, "NotificationSection"))
                grid.Tag = "ResponsiveTable";
            grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            tableCard.Anchor = AnchorStyles.None;
            tableCard.Tag = "LayoutAdjusted";
            int pageTop = tableCard.Top;

            void LayoutTable()
            {
                int width = Math.Max(1, page.ClientSize.Width);
                int availableHeight = Math.Max(1, page.ClientSize.Height - pageTop);
                int height = Math.Min(availableHeight, maxCardHeight);
                const int gap = 16;
                const int minTableHeight = 340;
                bool sideBySide = companionCards.Length > 0 && width >= 1120;

                if (companionCards.Length == 0)
                {
                    tableCard.Location = new Point(0, pageTop);
                    tableCard.Size = new Size(width, Math.Min(availableHeight, maxCardHeight));
                    page.AutoScrollMinSize = Size.Empty;
                }
                else if (sideBySide)
                {
                    int tableWidth = (width - gap) * 2 / 3;
                    int companionWidth = width - gap - tableWidth;
                    tableCard.Location = new Point(0, pageTop);
                    tableCard.Size = new Size(tableWidth, height);
                    int companionX = tableWidth + gap;
                    int companionHeight = Math.Max(1, (height - gap * (companionCards.Length - 1)) / companionCards.Length);
                    for (int i = 0; i < companionCards.Length; i++)
                    {
                        companionCards[i].Location = new Point(companionX, pageTop + i * (companionHeight + gap));
                        companionCards[i].Size = new Size(companionWidth, companionHeight);
                        companionCards[i].Anchor = AnchorStyles.None;
                    }
                    page.AutoScrollMinSize = Size.Empty;
                }
                else
                {
                    int tableHeight = Math.Min(height, Math.Max(minTableHeight, height * 3 / 5));
                    tableCard.Location = new Point(0, pageTop);
                    tableCard.Size = new Size(width, tableHeight);
                    int nextY = pageTop + tableHeight + gap;
                    foreach (Control companion in companionCards)
                    {
                        companion.Location = new Point(0, nextY);
                        companion.Size = new Size(width, Math.Max(460, height / 2));
                        companion.Anchor = AnchorStyles.None;
                        nextY = companion.Bottom + gap;
                    }
                    page.AutoScrollMinSize = new Size(width, Math.Max(page.ClientSize.Height, nextY));
                }

                var subtitle = tableCard.Controls.OfType<Label>().FirstOrDefault(label => Equals(label.Tag, "CardSubtitle"));
                int tableTop = Math.Max(62, (subtitle?.Bottom ?? 46) + 16);
                int gridWidth = Math.Max(1, tableCard.ClientSize.Width - 32);
                int gridHeight = Math.Max(1, tableCard.ClientSize.Height - tableTop - 16);
                grid.Bounds = new Rectangle(16, tableTop, gridWidth, gridHeight);
            }

            page.SizeChanged += (s, e) => LayoutTable();
            page.HandleCreated += (s, e) => page.BeginInvoke((Action)LayoutTable);
            tableCard.SizeChanged += (s, e) => LayoutTable();
            LayoutTable();
        }

        protected Control CreateRoleNotificationsView(
            IReadOnlyList<NotificationItem> items,
            Func<IReadOnlyList<NotificationItem>> refreshItems,
            Action<int> markAsRead,
            Action markAllAsRead,
            Action<Panel, NotificationActionContext>? configureDetails = null)
        {
            var page = new Panel { AutoScroll = true };
            var unreadCount = items.Count(item => item.IsUnread);
            var filterPanel = new Panel
            {
                Location = Point.Empty,
                Size = new Size(page.ClientSize.Width, 54),
                BackColor = ThemeManager.InputBg
            };
            var tabs = new[]
            {
                $"All ({items.Count})",
                $"Unread ({unreadCount})",
                $"Read ({items.Count - unreadCount})"
            };
            var tabButtons = new Button[tabs.Length];
            int selectedTab = 0;
            var notificationRows = new List<(Panel Row, Label Title, Label Date, Label Message, Button MarkRead, NotificationItem Item)>();
            var firstItem = items.FirstOrDefault();
            var actionContext = new NotificationActionContext(firstItem);
            var listCard = CreateCard(16, 62, 680, 520, "Notifications", $"All {items.Count} · Unread {unreadCount} · Read {items.Count - unreadCount}");
            var detailCard = CreateCard(704, 62, 440, 520, "Notification details", firstItem?.Title ?? "No notifications");
            listCard.Tag = "LayoutAdjusted";
            detailCard.Tag = "LayoutAdjusted";
            var categoryLabel = new Label { ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 8.5f), AutoSize = true, Location = new Point(18, 80), Tag = "NotificationCategory" };
            var statusLabel = new Label { ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 8.5f), AutoSize = true, Location = new Point(18, 108), Tag = "NotificationStatus" };
            var receivedLabel = new Label { ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 8.5f), AutoSize = true, Location = new Point(18, 136), Tag = "NotificationReceived" };
            var detailMessageLabel = new Label
            {
                ForeColor = ThemeManager.TextPrimary,
                Font = new Font("Segoe UI", 9.5f),
                AutoSize = true,
                MaximumSize = new Size(404, 0),
                Location = new Point(18, 164),
                Tag = "NotificationMessage"
            };
            detailCard.Controls.AddRange(new Control[] { categoryLabel, statusLabel, receivedLabel, detailMessageLabel });

            void SelectNotification(NotificationItem? item)
            {
                if (item is null)
                    return;

                detailCard.Controls.OfType<Label>().First(label => Equals(label.Tag, "CardSubtitle")).Text = item.Title;
                categoryLabel.Text = $"Category: {item.Category}";
                statusLabel.Text = $"Status: {(item.IsUnread ? "Unread" : "Read")}";
                receivedLabel.Text = $"Received: {item.TimeLabel}";
                detailMessageLabel.Text = item.Message;
                actionContext.Select(item);
            }

            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                var button = new Button
                {
                    Text = tabs[i],
                    Location = new Point(16 + i * 108, 11),
                    Size = new Size(96, 32),
                    BackColor = i == 0 ? ThemeManager.BrandPrimary : ThemeManager.CardBg,
                    ForeColor = i == 0 ? Color.White : ThemeManager.TextPrimary,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                button.FlatAppearance.BorderColor = ThemeManager.BorderColor;
                button.Click += (s, e) =>
                {
                    tabButtons[selectedTab].BackColor = ThemeManager.CardBg;
                    tabButtons[selectedTab].ForeColor = ThemeManager.TextPrimary;
                    selectedTab = index;
                    button.BackColor = ThemeManager.BrandPrimary;
                    button.ForeColor = Color.White;
                    ApplyNotificationFilter();
                };
                tabButtons[i] = button;
                filterPanel.Controls.Add(button);
            }
            page.Controls.Add(filterPanel);

            var markAllButton = new Button
            {
                Text = "Mark All as Read",
                Location = new Point(16, 76),
                Size = new Size(160, 32),
                BackColor = ThemeManager.BrandPrimary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Enabled = unreadCount > 0
            };
            markAllButton.FlatAppearance.BorderSize = 0;
            var refreshStatusLabel = new Label
            {
                ForeColor = ThemeManager.DangerFg,
                Font = new Font("Segoe UI", 8f),
                Size = new Size(240, 32),
                Location = new Point(184, 76),
                Visible = false
            };
            listCard.Controls.Add(refreshStatusLabel);
            markAllButton.Click += (s, e) =>
            {
                try
                {
                    markAllAsRead();
                    NavigateTo("Notifications");
                }
                catch (InvalidOperationException ex)
                {
                    MessageBox.Show(ex.Message, "Notifications", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            listCard.Controls.Add(markAllButton);

            var notificationList = new Panel
            {
                Location = new Point(16, 118),
                Size = new Size(648, 386),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                AutoScroll = true,
                BackColor = listCard.BackColor
            };
            foreach (var item in items)
            {
                var row = new Panel
                {
                    BackColor = item.IsUnread ? ThemeManager.BrandSoftBg : ThemeManager.InputBg,
                    Cursor = Cursors.Hand,
                    Tag = item
                };
                var titleLabel = new Label { Text = item.Title, ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
                var dateLabel = new Label { Text = item.TimeLabel, ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 7.8f), TextAlign = ContentAlignment.TopRight };
                var messageLabel = new Label { Text = item.Message, ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 8.2f) };
                var markReadButton = new Button
                {
                    Text = "Mark as Read",
                    Size = new Size(112, 28),
                    BackColor = item.IsUnread ? ThemeManager.BrandPrimary : ThemeManager.CardBg,
                    ForeColor = item.IsUnread ? Color.White : ThemeManager.TextPrimary,
                    Enabled = item.IsUnread,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                    Cursor = Cursors.Hand,
                    AccessibleName = "Mark notification as read"
                };
                markReadButton.FlatAppearance.BorderSize = item.IsUnread ? 0 : 1;
                markReadButton.FlatAppearance.BorderColor = ThemeManager.BorderColor;
                markReadButton.Click += (s, e) =>
                {
                    try
                    {
                        markAsRead(item.NotificationId);
                        NavigateTo("Notifications");
                    }
                    catch (InvalidOperationException ex)
                    {
                        MessageBox.Show(ex.Message, "Notifications", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };
                EventHandler select = (s, e) => SelectNotification(item);
                row.Click += select;
                titleLabel.Click += select;
                dateLabel.Click += select;
                messageLabel.Click += select;
                row.Controls.AddRange(new Control[] { titleLabel, dateLabel, messageLabel, markReadButton });
                notificationRows.Add((row, titleLabel, dateLabel, messageLabel, markReadButton, item));
                notificationList.Controls.Add(row);
            }
            listCard.Controls.Add(notificationList);
            page.Controls.Add(listCard);
            page.Controls.Add(detailCard);
            configureDetails?.Invoke(detailCard, actionContext);

            void ApplyNotificationFilter()
            {
                int rowY = 0;
                foreach (var rowData in notificationRows)
                {
                    bool visible = selectedTab == 0 || (selectedTab == 1 && rowData.Item.IsUnread) || (selectedTab == 2 && !rowData.Item.IsUnread);
                    rowData.Row.Visible = visible;
                    if (visible)
                    {
                        rowData.Row.Top = rowY;
                        rowY += rowData.Row.Height + 8;
                    }
                }
            }

            void LayoutNotificationRows()
            {
                int rowWidth = Math.Max(1, notificationList.ClientSize.Width - 2);
                const int horizontalPadding = 12;
                int dateWidth = Math.Min(180, Math.Max(90, rowWidth / 3));
                int titleWidth = Math.Max(1, rowWidth - dateWidth - horizontalPadding * 3);
                int messageWidth = Math.Max(1, rowWidth - horizontalPadding * 2);
                int rowY = 0;
                foreach (var rowData in notificationRows)
                {
                    int titleHeight = TextRenderer.MeasureText(rowData.Item.Title, rowData.Title.Font, new Size(titleWidth, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height;
                    int messageHeight = TextRenderer.MeasureText(rowData.Item.Message, rowData.Message.Font, new Size(messageWidth, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height;
                    int dateHeight = TextRenderer.MeasureText(rowData.Item.TimeLabel, rowData.Date.Font, new Size(dateWidth, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height;
                    int headerHeight = Math.Max(titleHeight, dateHeight);
                    int rowHeight = 12 + headerHeight + 6 + messageHeight + 6 + rowData.MarkRead.Height + 10;
                    rowData.Row.SetBounds(0, rowY, rowWidth, rowHeight);
                    rowData.Title.SetBounds(horizontalPadding, 8, titleWidth, titleHeight);
                    rowData.Date.SetBounds(rowWidth - dateWidth - horizontalPadding, 8, dateWidth, dateHeight);
                    rowData.Message.SetBounds(horizontalPadding, 8 + headerHeight + 6, messageWidth, messageHeight);
                    int buttonWidth = Math.Min(112, Math.Max(1, rowWidth - horizontalPadding * 2));
                    rowData.MarkRead.SetBounds(
                        Math.Max(horizontalPadding, rowWidth - buttonWidth - horizontalPadding),
                        rowData.Message.Bottom + 6,
                        buttonWidth,
                        rowData.MarkRead.Height);
                    if (rowData.Row.Visible)
                        rowY += rowHeight + 8;
                }
                ApplyNotificationFilter();
            }

            if (firstItem is not null)
                SelectNotification(firstItem);

            void LayoutNotifications()
            {
                int pageWidth = Math.Max(1, page.ClientSize.Width);
                int availableHeight = Math.Max(1, page.ClientSize.Height - 62);
                int cardHeight = Math.Min(520, Math.Max(360, availableHeight));
                filterPanel.Width = pageWidth;
                bool sideBySide = pageWidth >= 900;
                if (sideBySide)
                {
                    page.AutoScrollMinSize = new Size(pageWidth, 62 + cardHeight + 16);
                    int listWidth = Math.Max(1, (pageWidth - 24) * 3 / 5);
                    listCard.SetBounds(16, 62, listWidth, cardHeight);
                    detailCard.SetBounds(listCard.Right + 8, 62, Math.Max(1, pageWidth - listCard.Right - 24), cardHeight);
                    notificationList.SetBounds(16, 118, Math.Max(1, listCard.ClientSize.Width - 32), Math.Max(1, cardHeight - 134));
                }
                else
                {
                    page.AutoScrollMinSize = new Size(pageWidth, 62 + cardHeight * 2 + 24);
                    listCard.SetBounds(16, 62, Math.Max(1, pageWidth - 32), cardHeight);
                    detailCard.SetBounds(16, listCard.Bottom + 12, Math.Max(1, pageWidth - 32), cardHeight);
                    notificationList.SetBounds(16, 118, Math.Max(1, listCard.ClientSize.Width - 32), Math.Max(1, cardHeight - 134));
                }
                refreshStatusLabel.SetBounds(markAllButton.Right + 8, 76,
                    Math.Max(1, listCard.ClientSize.Width - markAllButton.Right - 24), 34);
                int detailWidth = Math.Max(1, detailCard.ClientSize.Width - 36);
                foreach (Control control in detailCard.Controls)
                {
                    if (Equals(control.Tag, "NotificationCategory") || Equals(control.Tag, "NotificationStatus") || Equals(control.Tag, "NotificationReceived"))
                        control.MaximumSize = new Size(detailWidth, 0);
                    else if (Equals(control.Tag, "NotificationMessage"))
                        control.MaximumSize = new Size(detailWidth, 0);
                }
                LayoutNotificationRows();
            }

            notificationList.SizeChanged += (s, e) => LayoutNotificationRows();
            page.SizeChanged += (s, e) => LayoutNotifications();
            page.HandleCreated += (s, e) => page.BeginInvoke((Action)LayoutNotifications);
            LayoutNotifications();
            var refreshTimer = new System.Windows.Forms.Timer { Interval = 5000 };
            refreshTimer.Tick += (s, e) =>
            {
                if (page.IsDisposed || !string.Equals(_activeNavKey, "Notifications", StringComparison.Ordinal))
                    return;
                try
                {
                    var latest = refreshItems();
                    refreshStatusLabel.Text = string.Empty;
                    refreshStatusLabel.Visible = false;
                    if (!items.SequenceEqual(latest))
                        NavigateTo("Notifications");
                }
                catch (InvalidOperationException ex)
                {
                    refreshStatusLabel.Text = ex.Message;
                    refreshStatusLabel.Visible = true;
                }
            };
            refreshTimer.Start();
            page.Disposed += (s, e) => refreshTimer.Dispose();
            return page;
        }

        protected sealed class NotificationActionContext
        {
            public NotificationItem? SelectedItem { get; private set; }
            public event Action<NotificationItem?>? SelectionChanged;

            internal NotificationActionContext(NotificationItem? selectedItem)
            {
                SelectedItem = selectedItem;
            }

            internal void Select(NotificationItem? item)
            {
                SelectedItem = item;
                SelectionChanged?.Invoke(item);
            }
        }

        protected Panel CreateCard(int x, int y, int w, int h, string? title = null, string? subtitle = null)
        {
            var card = new Panel
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = ThemeManager.CardBg
            };
            card.Paint += (s, e) =>
            {
                using var pen = new Pen(ThemeManager.BorderColor, 1);
                e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
            };
            card.Resize += (s, e) => card.Invalidate();

            Label? titleLabel = null;
            Label? subtitleLabel = null;
            if (!string.IsNullOrEmpty(title))
            {
                titleLabel = new Label
                {
                    Text = title,
                    ForeColor = ThemeManager.TextPrimary,
                    Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                    Size = new Size(Math.Max(0, w - 32), 26),
                    Location = new Point(16, 10),
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                    Tag = "CardTitle"
                };
                titleLabel.Height = MeasureCardText(title, titleLabel.Font, titleLabel.Width, 26);
                card.Controls.Add(titleLabel);
            }
            if (!string.IsNullOrEmpty(subtitle))
            {
                subtitleLabel = new Label
                {
                    Text = subtitle,
                    ForeColor = ThemeManager.TextSecondary,
                    Font = new Font("Segoe UI", 8.2f),
                    Size = new Size(Math.Max(0, w - 32), 32),
                    Location = new Point(16, titleLabel is null ? 38 : titleLabel.Bottom + 2),
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                    Tag = "CardSubtitle"
                };
                subtitleLabel.Height = MeasureCardText(subtitle, subtitleLabel.Font, subtitleLabel.Width, 32);
                card.Controls.Add(subtitleLabel);
            }

            // Cards get resized by the responsive layouts: re-measure the wrapped heading so
            // long titles/subtitles are neither clipped (narrow card) nor leave a gap (wide card).
            if (titleLabel is not null || subtitleLabel is not null)
            {
                card.SizeChanged += (s, e) =>
                {
                    if (titleLabel is not null)
                        titleLabel.Height = MeasureCardText(titleLabel.Text, titleLabel.Font, titleLabel.Width, 26);
                    if (subtitleLabel is not null)
                    {
                        subtitleLabel.Top = titleLabel is null ? 38 : titleLabel.Bottom + 2;
                        subtitleLabel.Height = MeasureCardText(subtitleLabel.Text, subtitleLabel.Font, subtitleLabel.Width, 32);
                    }
                };
            }
            return card;
        }

        private static int MeasureCardText(string text, Font font, int width, int minimumHeight)
        {
            if (width <= 0)
                return minimumHeight;

            var measured = TextRenderer.MeasureText(
                text,
                font,
                new Size(width, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            return Math.Max(minimumHeight, measured.Height);
        }

        protected Label CreateStatusBadge(string status, int x, int y)
        {
            var (bg, fg) = status.ToLowerInvariant() switch
            {
                "accepted" or "approved" or "verified" or "published" or "active" or "ongoing" => (ThemeManager.SuccessBg, ThemeManager.SuccessFg),
                "rejected" or "inactive" or "closed" => (ThemeManager.DangerBg, ThemeManager.DangerFg),
                _ => (ThemeManager.WarningBg, ThemeManager.WarningFg)
            };
            return new Label
            {
                Text = $" {status} ",
                BackColor = bg,
                ForeColor = fg,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(x, y)
            };
        }
    }
}
