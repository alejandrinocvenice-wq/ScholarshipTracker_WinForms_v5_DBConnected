namespace ScholarshipTracker.WinForms.Shared;

public enum PortalRole
{
    Applicant,
    Validator,
    Moderator,
    Admin
}

public sealed class AdminRecord
{
    public int AdminId { get; set; }
    public string Username { get; set; } = "";
    public string AdminEmail { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public sealed class ModeratorRecord
{
    public int ModeratorId { get; set; }
    public string Username { get; set; } = "";
    public string ModeratorEmail { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public sealed class ValidatorRecord
{
    public int ValidatorId { get; set; }
    public string Username { get; set; } = "";
    public string ValidatorEmail { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public sealed class ApplicantRecord
{
    public int ApplicantId { get; set; }
    public string ApplicantName { get; set; } = "";
    public string ApplicantEmail { get; set; } = "";
    public int ApplicantAge { get; set; }
    public string ApplicantContactInfo { get; set; } = "";
    public string ApplicantProgram { get; set; } = "";
    public decimal ApplicantGpa { get; set; }
    public string CurrentSchool { get; set; } = "";
    public string FamilyBackground { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public sealed class ApplicationRecord
{
    public int ApplicationId { get; set; }
    public string ApplicationCode { get; set; } = "";
    public string ApplicantName { get; set; } = "";
    public string Program { get; set; } = "";
    public string ScholarshipTitle { get; set; } = "";
    public string SubmittedDate { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public string Remarks { get; set; } = "";
}

public sealed class DocumentRecord
{
    public int DocumentId { get; set; }
    public string FileName { get; set; } = "";
    public string DocType { get; set; } = "";
    public string ApplicantName { get; set; } = "";
    public string UploadedDate { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public string Remarks { get; set; } = "";
}

public sealed class NotificationRecord
{
    public int NotificationId { get; set; }
    public string TargetRole { get; set; } = "All";
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string CreatedAt { get; set; } = "";
    public bool IsRead { get; set; }
}
