using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using ScholarshipTracker.WinForms.Portals.Admin;
using ScholarshipTracker.WinForms.Portals.Applicant;
using ScholarshipTracker.WinForms.Portals.Moderator;
using ScholarshipTracker.WinForms.Portals.Validator;

namespace ScholarshipTracker.WinForms.Shared
{
    public enum AuthScreenMode { Landing, SignIn, CreateAccount, VerifyStaff, ResetPassword, NewPassword }

    public class PortalLandingForm : Form
    {
        private DatabaseRepository _repo = new();
        private AuthenticationService _authentication = new();
        private AuthScreenMode _mode = AuthScreenMode.Landing;
        private TextBox _txtFullName = null!;
        private TextBox _txtEmail = null!;
        private TextBox _txtPassword = null!;
        private TextBox _txtConfirmPassword = null!;
        private TextBox _txtVerificationCode = null!;
        private TextBox _txtResetCode = null!;
        private TextBox _txtNewPassword = null!;
        private TextBox _txtConfirmNewPassword = null!;
        private readonly PortalRole _role;
        private readonly Func<AuthenticatedAccount, Form> _createWorkspaceForm;
        private string _pendingEmail = string.Empty;
        private string _noticeMessage = string.Empty;
        private bool _noticeIsError;

        public PortalLandingForm(PortalRole role, Func<AuthenticatedAccount, Form> createWorkspaceForm)
        {
            _role = role;
            _createWorkspaceForm = createWorkspaceForm;
            Text = "Scholarship Tracker — Portal";
            Rectangle workingArea = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(1320, workingArea.Width), Math.Min(820, workingArea.Height));
            MinimumSize = new Size(Math.Min(980, workingArea.Width), Math.Min(700, workingArea.Height));
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            RenderScreen();
        }

        private void RefreshServices()
        {
            DatabaseRepository.ResetResolvedConnectionString();
            _repo = new DatabaseRepository();
            _authentication = new AuthenticationService(_repo.ConnectionString);
        }

        private void ShowDatabaseConfigDialog()
        {
            using var dlg = new Form
            {
                Text = "Configure SQL Server Connection",
                Size = new Size(460, 270),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White
            };

            dlg.Controls.Add(new Label
            {
                Text = "SQL Server Instance Name",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = ThemeManager.TextPrimary,
                AutoSize = true,
                Location = new Point(24, 20)
            });

            dlg.Controls.Add(new Label
            {
                Text = "Examples: localhost\\SQLEXPRESS, localhost, or (localdb)\\MSSQLLocalDB",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = ThemeManager.TextSecondary,
                AutoSize = true,
                Location = new Point(24, 44)
            });

            var txtServer = new TextBox
            {
                Text = @"localhost\SQLEXPRESS",
                Font = new Font("Segoe UI", 10f),
                Location = new Point(24, 72),
                Size = new Size(396, 32),
                BorderStyle = BorderStyle.FixedSingle
            };
            dlg.Controls.Add(txtServer);

            var lblResult = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = ThemeManager.TextSecondary,
                Size = new Size(396, 42),
                Location = new Point(24, 112)
            };
            dlg.Controls.Add(lblResult);

            var btnTestSave = new Button
            {
                Text = "Test & Save Connection",
                Location = new Point(24, 168),
                Size = new Size(195, 38),
                BackColor = ThemeManager.BrandPrimary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnTestSave.FlatAppearance.BorderSize = 0;
            btnTestSave.Click += (s, e) =>
            {
                try
                {
                    string connStr = DatabaseRepository.SaveServerInstanceToConfig(txtServer.Text);
                    _repo = new DatabaseRepository(connStr);
                    _authentication = new AuthenticationService(connStr);
                    _authentication.EnsureAuthSchema();
                    if (_repo.TestConnection(out string status))
                    {
                        lblResult.ForeColor = ThemeManager.SuccessFg;
                        lblResult.Text = $"Connected and initialized! {status}";
                        RenderScreen();
                    }
                    else
                    {
                        lblResult.ForeColor = ThemeManager.DangerFg;
                        lblResult.Text = status;
                    }
                }
                catch (Exception ex)
                {
                    lblResult.ForeColor = ThemeManager.DangerFg;
                    lblResult.Text = ex.Message;
                }
            };

            var btnClose = new Button
            {
                Text = "Close",
                Location = new Point(324, 168),
                Size = new Size(96, 38),
                BackColor = Color.White,
                ForeColor = ThemeManager.TextPrimary,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnClose.Click += (s, e) => dlg.Close();

            dlg.Controls.Add(btnTestSave);
            dlg.Controls.Add(btnClose);
            dlg.ShowDialog(this);
        }

        private void RenderScreen()
        {
            Controls.Clear();
            if (_mode == AuthScreenMode.Landing)
                BuildLandingView();
            else
                BuildSplitAuthView();
        }

        private void BuildLandingView()
        {
            BackColor = Color.FromArgb(248, 249, 252);
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };

            var nav = new Panel { Dock = DockStyle.Top, Height = 68, BackColor = Color.White };
            var lblLogo = new Label
            {
                Text = "Scholarship",
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                ForeColor = ThemeManager.TextPrimary,
                AutoSize = true,
                Location = new Point(48, 18)
            };
            bool dbOnline = _repo.TestConnection(out string dbStatus);
            var lblDbBadge = new Label
            {
                Text = dbOnline ? "● SQL Server Connected" : "● SQL Seed Mode (Click Configure DB)",
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = dbOnline ? ThemeManager.SuccessFg : ThemeManager.BrandPrimary,
                BackColor = dbOnline ? ThemeManager.SuccessBg : ThemeManager.BrandSoftBg,
                AutoSize = true,
                Padding = new Padding(8, 4, 8, 4),
                Location = new Point(195, 20),
                Cursor = Cursors.Hand
            };
            lblDbBadge.Click += (s, e) => ShowDatabaseConfigDialog();

            var btnConfigureDb = new Button
            {
                Text = "Configure DB",
                Location = new Point(900, 16),
                Size = new Size(120, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = ThemeManager.BrandSoftBg,
                ForeColor = ThemeManager.BrandPrimary,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnConfigureDb.FlatAppearance.BorderSize = 0;
            btnConfigureDb.Click += (s, e) => ShowDatabaseConfigDialog();

            var btnNavSignIn = new Button
            {
                Text = "Sign In",
                Location = new Point(1030, 16),
                Size = new Size(92, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = ThemeManager.TextPrimary,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnNavSignIn.FlatAppearance.BorderColor = ThemeManager.BorderColor;
            btnNavSignIn.Click += (s, e) => { _mode = AuthScreenMode.SignIn; RenderScreen(); };

            var btnNavGetStarted = new Button
            {
                Text = "Get Started",
                Location = new Point(1132, 16),
                Size = new Size(124, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = ThemeManager.BrandPrimary,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnNavGetStarted.FlatAppearance.BorderSize = 0;
            btnNavGetStarted.Click += (s, e) => { _mode = AuthScreenMode.CreateAccount; RenderScreen(); };

            nav.Controls.AddRange(new Control[] { lblLogo, lblDbBadge, btnConfigureDb, btnNavSignIn, btnNavGetStarted });

            var hero = new Panel { Location = new Point(48, 88), Size = new Size(1208, 360), BackColor = Color.FromArgb(245, 243, 255) };
            hero.Controls.Add(new Label
            {
                Text = "A CLEARER PATH TO YOUR FUTURE",
                ForeColor = ThemeManager.BrandPrimary,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(36, 36)
            });
            hero.Controls.Add(new Label
            {
                Text = "Find scholarships.\nMake your next step\nbrighter.",
                ForeColor = ThemeManager.TextPrimary,
                Font = new Font("Segoe UI", 26f, FontStyle.Bold),
                Size = new Size(700, 152),
                Location = new Point(36, 62)
            });
            hero.Controls.Add(new Label
            {
                Text = "Discover opportunities, organize your applications, and keep every requirement on track. Connected to ScholarshipTrackerDB.",
                ForeColor = ThemeManager.TextSecondary,
                Font = new Font("Segoe UI", 10f),
                Size = new Size(1120, 56),
                Location = new Point(36, 226)
            });
            var btnExplore = new Button
            {
                Text = "Explore scholarships",
                Location = new Point(36, 296),
                Size = new Size(168, 40),
                BackColor = ThemeManager.BrandPrimary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnExplore.FlatAppearance.BorderSize = 0;
            btnExplore.Click += (s, e) => { _mode = AuthScreenMode.SignIn; RenderScreen(); };
            hero.Controls.Add(btnExplore);

            var lblCardsHeading = new Label
            {
                Text = "Scholarships worth exploring",
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                ForeColor = ThemeManager.TextPrimary,
                AutoSize = true,
                Location = new Point(48, 474)
            };

            var topScholarships = _repo.GetScholarships().Take(3).ToList();

            scroll.Controls.Add(nav);
            scroll.Controls.Add(hero);
            scroll.Controls.Add(lblCardsHeading);

            for (int i = 0; i < topScholarships.Count; i++)
            {
                var item = topScholarships[i];
                var card = new Panel
                {
                    Location = new Point(48 + i * 412, 518),
                    Size = new Size(384, 226),
                    BackColor = Color.White
                };
                card.Paint += (s, e) =>
                {
                    using var p = new Pen(ThemeManager.BorderColor, 1);
                    e.Graphics.DrawRectangle(p, 0, 0, card.Width - 1, card.Height - 1);
                };
                card.Controls.Add(new Label { Text = InputSanitizer.SanitizePlainText(item.Category, 60), ForeColor = ThemeManager.BrandPrimary, Font = new Font("Segoe UI", 8f, FontStyle.Bold), AutoSize = true, Location = new Point(20, 18) });
                card.Controls.Add(new Label { Text = InputSanitizer.SanitizePlainText(item.Title, 100), ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 11.5f, FontStyle.Bold), Size = new Size(344, 26), Location = new Point(20, 40) });
                card.Controls.Add(new Label { Text = InputSanitizer.SanitizePlainText(item.Description, 200), ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 9f), Size = new Size(340, 48), Location = new Point(20, 68) });
                card.Controls.Add(new Label { Text = $"{InputSanitizer.SanitizePlainText(item.WhoCanApply, 80)} · {InputSanitizer.SanitizePlainText(item.Provider, 80)}", ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Size = new Size(344, 22), Location = new Point(20, 120) });
                card.Controls.Add(new Label { Text = $"Deadline: {InputSanitizer.SanitizePlainText(item.Deadline, 40)}", ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 8.5f), AutoSize = true, Location = new Point(20, 146) });

                var btnView = new Button
                {
                    Text = "View details",
                    Location = new Point(20, 178),
                    Size = new Size(110, 30),
                    BackColor = ThemeManager.BrandSoftBg,
                    ForeColor = ThemeManager.BrandPrimary,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnView.FlatAppearance.BorderSize = 0;
                btnView.Click += (s, e) => { _mode = AuthScreenMode.SignIn; RenderScreen(); };
                card.Controls.Add(btnView);
                scroll.Controls.Add(card);
            }

            Controls.Add(scroll);
        }

        private void BuildSplitAuthView()
        {
            int heroWidth = Math.Min(540, Math.Max(320, MinimumSize.Width * 42 / 100));
            var leftHero = new Panel
            {
                Dock = DockStyle.Left,
                Width = heroWidth,
                AutoScroll = true,
                BackColor = ThemeManager.HeroPurpleBg,
                Padding = new Padding(44, 36, 44, 36)
            };
            leftHero.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var brush = new SolidBrush(ThemeManager.HeroPurpleCircle);
                e.Graphics.FillEllipse(brush, Math.Max(40, (leftHero.Width - 320) / 2), 140, 320, 320);
            };
            float heroTitleSize = heroWidth < 360 ? 20f : 25f;
            int heroTitleHeight = heroWidth < 360 ? 150 : 112;
            int heroDescriptionTop = 248 + heroTitleHeight + 14;
            leftHero.Controls.Add(new Label
            {
                Text = "Scholarship Tracker   |   YOUR NEXT STEP STARTS HERE",
                ForeColor = Color.FromArgb(233, 213, 255),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Size = new Size(leftHero.Width - 88, 42),
                Location = new Point(44, 36)
            });
            var lnkHome = new LinkLabel
            {
                Text = "← Back to home",
                LinkColor = Color.FromArgb(216, 180, 254),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(44, 84)
            };
            lnkHome.Click += (s, e) => { _mode = AuthScreenMode.Landing; RenderScreen(); };
            leftHero.Controls.Add(lnkHome);

            var lnkDbSetup = new LinkLabel
            {
                Text = "⚙ Configure SQL Server Connection",
                LinkColor = ThemeManager.HeroAccentYellow,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(44, 114)
            };
            lnkDbSetup.Click += (s, e) => ShowDatabaseConfigDialog();
            leftHero.Controls.Add(lnkDbSetup);

            leftHero.Controls.Add(new Label
            {
                Text = "A CLEARER PATH TO YOUR FUTURE",
                ForeColor = ThemeManager.HeroAccentYellow,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Size = new Size(leftHero.Width - 88, 42),
                Location = new Point(44, 220)
            });
            leftHero.Controls.Add(new Label
            {
                Text = _mode == AuthScreenMode.CreateAccount ? "Make room for brighter\nopportunities." : "Welcome back to your\nnext opportunity.",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", heroTitleSize, FontStyle.Bold),
                Size = new Size(leftHero.Width - 88, heroTitleHeight),
                Location = new Point(44, 248)
            });
            leftHero.Controls.Add(new Label
            {
                Text = _mode == AuthScreenMode.CreateAccount
                    ? "Create your account to register in ScholarshipTrackerDB and manage your applications."
                    : "Sign in with your registered email and password to open your assigned Scholarship Tracker workspace.",
                ForeColor = Color.FromArgb(243, 232, 255),
                Font = new Font("Segoe UI", 10.5f),
                Size = new Size(leftHero.Width - 88, 100),
                Location = new Point(44, heroDescriptionTop)
            });

            var rightPanel = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Color.FromArgb(248, 249, 252)
            };
            int cardHeight = _mode switch
            {
                AuthScreenMode.CreateAccount => 760,
                AuthScreenMode.VerifyStaff => 530,
                AuthScreenMode.ResetPassword => 530,
                AuthScreenMode.NewPassword => 750,
                _ => 590
            };
            int cardWidth = Math.Min(480, Math.Max(280, ClientSize.Width - heroWidth - 48));
            int contentWidth = cardWidth - 72;
            var card = new Panel { Size = new Size(cardWidth, cardHeight), BackColor = Color.White };
            void PositionCard()
            {
                card.Location = new Point(
                    Math.Max(16, (rightPanel.ClientSize.Width - card.Width) / 2),
                    Math.Max(16, (rightPanel.ClientSize.Height - card.Height) / 2));
            }
            rightPanel.Resize += (s, e) => PositionCard();

            card.Controls.Add(new Label
            {
                Text = "SCHOLARSHIPTRACKERDB PORTAL",
                ForeColor = ThemeManager.BrandPrimary,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Size = new Size(contentWidth, 24),
                Location = new Point(36, 20)
            });
            string titleText = _mode switch
            {
                AuthScreenMode.CreateAccount => "Create your account",
                AuthScreenMode.VerifyStaff => "Verify your staff account",
                AuthScreenMode.ResetPassword => "Reset your password",
                AuthScreenMode.NewPassword => "Enter new password",
                _ => "Welcome back"
            };
            string subText = _mode switch
            {
                AuthScreenMode.CreateAccount => "Applicant is the default role. Existing staff roles are verified against database records.",
                AuthScreenMode.VerifyStaff => "Enter the one-time code sent to your registered staff email address.",
                AuthScreenMode.ResetPassword => "Enter your registered email address to issue a single-use reset code.",
                AuthScreenMode.NewPassword => "Verify your email, enter the one-time reset code, and set a strong new password.",
                _ => "Sign in to continue to your Scholarship Tracker workspace."
            };
            card.Controls.Add(new Label
            {
                Text = titleText,
                ForeColor = ThemeManager.TextPrimary,
                Font = new Font("Segoe UI", 18.5f, FontStyle.Bold),
                Size = new Size(contentWidth, 60),
                Location = new Point(36, 44)
            });
            card.Controls.Add(new Label
            {
                Text = subText,
                ForeColor = ThemeManager.TextSecondary,
                Font = new Font("Segoe UI", 9.5f),
                Size = new Size(contentWidth, 56),
                Location = new Point(36, 112)
            });

            TextBox AddField(string label, string placeholder, int top, bool password = false, string value = "")
            {
                card.Controls.Add(new Label
                {
                    Text = label,
                    ForeColor = ThemeManager.TextPrimary,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    AutoSize = true,
                    Location = new Point(36, top)
                });
                var textBox = new TextBox
                {
                    Text = value,
                    PlaceholderText = placeholder,
                    UseSystemPasswordChar = password,
                    Location = new Point(36, top + 26),
                    Size = new Size(contentWidth, 36),
                    MaxLength = password ? 128 : label == "Full Name" ? 100 : label.Contains("Email", StringComparison.Ordinal) ? 254 : 100,
                    Font = new Font("Segoe UI", 10f),
                    BorderStyle = BorderStyle.FixedSingle
                };
                card.Controls.Add(textBox);
                return textBox;
            }

            _txtFullName = new TextBox();
            _txtEmail = new TextBox();
            _txtPassword = new TextBox();
            _txtConfirmPassword = new TextBox();
            _txtVerificationCode = new TextBox();
            _txtResetCode = new TextBox();
            _txtNewPassword = new TextBox();
            _txtConfirmNewPassword = new TextBox();
            int statusTop;
            int buttonTop;
            if (_mode == AuthScreenMode.CreateAccount)
            {
                card.Controls.Add(new Label
                {
                    Text = "Applicant by default · Staff access requires email verification",
                    ForeColor = ThemeManager.TextSecondary,
                    Font = new Font("Segoe UI", 9f),
                    Size = new Size(contentWidth, 36),
                    Location = new Point(36, 176)
                });
                _txtFullName = AddField("Full Name", "Enter your full name", 220);
                _txtEmail = AddField("Email Address", "name@example.com", 312, value: _pendingEmail);
                _txtPassword = AddField("Password", "10+ chars: upper, lower, number & symbol", 404, password: true);
                _txtConfirmPassword = AddField("Confirm Password", "Re-enter your password", 496, password: true);
                statusTop = 570;
                buttonTop = 635;
            }
            else if (_mode == AuthScreenMode.VerifyStaff)
            {
                _txtVerificationCode = AddField("Verification Code", "Enter the code sent to your email", 220);
                statusTop = 310;
                buttonTop = 370;
            }
            else if (_mode == AuthScreenMode.ResetPassword)
            {
                _txtEmail = AddField("Email Address", "name@example.com", 220, value: _pendingEmail);
                statusTop = 310;
                buttonTop = 370;
            }
            else if (_mode == AuthScreenMode.NewPassword)
            {
                _txtEmail = AddField("Registered Email Address", "name@example.com", 210, value: _pendingEmail);
                _txtResetCode = AddField("One-Time Reset Code", "Paste the reset code", 300);
                _txtNewPassword = AddField("New Password", "10+ chars: upper, lower, number & symbol", 390, password: true);
                _txtConfirmNewPassword = AddField("Confirm New Password", "Re-enter your new password", 480, password: true);
                statusTop = 556;
                buttonTop = 626;
            }
            else
            {
                card.Controls.Add(new Label
                {
                    Text = "Your role is assigned to your account.",
                    ForeColor = ThemeManager.TextSecondary,
                    Font = new Font("Segoe UI", 9f),
                    Size = new Size(contentWidth, 30),
                    Location = new Point(36, 176)
                });
                _txtEmail = AddField("Email or Full Name", "Enter your email or full name", 220, value: _pendingEmail);
                _txtPassword = AddField("Password", "Enter your password", 312, password: true);
                var forgotLink = new LinkLabel
                {
                    Text = "Forgot password?",
                    LinkColor = ThemeManager.BrandPrimary,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    AutoSize = true,
                    Location = new Point(Math.Max(36, contentWidth - 108), 382)
                };
                forgotLink.Click += (s, e) =>
                {
                    _pendingEmail = _txtEmail.Text.Trim();
                    _noticeMessage = string.Empty;
                    _mode = AuthScreenMode.ResetPassword;
                    RenderScreen();
                };
                card.Controls.Add(forgotLink);
                statusTop = 405;
                buttonTop = 465;
            }

            var statusLabel = new Label
            {
                Text = _noticeMessage,
                ForeColor = _noticeIsError ? ThemeManager.DangerFg : ThemeManager.SuccessFg,
                Font = new Font("Segoe UI", 8.8f),
                Size = new Size(contentWidth, 58),
                Location = new Point(36, statusTop)
            };
            card.Controls.Add(statusLabel);
            var primaryButton = new Button
            {
                Text = _mode switch
                {
                    AuthScreenMode.CreateAccount => "Create Account",
                    AuthScreenMode.VerifyStaff => "Verify Staff Account",
                    AuthScreenMode.ResetPassword => "Issue Reset Code",
                    AuthScreenMode.NewPassword => "Update Password",
                    _ => "Sign In"
                },
                Location = new Point(36, buttonTop),
                Size = new Size(contentWidth, 44),
                BackColor = ThemeManager.BrandPrimary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            primaryButton.FlatAppearance.BorderSize = 0;
            primaryButton.Click += (s, e) =>
            {
                _noticeMessage = string.Empty;
                _noticeIsError = false;
                try
                {
                    if (_mode == AuthScreenMode.SignIn)
                    {
                        AuthenticatedAccount account = _authentication.Authenticate(_txtEmail.Text, _txtPassword.Text);
                        string loginIdentity = _txtEmail.Text.Trim();
                        _pendingEmail = loginIdentity.Contains('@') ? loginIdentity : string.Empty;
                        LaunchRolePortal(account);
                        return;
                    }
                    if (_mode == AuthScreenMode.CreateAccount)
                    {
                        if (_txtPassword.Text != _txtConfirmPassword.Text)
                            throw new InvalidOperationException("The passwords do not match.");
                        string newAccountName = _txtFullName.Text.Trim();
                        string newAccountEmail = _txtEmail.Text.Trim();
                        AccountRegistrationResult registration = _authentication.CreateAccount(newAccountName, newAccountEmail, _txtPassword.Text);
                        _pendingEmail = newAccountEmail;
                        if (registration.RequiresEmailVerification)
                        {
                            _mode = AuthScreenMode.VerifyStaff;
                            _noticeMessage = $"A verification code was issued for {newAccountEmail}. It expires in 15 minutes.";
                            RenderScreen();
                            return;
                        }
                        _mode = AuthScreenMode.SignIn;
                        _noticeMessage = "Your Applicant account was created successfully.";
                        RenderScreen();
                        LaunchRolePortal(registration.Account ?? throw new InvalidOperationException("The new account identity could not be loaded."));
                        return;
                    }
                    if (_mode == AuthScreenMode.VerifyStaff)
                    {
                        _authentication.VerifyStaffAccount(_txtVerificationCode.Text);
                        _mode = AuthScreenMode.SignIn;
                        _noticeMessage = "Your staff account is verified. Sign in with your new password.";
                        RenderScreen();
                        return;
                    }
                    if (_mode == AuthScreenMode.ResetPassword)
                    {
                        _pendingEmail = _txtEmail.Text.Trim();
                        PasswordResetRequestResult resetResult = _authentication.RequestPasswordReset(_pendingEmail);
                        _noticeMessage = resetResult.UserMessage;
                        _mode = AuthScreenMode.NewPassword;
                        RenderScreen();
                        return;
                    }
                    if (_txtNewPassword.Text != _txtConfirmNewPassword.Text)
                        throw new InvalidOperationException("The new passwords do not match.");
                    _authentication.ResetPassword(_txtEmail.Text, _txtResetCode.Text, _txtNewPassword.Text);
                    _mode = AuthScreenMode.SignIn;
                    _noticeMessage = "Your password was updated. Sign in with your new password.";
                    _noticeIsError = false;
                    RenderScreen();
                }
                catch (InvalidOperationException ex)
                {
                    _noticeMessage = ex.Message;
                    _noticeIsError = true;
                    statusLabel.Text = _noticeMessage;
                    statusLabel.ForeColor = ThemeManager.DangerFg;
                }
            };
            card.Controls.Add(primaryButton);

            if (_mode is AuthScreenMode.SignIn or AuthScreenMode.CreateAccount)
            {
                var switchLink = new LinkLabel
                {
                    Text = _mode == AuthScreenMode.CreateAccount ? "Already have an account? Sign in" : "Don't have an account? Create one",
                    LinkColor = ThemeManager.BrandPrimary,
                    Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                    Size = new Size(contentWidth, 34),
                    Location = new Point(36, buttonTop + 51)
                };
                switchLink.Click += (s, e) =>
                {
                    _pendingEmail = _txtEmail.Text.Trim();
                    _noticeMessage = string.Empty;
                    _mode = _mode == AuthScreenMode.CreateAccount ? AuthScreenMode.SignIn : AuthScreenMode.CreateAccount;
                    RenderScreen();
                };
                card.Controls.Add(switchLink);
            }
            else
            {
                var returnLink = new LinkLabel
                {
                    Text = "← Return to sign in",
                    LinkColor = ThemeManager.BrandPrimary,
                    Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                    Size = new Size(contentWidth, 34),
                    Location = new Point(36, buttonTop + 51)
                };
                returnLink.Click += (s, e) =>
                {
                    _noticeMessage = string.Empty;
                    _mode = AuthScreenMode.SignIn;
                    RenderScreen();
                };
                card.Controls.Add(returnLink);
            }

            rightPanel.Controls.Add(card);
            PositionCard();
            Controls.Add(rightPanel);
            Controls.Add(leftHero);
        }

        private void LaunchRolePortal(AuthenticatedAccount account)
        {
            string initials = MakeInitials(account.DisplayName);
            Form target = account.Role == _role
                ? _createWorkspaceForm(account)
                : account.Role switch
                {
                    PortalRole.Applicant => new ApplicantPortalForm(account, initials),
                    PortalRole.Moderator => new ModeratorPortalForm(account.DisplayName, initials, account.AccountId),
                    PortalRole.Validator => new ValidatorPortalForm(account.DisplayName, initials, account.AccountId),
                    PortalRole.Admin => new AdminPortalForm(account.DisplayName, initials, account.AccountId),
                    _ => throw new InvalidOperationException("This account has an unsupported role.")
                };
            target.FormClosed += (s, e) => Show();
            Hide();
            target.Show();
        }

        private static string MakeInitials(string name)
        {
            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2) return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
            return name.Length >= 2 ? name[..2].ToUpperInvariant() : "ST";
        }
    }
}
