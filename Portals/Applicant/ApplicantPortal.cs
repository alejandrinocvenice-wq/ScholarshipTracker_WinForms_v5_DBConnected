using ScholarshipTracker.WinForms.Shared;
using ScholarshipTracker.WinForms.Portals.Applicant;

namespace ScholarshipTracker.WinForms.Portals.Applicant;

public static class ApplicantPortalFlow
{
    public static Form CreateEntryForm()
    {
        return new PortalLandingForm(
            PortalRole.Applicant,
            user => new ApplicantPortalForm(user, GetInitials(user)));
    }

    private static string GetInitials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 ? $"{parts[0][0]}{parts[^1][0]}" : name.Length > 0 ? name[0].ToString() : "?";
    }
}
