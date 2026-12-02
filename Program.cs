using System;
using System.Windows.Forms;
using ScholarshipTracker.WinForms.Shared;
using ScholarshipTracker.WinForms.Portals.Applicant;

namespace ScholarshipTracker.WinForms
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();
            var landingForm = new PortalLandingForm(
                PortalRole.Applicant,
                account => new ApplicantPortalForm(account, GetInitials(account.DisplayName)));
            Application.Run(landingForm);
        }

        private static string GetInitials(string name)
        {
            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length >= 2 ? $"{parts[0][0]}{parts[^1][0]}" : name.Length > 0 ? name[0].ToString() : "?";
        }
    }
}
