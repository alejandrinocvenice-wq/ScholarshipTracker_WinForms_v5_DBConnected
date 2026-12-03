using ScholarshipTracker.WinForms.Shared;
using ScholarshipTracker.WinForms.Portals.Moderator;

namespace ScholarshipTracker.WinForms.Portals.Moderator;

public static class ModeratorPortalFlow
{
    public static Form CreateEntryForm()
    {
        return new PortalLandingForm(
            PortalRole.Moderator,
            account => new ModeratorPortalForm(account.DisplayName, GetInitials(account.DisplayName), account.AccountId));
    }

    private static string GetInitials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 ? $"{parts[0][0]}{parts[^1][0]}" : name.Length > 0 ? name[0].ToString() : "?";
    }
}
