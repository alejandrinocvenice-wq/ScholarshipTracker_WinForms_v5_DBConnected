namespace ScholarshipTracker.WinForms.Shared;

public sealed class PortalSignUpForm : Form
{
    private readonly PortalRole _role;
    private readonly Func<string, Form> _createWorkspaceForm;

    private TextBox _txtName = null!;
    private TextBox _txtEmail = null!;
    private TextBox _txtPassword = null!;
    private TextBox _txtConfirm = null!;
    private CheckBox _chkAgree = null!;
    private Label _lblError = null!;
    private bool _isSignInMode;

    public PortalSignUpForm(PortalRole role, Func<string, Form> createWorkspaceForm)
    {
        _role = role;
        _createWorkspaceForm = createWorkspaceForm;
        Text = $"Scholarship Tracker — {_role} Authentication";
        Size = new Size(1060, 720);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10F);
        BuildUi();
    }

    private void BuildUi()
    {
        BackColor = ThemeManager.AppBg;
        Controls.Clear();

        // Left Brand Pane (Deep Purple gradient/panel matching Figma Auth Left Panel)
        var leftPane = new Panel
        {
            Dock = DockStyle.Left,
            Width = 420,
            BackColor = ThemeManager.HeroPurpleBg,
            Padding = new Padding(32)
        };

        var btnBack = new PillButton
        {
            Text = "<- Back to Landing",
            Size = new Size(156, 36),
            Location = new Point(32, 26),
            FillColor = Color.FromArgb(74, 42, 195),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };
        btnBack.Click += (_, _) => Close();

        leftPane.Controls.Add(btnBack);
        leftPane.Controls.Add(new Label
        {
            Text = $"{_role.ToString().ToUpper()} PORTAL",
            ForeColor = Color.FromArgb(224, 215, 255),
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            Location = new Point(32, 110),
            AutoSize = true
        });
        leftPane.Controls.Add(new Label
        {
            Text = _isSignInMode
                ? "Welcome back to" + Environment.NewLine + "Scholarship Tracker."
                : "Make room for" + Environment.NewLine + "brighter opportunities.",
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 21F, FontStyle.Bold),
            Size = new Size(350, 92),
            Location = new Point(32, 140)
        });
        leftPane.Controls.Add(new Label
        {
            Text = $"Access your {_role} workspace, track requirements, and stay synced with ScholarshipTrackerDB.",
            ForeColor = Color.FromArgb(234, 228, 255),
            Font = new Font("Segoe UI", 10F),
            Size = new Size(340, 68),
            Location = new Point(32, 244)
        });

        var infoCard = new RoundedCardPanel
        {
            Location = new Point(32, 350),
            Size = new Size(352, 145),
            CornerRadius = 16,
            FillColor = Color.FromArgb(78, 45, 204)
        };
        infoCard.Controls.Add(new Label
        {
            Text = "INCLUDED IN YOUR WORKSPACE",
            ForeColor = Color.FromArgb(216, 206, 255),
            Font = new Font("Segoe UI", 8F, FontStyle.Bold),
            Location = new Point(18, 16),
            AutoSize = true
        });
        infoCard.Controls.Add(new Label
        {
            Text = "• Real-time status & deadline alerts" + Environment.NewLine +
                   "• Structured document verification" + Environment.NewLine +
                   "• Light & Dark mode support",
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5F),
            Location = new Point(18, 44),
            Size = new Size(315, 84)
        });
        leftPane.Controls.Add(infoCard);

        // Right Form Card
        var formCard = new RoundedCardPanel
        {
            Location = new Point(468, 42),
            Size = new Size(540, 600),
            CornerRadius = 20,
            FillColor = ThemeManager.CardBg
        };

        formCard.Controls.Add(new Label
        {
            Text = _isSignInMode ? $"Sign in to {_role} Portal" : "Create your account",
            ForeColor = ThemeManager.TextPrimary,
            Font = new Font("Segoe UI", 18F, FontStyle.Bold),
            Location = new Point(36, 28),
            AutoSize = true
        });
        formCard.Controls.Add(new Label
        {
            Text = _isSignInMode
                ? "Enter your registered credentials or use the quick seeded login below."
                : "Fill in your details below to register in ScholarshipTrackerDB.",
            ForeColor = ThemeManager.TextSecondary,
            Font = new Font("Segoe UI", 9.5F),
            Location = new Point(36, 64),
            Size = new Size(468, 24)
        });

        string defaultUser = _role switch
        {
            PortalRole.Admin => DatabaseRepository.Admins.First().Name,
            PortalRole.Moderator => DatabaseRepository.Moderators.First().Name,
            PortalRole.Validator => DatabaseRepository.Validators.First().Name,
            _ => DatabaseRepository.Applicants.First().Name
        };

        string defaultEmail = _role switch
        {
            PortalRole.Admin => DatabaseRepository.Admins.First().Email,
            PortalRole.Moderator => DatabaseRepository.Moderators.First().Email,
            PortalRole.Validator => DatabaseRepository.Validators.First().Email,
            _ => DatabaseRepository.Applicants.First().Email
        };

        int y = 104;
        if (!_isSignInMode)
        {
            _txtName = AddInput(formCard, "Full Name", "Enter your full name", y, false);
            y += 72;
        }
        else
        {
            _txtName = new TextBox { Text = defaultUser };
        }

        _txtEmail = AddInput(formCard, "Email Address", defaultEmail, y, false);
        y += 72;
        _txtPassword = AddInput(formCard, "Password", "At least 8 characters", y, true);
        y += 72;

        if (!_isSignInMode)
        {
            _txtConfirm = AddInput(formCard, "Confirm Password", "Re-enter your password", y, true);
            y += 70;
            _chkAgree = new CheckBox
            {
                Text = "I agree to the Terms and Conditions and Privacy Policy.",
                ForeColor = ThemeManager.TextSecondary,
                Location = new Point(36, y),
                Size = new Size(460, 26)
            };
            formCard.Controls.Add(_chkAgree);
            y += 32;
        }
        else
        {
            _txtConfirm = new TextBox();
            _chkAgree = new CheckBox { Checked = true };
        }

        _lblError = new Label
        {
            Text = string.Empty,
            ForeColor = ThemeManager.DangerFg,
            Font = new Font("Segoe UI", 9F),
            Location = new Point(36, y),
            Size = new Size(468, 34)
        };
        y += 40;

        var btnPrimary = new PillButton
        {
            Text = _isSignInMode ? "Sign In" : "Create Account",
            Location = new Point(36, y),
            Size = new Size(468, 44),
            FillColor = ThemeManager.BrandPrimary,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold)
        };
        btnPrimary.Click += OnSubmit;
        y += 54;

        var btnSeed = new PillButton
        {
            Text = $"Continue with Seeded {_role} ({defaultUser})",
            Location = new Point(36, y),
            Size = new Size(468, 40),
            FillColor = ThemeManager.BrandSoftBg,
            ForeColor = ThemeManager.BrandPrimary,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold)
        };
        btnSeed.Click += (_, _) => LaunchWorkspace(defaultUser);
        y += 50;

        var linkSwitch = new LinkLabel
        {
            Text = _isSignInMode ? "Don't have an account? Create one" : "Already have an account? Sign in",
            LinkColor = ThemeManager.BrandPrimary,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            Location = new Point(36, y),
            AutoSize = true
        };
        linkSwitch.Click += (_, _) => { _isSignInMode = !_isSignInMode; BuildUi(); };

        formCard.Controls.AddRange([_lblError, btnPrimary, btnSeed, linkSwitch]);
        Controls.AddRange([leftPane, formCard]);
    }

    private TextBox AddInput(Panel host, string label, string placeholder, int top, bool isPassword)
    {
        host.Controls.Add(new Label
        {
            Text = label,
            ForeColor = ThemeManager.TextPrimary,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            Location = new Point(36, top),
            AutoSize = true
        });

        var boxWrap = new RoundedCardPanel
        {
            Location = new Point(36, top + 22),
            Size = new Size(468, 38),
            CornerRadius = 10,
            FillColor = ThemeManager.InputBg
        };

        var tb = new TextBox
        {
            PlaceholderText = placeholder,
            UseSystemPasswordChar = isPassword,
            Location = new Point(12, 8),
            Size = new Size(444, 24),
            BackColor = ThemeManager.InputBg,
            ForeColor = ThemeManager.TextPrimary,
            BorderStyle = BorderStyle.None,
            Font = new Font("Segoe UI", 10F)
        };
        boxWrap.Controls.Add(tb);
        host.Controls.Add(boxWrap);
        return tb;
    }

    private void OnSubmit(object? sender, EventArgs e)
    {
        if (_isSignInMode)
        {
            if (string.IsNullOrWhiteSpace(_txtEmail.Text) || _txtPassword.Text.Length < 4)
            {
                _lblError.Text = "Enter your email and password to sign in.";
                return;
            }
            string displayName = _txtEmail.Text.Split('@')[0];
            LaunchWorkspace(displayName);
            return;
        }

        if (string.IsNullOrWhiteSpace(_txtName.Text) ||
            string.IsNullOrWhiteSpace(_txtEmail.Text) ||
            _txtPassword.Text.Length < 8 ||
            _txtPassword.Text != _txtConfirm.Text ||
            !_chkAgree.Checked)
        {
            _lblError.Text = "Enter name, email, matching 8+ char passwords, and accept terms.";
            return;
        }

        _lblError.Text = string.Empty;
        string name = _txtName.Text.Trim();
        string email = _txtEmail.Text.Trim();
        DatabaseRepository.RegisterUser(_role, name, email);
        LaunchWorkspace(name);
    }

    private void LaunchWorkspace(string userName)
    {
        Hide();
        using var workspace = _createWorkspaceForm(userName);
        workspace.ShowDialog(this);
        Close();
    }
}
