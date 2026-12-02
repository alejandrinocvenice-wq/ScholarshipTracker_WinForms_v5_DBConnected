namespace ScholarshipTracker.WinForms.Shared;

public sealed class PortalSignUpForm : PortalLandingForm
{
    public PortalSignUpForm(PortalRole role, Func<AuthenticatedAccount, Form> createWorkspaceForm)
        : base(role, createWorkspaceForm)
    {
    }
}
