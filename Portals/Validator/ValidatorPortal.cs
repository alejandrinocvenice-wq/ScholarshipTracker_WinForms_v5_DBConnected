using ScholarshipTracker.WinForms.Shared;
using ScholarshipTracker.WinForms.Portals.Validator;

namespace ScholarshipTracker.WinForms.Portals.Validator;

public static class ValidatorPortalFlow
{
    public static Form CreateEntryForm()
    {
        return new PortalLandingForm(
            PortalRole.Validator,
            account => new ValidatorPortalForm(account.DisplayName, GetInitials(account.DisplayName), account.AccountId));
    }

    private static string GetInitials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 ? $"{parts[0][0]}{parts[^1][0]}" : name.Length > 0 ? name[0].ToString() : "?";
    }
}
