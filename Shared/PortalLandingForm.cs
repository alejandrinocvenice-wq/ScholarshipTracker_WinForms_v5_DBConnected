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
    public enum AuthScreenMode { Landing, SignIn, CreateAccount, ResetPassword, NewPassword }

    public class PortalLandingForm : Form
    {
        private readonly DatabaseRepository _repo = new();
        private AuthScreenMode _mode = AuthScreenMode.Landing;
        private ComboBox _cmbRole = null!;
        private TextBox _txtFullName = null!;
        private TextBox _txtEmail = null!;
        private TextBox _txtPassword = null!;
        private TextBox _txtConfirmPassword = null!;
        private TextBox _txtNewPassword = null!;
        private readonly PortalRole _role;
        private readonly Func<string, Form> _createWorkspaceForm;

        public PortalLandingForm(PortalRole role, Func<string, Form> createWorkspaceForm)
        {
            _role = role;
            _createWorkspaceForm = createWorkspaceForm;
            Text = "Scholarship Tracker — Portal";
            Size = new Size(1320, 820);
            MinimumSize = new Size(1120, 720);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            RenderScreen();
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
                Text = dbOnline ? "● SQL Server Connected" : "● SQL Seed Mode Ready",
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = dbOnline ? ThemeManager.SuccessFg : ThemeManager.BrandPrimary,
                BackColor = dbOnline ? ThemeManager.SuccessBg : ThemeManager.BrandSoftBg,
                AutoSize = true,
                Padding = new Padding(8, 4, 8, 4),
                Location = new Point(210, 20)
            };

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

            nav.Controls.AddRange(new Control[] { lblLogo, lblDbBadge, btnNavSignIn, btnNavGetStarted });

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
                card.Controls.Add(new Label { Text = item.Category, ForeColor = ThemeManager.BrandPrimary, Font = new Font("Segoe UI", 8f, FontStyle.Bold), AutoSize = true, Location = new Point(20, 18) });
                card.Controls.Add(new Label { Text = item.Title, ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 11.5f, FontStyle.Bold), Size = new Size(344, 26), Location = new Point(20, 40) });
                card.Controls.Add(new Label { Text = item.Description, ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 9f), Size = new Size(340, 48), Location = new Point(20, 68) });
                card.Controls.Add(new Label { Text = $"{item.WhoCanApply} · {item.Provider}", ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Size = new Size(344, 22), Location = new Point(20, 120) });
                card.Controls.Add(new Label { Text = $"Deadline: {item.Deadline}", ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 8.5f), AutoSize = true, Location = new Point(20, 146) });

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
            var leftHero = new Panel
            {
                Dock = DockStyle.Left,
                Width = 540,
                BackColor = ThemeManager.HeroPurpleBg,
                Padding = new Padding(44, 36, 44, 36)
            };
            leftHero.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var brush = new SolidBrush(ThemeManager.HeroPurpleCircle);
                e.Graphics.FillEllipse(brush, 120, 140, 320, 320);
            };

            leftHero.Controls.Add(new Label
            {
                Text = "Scholarship Tracker   |   YOUR NEXT STEP STARTS HERE",
                ForeColor = Color.FromArgb(233, 213, 255),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(44, 36)
            });

            var lnkHome = new LinkLabel
            {
                Text = "← Back to home",
                LinkColor = Color.FromArgb(216, 180, 254),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(44, 72)
            };
            lnkHome.Click += (s, e) => { _mode = AuthScreenMode.Landing; RenderScreen(); };
            leftHero.Controls.Add(lnkHome);

            leftHero.Controls.Add(new Label
            {
                Text = "A CLEARER PATH TO YOUR FUTURE",
                ForeColor = ThemeManager.HeroAccentYellow,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(44, 220)
            });

            leftHero.Controls.Add(new Label
            {
                Text = _mode == AuthScreenMode.CreateAccount
                    ? "Make room for brighter\nopportunities."
                    : "Welcome back to your\nnext opportunity.",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 25f, FontStyle.Bold),
                Size = new Size(452, 112),
                Location = new Point(44, 248)
            });

            leftHero.Controls.Add(new Label
            {
                Text = _mode == AuthScreenMode.CreateAccount
                    ? "Create your account to register in ScholarshipTrackerDB and manage your applications."
                    : "Sign in using any seeded or newly registered account in ScholarshipTrackerDB.",
                ForeColor = Color.FromArgb(243, 232, 255),
                Font = new Font("Segoe UI", 10.5f),
                Size = new Size(452, 100),
                Location = new Point(44, 374)
            });

            var rightPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(248, 249, 252)
            };

            var card = new Panel
            {
                Size = new Size(450, 660),
                BackColor = Color.White
            };
            rightPanel.Resize += (s, e) =>
            {
                card.Location = new Point(
                    Math.Max(20, (rightPanel.Width - card.Width) / 2),
                    Math.Max(20, (rightPanel.Height - card.Height) / 2));
            };

            card.Controls.Add(new Label
            {
                Text = "SCHOLARSHIPTRACKERDB PORTAL",
                ForeColor = ThemeManager.BrandPrimary,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(36, 20)
            });

            string titleText = _mode switch
            {
                AuthScreenMode.CreateAccount => "Create your account",
                AuthScreenMode.ResetPassword => "Reset your password",
                AuthScreenMode.NewPassword => "Enter new password",
                _ => "Welcome back"
            };
            string subText = _mode switch
            {
                AuthScreenMode.CreateAccount => "Register a new user account directly into ScholarshipTrackerDB.",
                AuthScreenMode.ResetPassword => "Enter your email address to reset it.",
                AuthScreenMode.NewPassword => "Your new password must be different from previous used passwords.",
                _ => "Sign in to continue to your Scholarship Tracker workspace."
            };

            card.Controls.Add(new Label { Text = titleText, ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 18.5f, FontStyle.Bold), AutoSize = true, Location = new Point(36, 42) });
            card.Controls.Add(new Label { Text = subText, ForeColor = ThemeManager.TextSecondary, Font = new Font("Segoe UI", 9f), Size = new Size(378, 34), Location = new Point(36, 78) });

            card.Controls.Add(new Label { Text = "Role Workspace (Database Tables)", ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), AutoSize = true, Location = new Point(36, 118) });
            _cmbRole = new ComboBox
            {
                Location = new Point(36, 138),
                Size = new Size(378, 30),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5f)
            };
            _cmbRole.Items.AddRange(new object[]
            {
                "Applicant — Rjay Barbero (dbo.Applicant)",
                "Moderator — Edrei Julieanne (dbo.Moderator)",
                "Validator — Chantelle Venice Alejandrino (dbo.Validator)",
                "Administrator — Joel Sulit (dbo.Admin)"
            });
            _cmbRole.SelectedIndex = 0;

            int yOffset = 178;
            _txtFullName = new TextBox
            {
                PlaceholderText = "Enter your full name (e.g., Juan Dela Cruz)",
                Location = new Point(36, 198),
                Size = new Size(378, 30),
                Font = new Font("Segoe UI", 9.5f),
                BorderStyle = BorderStyle.FixedSingle
            };

            if (_mode == AuthScreenMode.CreateAccount)
            {
                card.Controls.Add(new Label { Text = "Full Name", ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), AutoSize = true, Location = new Point(36, 178) });
                card.Controls.Add(_txtFullName);
                yOffset = 236;
            }

            card.Controls.Add(new Label { Text = "Email or Full Name", ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), AutoSize = true, Location = new Point(36, yOffset) });
            _txtEmail = new TextBox
            {
                Text = "Rjay Barbero",
                Location = new Point(36, yOffset + 20),
                Size = new Size(378, 30),
                Font = new Font("Segoe UI", 9.5f),
                BorderStyle = BorderStyle.FixedSingle
            };

            _cmbRole.SelectedIndexChanged += (s, e) =>
            {
                if (_mode != AuthScreenMode.CreateAccount)
                {
                    _txtEmail.Text = _cmbRole.SelectedIndex switch
                    {
                        0 => "Rjay Barbero",
                        1 => "edrei@scholarship.edu.ph",
                        2 => "chantelle@scholarship.edu.ph",
                        _ => "joel@scholarship.edu.ph"
                    };
                }
            };

            int passY = yOffset + 60;
            card.Controls.Add(new Label { Text = _mode == AuthScreenMode.ResetPassword ? "Email Address" : "Password", ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), AutoSize = true, Location = new Point(36, passY) });
            var lnkForgot = new LinkLabel
            {
                Text = _mode == AuthScreenMode.ResetPassword ? "← Return back to login page" : _mode == AuthScreenMode.SignIn ? "Forgot password?" : "",
                LinkColor = ThemeManager.BrandPrimary,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(_mode == AuthScreenMode.ResetPassword ? 226 : 300, passY)
            };
            lnkForgot.Click += (s, e) =>
            {
                _mode = _mode == AuthScreenMode.ResetPassword ? AuthScreenMode.SignIn : AuthScreenMode.ResetPassword;
                RenderScreen();
            };

            var txtPass = new TextBox
            {
                Text = _mode == AuthScreenMode.ResetPassword ? "" : "••••••••••••",
                UseSystemPasswordChar = _mode != AuthScreenMode.ResetPassword,
                Location = new Point(36, passY + 20),
                Size = new Size(378, 30),
                Font = new Font("Segoe UI", 9.5f),
                BorderStyle = BorderStyle.FixedSingle
            };
            _txtPassword = txtPass;

            int currentYPos = passY + 64;
            var passwordConfirmLabel = new Label { Text = "Confirm Password", ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), AutoSize = true, Location = new Point(36, passY + 60) };
            var txtConfirm = new TextBox
            {
                UseSystemPasswordChar = true,
                Location = new Point(36, passY + 80),
                Size = new Size(378, 30),
                Font = new Font("Segoe UI", 9.5f),
                BorderStyle = BorderStyle.FixedSingle
            };
            _txtConfirmPassword = txtConfirm;

            var newPasswordLabel = new Label { Text = "New Password", ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), AutoSize = true, Location = new Point(36, 304) };
            var txtNewPass = new TextBox
            {
                UseSystemPasswordChar = true,
                Location = new Point(36, 324),
                Size = new Size(378, 30),
                Font = new Font("Segoe UI", 9.5f),
                BorderStyle = BorderStyle.FixedSingle
            };
            _txtNewPassword = txtNewPass;

            var confirmNewPasswordLabel = new Label { Text = "Confirm New Password", ForeColor = ThemeManager.TextPrimary, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), AutoSize = true, Location = new Point(36, 364) };
            var txtConfirmNewPass = new TextBox
            {
                UseSystemPasswordChar = true,
                Location = new Point(36, 384),
                Size = new Size(378, 30),
                Font = new Font("Segoe UI", 9.5f),
                BorderStyle = BorderStyle.FixedSingle
            };

            if (_mode == AuthScreenMode.CreateAccount)
            {
                card.Controls.Add(passwordConfirmLabel);
                card.Controls.Add(txtConfirm);
                currentYPos = passY + 124;
            }
            else if (_mode == AuthScreenMode.NewPassword)
            {
                card.Controls.Add(newPasswordLabel);
                card.Controls.Add(txtNewPass);
                card.Controls.Add(confirmNewPasswordLabel);
                card.Controls.Add(txtConfirmNewPass);
                currentYPos = 434;
            }

            var btnPrimary = new Button
            {
                Text = _mode switch
                {
                    AuthScreenMode.CreateAccount => "Create Account & Save to DB",
                    AuthScreenMode.ResetPassword => "Send Reset Link",
                    AuthScreenMode.NewPassword => "Update Password",
                    _ => "Sign In"
                },
                Location = new Point(36, currentYPos),
                Size = new Size(378, 40),
                BackColor = ThemeManager.BrandPrimary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnPrimary.FlatAppearance.BorderSize = 0;
            btnPrimary.Click += (s, e) =>
            {
                if (_mode == AuthScreenMode.ResetPassword) { _mode = AuthScreenMode.NewPassword; RenderScreen(); return; }
                if (_mode == AuthScreenMode.NewPassword) { _mode = AuthScreenMode.SignIn; RenderScreen(); return; }

                PortalRole selectedRole = _cmbRole.SelectedIndex switch
                {
                    0 => PortalRole.Applicant,
                    1 => PortalRole.Moderator,
                    2 => PortalRole.Validator,
                    _ => PortalRole.Admin
                };

                if (_mode == AuthScreenMode.CreateAccount)
                {
                    if (string.IsNullOrWhiteSpace(_txtFullName.Text) || string.IsNullOrWhiteSpace(_txtEmail.Text))
                    {
                        MessageBox.Show("Please enter your full name and email/contact.", "Registration");
                        return;
                    }
                    string regName = _txtFullName.Text.Trim();
                    string regEmail = _txtEmail.Text.Trim();
                    DatabaseRepository.RegisterUser(selectedRole, regName, regEmail);
                    LaunchRolePortal(_cmbRole.SelectedIndex, regName);
                    return;
                }

                if (_repo.ValidateSignIn(selectedRole, _txtEmail.Text, out string resolvedName))
                {
                    LaunchRolePortal(_cmbRole.SelectedIndex, resolvedName);
                }
                else
                {
                    MessageBox.Show("Account not found in database. Please check your email/name or create an account.", "Sign In");
                }
            };

            var btnSecondary = new Button
            {
                Text = _mode == AuthScreenMode.CreateAccount
                    ? "Already have an account? Sign In"
                    : "Don't have an account? Create an account",
                Location = new Point(36, currentYPos + 52),
                Size = new Size(378, 34),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = ThemeManager.TextPrimary,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSecondary.FlatAppearance.BorderSize = 0;
            btnSecondary.Click += (s, e) =>
            {
                _mode = _mode == AuthScreenMode.CreateAccount ? AuthScreenMode.SignIn : AuthScreenMode.CreateAccount;
                RenderScreen();
            };
            btnSecondary.Visible = _mode != AuthScreenMode.ResetPassword && _mode != AuthScreenMode.NewPassword;

            if (_mode == AuthScreenMode.SignIn || _mode == AuthScreenMode.CreateAccount)
                card.Controls.AddRange(new Control[] { _cmbRole, _txtEmail, lnkForgot, txtPass, btnPrimary, btnSecondary });
            else if (_mode == AuthScreenMode.ResetPassword)
                card.Controls.AddRange(new Control[] { _cmbRole, _txtEmail, lnkForgot, btnPrimary });
            else
                card.Controls.AddRange(new Control[] { txtNewPass, txtConfirmNewPass, btnPrimary });
            rightPanel.Controls.Add(card);

            Controls.Add(rightPanel);
            Controls.Add(leftHero);
        }

        private void LaunchRolePortal(int roleIdx, string userName)
        {
            string initials = MakeInitials(userName);
            Form target = roleIdx switch
            {
                0 => new ApplicantPortalForm(userName, initials),
                1 => new ModeratorPortalForm(userName, initials),
                2 => new ValidatorPortalForm(userName, initials),
                _ => new AdminPortalForm(userName, initials)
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
