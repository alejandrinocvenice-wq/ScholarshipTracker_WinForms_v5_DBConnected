using ScholarshipTracker.WinForms.Shared;
using ScholarshipTracker.WinForms.Portals.Admin;

namespace ScholarshipTracker.WinForms.Portals.Admin;

public static class AdminPortalFlow
{
    public static Form CreateEntryForm()
    {
        return new PortalLandingForm(
            PortalRole.Admin,
            account => new AdminPortalForm(account.DisplayName, GetInitials(account.DisplayName), account.AccountId));
    }

    private static string GetInitials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 ? $"{parts[0][0]}{parts[^1][0]}" : name.Length > 0 ? name[0].ToString() : "?";
    }
}
