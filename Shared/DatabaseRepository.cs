using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace ScholarshipTracker.WinForms.Shared
{
    public record ScholarshipItem(
        int ScholarshipId, string Title, string Category, string Status, string Provider, string Location,
        string Benefit, string WhoCanApply, string Requirements, string Deadline, string Description,
        int ApplicantsCount, bool Applied = false);

    public record ApplicationItem(
        int ApplicationId, string Code, int ApplicantId, string Applicant, string Program,
        int ScholarshipId, string Scholarship, string Sponsor,
        string Submitted, string Status, string ReviewerNotes, int DocsUploaded, int DocsTotal);

    public record ApplicantProfileItem(
        int Id, string Name, int Age, string Contact, string Program, decimal Gpa, string School, string FamilyBg);

    public record DocumentItem(
        int DocumentId, int ApplicantId, string FileName, string DocType, string Applicant,
        string Uploaded, string Status, string SizeLabel, string MetaNote,
        string ContentType = "", bool HasStoredFile = false, int? ApplicationId = null, string Application = "");

    public record DocumentFile(byte[] Content, string FileName, string ContentType);

    public record NotificationItem(
        int NotificationId, int ApplicantId, string Title, string Message, string Category,
        string TimeLabel, bool IsUnread, long TargetAccountId = 0, PortalRole TargetRole = PortalRole.Applicant);

    public record StaffAccountItem(
        int Id, string Initials, string Name, string Email, string Contact,
        string Role, string Status, int MetricCount, string MetricLabel);

    public class DatabaseRepository
    {
        private readonly string _connectionString;
        private bool _notificationSchemaReady;
        private bool _documentSchemaReady;

        // Seeded in-memory fallback tables matching DATABASE (1).pdf
        private static readonly List<ScholarshipItem> _fallbackScholarships = new()
        {
            new(1, "CHED Merit Scholarship Program", "GOVERNMENT", "Open", "Government", "Nationwide",
                "Financial assistance for incoming first-year college students", "GPA > 1.50", "TOR, Certificate of Enrollment, Valid ID", "2026-11-15",
                "financial assistance for incoming first-year college students", 2, true),
            new(2, "CHED Tulong Dunong Program", "GOVERNMENT", "Open", "Government", "Nationwide",
                "Financial assistance program", "GPA > 2.00", "TOR, Birth Certificate, Valid ID", "2026-11-20",
                "financial assistance program", 1, false),
            new(3, "SM College Scholarship Program", "PRIVATE", "Open", "SM", "Nationwide",
                "Provides full tuition", "GPA > 2.00", "Birth Certificate, TOR, Valid ID", "2026-11-30",
                "Provides full tuition", 2, true),
            new(4, "OWWA Education for Development Scholarship Program", "GOVERNMENT", "Open", "OWWA", "Nationwide",
                "Financial support for dependents of active OFWs", "GPA > 2.25", "TOR, Enrollment Certificate", "2026-12-05",
                "Grants financial support to qualified dependents of active Overseas Filipino Workers", 1, false),
            new(5, "Ayala Foundation Scholarship", "FOUNDATION", "Open", "Ayala", "Nationwide",
                "Financial and educational support", "GPA > 1.50", "TOR, Good Moral, Valid ID", "2026-12-10",
                "Offers financial and educational support for qualified student", 1, false),
            new(6, "DOST-SEI Science and Technology", "GOVERNMENT", "Open", "Government", "Nationwide",
                "STEM priority scholarship grant", "GPA > 1.75", "TOR, Stem Courses, Good Moral, Valid ID", "2026-12-15",
                "Provided by the Department of Science and Technology for students pursuing priority STEM courses", 2, true),
            new(7, "Dr. Pio Valenzuela Scholarship Program", "GOVERNMENT", "Close", "Government", "Valenzuela City",
                "Local college financial assistance", "GPA > 2.00", "TOR, Good Moral, Valid ID", "2026-04-20",
                "Helps qualified college students from Valenzuela City through financial assistance", 0, false),
            new(8, "MegaWorld Foundation", "FOUNDATION", "Open", "MegaWorld Corporation", "Nationwide",
                "Full tuition and monthly allowance", "GPA > 2.00", "TOR, Family Income Proof, Valid ID", "2027-01-10",
                "Covers full tuition and a monthly allowance", 0, false),
            new(9, "Aboitiz Foundation", "FOUNDATION", "Open", "Aboitiz", "Nationwide",
                "Full tuition, monthly allowance & board exam stipends", "GPA > 1.50", "TOR, Birth Certificate, Valid ID", "2027-01-15",
                "Receive full tuition and a monthly allowance and also get stipends while studying for board exams", 0, false),
            new(10, "Universal Access to Quality Tertiary Education Act (Free Tuition Law)", "GOVERNMENT", "Open", "Government", "Nationwide",
                "Free tuition and miscellaneous fees", "GPA > 1.75", "Good Moral, TOR, Enrollment Certificate", "2027-01-20",
                "Provides free tuition and miscellaneous fees for eligible undergraduate students", 1, false),
            new(11, "Landbank Gawad Patnubay Scholarship", "GOVERNMENT", "Open", "Landbank", "Nationwide",
                "Financial assistance to deserving college students", "GPA > 1.75", "TOR, Valid ID, Certificate of Enrollment", "2027-01-25",
                "Provides financial assistance to deserving college students", 1, false),
            new(12, "Metrobank Foundation Scholarship", "FOUNDATION", "Open", "Metrobank Foundation", "Nationwide",
                "Educational assistance for academically talented students", "GPA > 1.50", "TOR, Good Moral, Valid ID", "2027-02-01",
                "Supports academically talented students through educational assistance", 1, false),
            new(13, "Jollibee Group Foundation Scholarship", "FOUNDATION", "Open", "Jollibee Group Foundation", "Nationwide",
                "Educational support to qualified students in need", "GPA > 2.00", "TOR, Birth Certificate, Income Certificate", "2027-02-05",
                "Provides educational support to qualified students in need", 1, false),
            new(14, "BPI Foundation Scholarship", "FOUNDATION", "Open", "BPI Foundation", "Nationwide",
                "Financial assistance to deserving college students", "GPA > 1.75", "TOR, Enrollment Certificate, Valid ID", "2027-02-10",
                "Offers financial assistance to deserving college students", 1, false),
            new(15, "PLDT-Smart Foundation Scholarship", "FOUNDATION", "Open", "PLDT-Smart Foundation", "Nationwide",
                "Financial aid for higher education", "GPA > 1.75", "TOR, Good Moral, Proof of Income", "2027-02-15",
                "Supports students pursuing higher education through financial aid", 1, false),
            new(16, "Security Bank Foundation Scholarship", "FOUNDATION", "Open", "Security Bank Foundation", "Nationwide",
                "Educational opportunities for qualified Filipino students", "GPA > 2.00", "TOR, Valid ID, Certificate of Enrollment", "2027-02-20",
                "Provides educational opportunities for qualified Filipino students", 1, false),
            new(17, "Megaworld Foundation Scholarship Program", "FOUNDATION", "Open", "Megaworld Foundation", "Nationwide",
                "Tuition assistance and allowances", "GPA > 2.00", "TOR, Income Certificate, Good Moral", "2027-02-25",
                "Provides tuition assistance and allowances to qualified scholars", 1, false),
            new(18, "Philippine Airlines Foundation Scholarship", "FOUNDATION", "Open", "Philippine Airlines Foundation", "Nationwide",
                "Educational support for eligible college students", "GPA > 1.75", "TOR, Birth Certificate, Valid ID", "2027-03-01",
                "Provides educational support for eligible college students", 1, false),
            new(19, "Cebuana Lhuillier Foundation Scholarship", "FOUNDATION", "Open", "Cebuana Lhuillier Foundation", "Nationwide",
                "College education financial aid", "GPA > 2.00", "TOR, Enrollment Certificate, Proof of Income", "2027-03-05",
                "Helps deserving students pursue their college education", 1, false),
            new(20, "Robinsons Foundation Scholarship", "FOUNDATION", "Open", "Robinsons Foundation", "Nationwide",
                "Financial support for higher education", "GPA > 1.75", "TOR, Good Moral, Valid ID", "2027-03-10",
                "Provides financial support for qualified students pursuing higher education", 1, false)
        };

        private static readonly List<ApplicationItem> _fallbackApplications = new()
        {
            new(1, "APP-2026-0001", 1, "Christian Patrick Pascual", "BS Information Technology", 1, "CHED Merit Scholarship Program", "Government", "2026-10-01", "Pending", "Awaiting initial review.", 2, 3),
            new(2, "APP-2026-0002", 2, "Gabriela Allison Carbonell", "BS Information Technology", 2, "CHED Tulong Dunong Program", "Government", "2026-10-02", "Under Review", "Documents verified; under moderator evaluation.", 3, 3),
            new(3, "APP-2026-0003", 3, "Hanie Malicdem", "BS Information Technology", 3, "SM College Scholarship Program", "SM", "2026-10-03", "Approved", "Qualified GPA (1.25) and complete documents.", 3, 3),
            new(4, "APP-2026-0004", 4, "Vincent Paul Macachor", "BS Information Technology", 4, "OWWA Education for Development Scholarship Program", "OWWA", "2026-10-04", "Pending", "Income certificate pending verification.", 1, 2),
            new(5, "APP-2026-0005", 5, "John Darius Costales", "BS Information Technology", 5, "Ayala Foundation Scholarship", "Ayala", "2026-10-05", "Rejected", "Incomplete supporting requirements at deadline.", 2, 3),
            new(6, "APP-2026-0006", 6, "Dian Kenneth Santos", "BS Information Technology", 6, "DOST-SEI Science and Technology", "Government", "2026-10-06", "Under Review", "STEM eligibility confirmed.", 3, 4),
            new(7, "APP-2026-0007", 7, "Rjay Barbero", "BS Information Technology", 1, "CHED Merit Scholarship Program", "Government", "2026-10-07", "Pending", "Family income proof queued for validation.", 2, 3),
            new(8, "APP-2026-0008", 7, "Rjay Barbero", "BS Information Technology", 3, "SM College Scholarship Program", "SM", "2026-10-08", "Approved", "Enrollment certificate verified.", 3, 3),
            new(9, "APP-2026-0009", 7, "Rjay Barbero", "BS Information Technology", 6, "DOST-SEI Science and Technology", "Government", "2026-10-09", "Under Review", "Leadership certificate submitted.", 3, 4),
            new(10, "APP-2026-0010", 10, "Nathalie Nicole Tubao", "BS Information Technology", 10, "Universal Access to Quality Tertiary Education Act (Free Tuition Law)", "Government", "2026-10-10", "Pending", "Project proposal under check.", 2, 3)
        };

        private static readonly List<DocumentItem> _fallbackDocuments = new()
        {
            new(1, 1, "tor_pascual.pdf", "Transcript of Records", "Christian Patrick Pascual", "2026-10-01", "Submitted", "1.1 MB", "Transcript of Records"),
            new(2, 2, "coe_carbonell.pdf", "Certificate of Enrollment", "Gabriela Allison Carbonell", "2026-10-02", "Verified", "850 KB", "Certificate of Enrollment"),
            new(3, 3, "id_malicdem.pdf", "Valid Identification", "Hanie Malicdem", "2026-10-03", "Verified", "620 KB", "Valid Identification"),
            new(4, 4, "income_macachor.pdf", "Income Certificate", "Vincent Paul Macachor", "2026-10-04", "Pending", "740 KB", "Income Certificate"),
            new(5, 5, "rec_costales.pdf", "Recommendation Letter", "John Darius Costales", "2026-10-05", "Submitted", "510 KB", "Recommendation Letter"),
            new(6, 6, "service_santos.pdf", "Community Service Record", "Dian Kenneth Santos", "2026-10-06", "Verified", "920 KB", "Community Service Record"),
            new(7, 7, "family_income_barbero.pdf", "Family Income Proof", "Rjay Barbero", "2026-10-07", "Pending", "880 KB", "Family Income Proof"),
            new(8, 7, "enrollment_barbero.pdf", "Enrollment Certificate", "Rjay Barbero", "2026-10-08", "Verified", "790 KB", "Enrollment Certificate"),
            new(9, 7, "leadership_barbero.pdf", "Leadership Certificate", "Rjay Barbero", "2026-10-09", "Submitted", "640 KB", "Leadership Certificate"),
            new(10, 10, "proposal_tubao.pdf", "Project Proposal", "Nathalie Nicole Tubao", "2026-10-10", "Pending", "1.4 MB", "Project Proposal"),
            new(11, 11, "tor_salcedo.pdf", "Transcript of Records", "Karl Salcedo", "2026-10-11", "Submitted", "980 KB", "Transcript of Records"),
            new(12, 12, "id_isaga.pdf", "Valid Identification", "Joseph Zarie Isaga", "2026-10-11", "Verified", "540 KB", "Valid Identification"),
            new(13, 13, "birthcert_mercado.pdf", "Birth Certificate", "Jairus Mercado", "2026-10-12", "Verified", "1.0 MB", "Birth Certificate"),
            new(14, 14, "income_laguna.pdf", "Income Certificate", "Rodel Laguna", "2026-10-12", "Pending", "720 KB", "Income Certificate"),
            new(15, 15, "rec_rabago.pdf", "Recommendation Letter", "Brent Rabago", "2026-10-13", "Submitted", "490 KB", "Recommendation Letter"),
            new(16, 16, "coe_acosta.pdf", "Certificate of Enrollment", "Rainshia Acosta", "2026-10-13", "Verified", "810 KB", "Certificate of Enrollment"),
            new(17, 17, "family_income_oso.pdf", "Family Income Proof", "Xavier Oso", "2026-10-14", "Pending", "860 KB", "Family Income Proof"),
            new(18, 18, "goodmoral_andy.pdf", "Good Moral Certificate", "Carl Andy", "2026-10-14", "Verified", "600 KB", "Good Moral Certificate"),
            new(19, 19, "transcript_arconada.pdf", "Academic Transcript", "Carl Arconada", "2026-10-15", "Submitted", "1.1 MB", "Academic Transcript"),
            new(20, 20, "enrollment_galban.pdf", "Enrollment Certificate", "Kurt Euwan Galban", "2026-10-15", "Pending", "780 KB", "Enrollment Certificate")
        };

        private static readonly List<StaffAccountItem> _fallbackAdmins = new()
        {
            new(1, "JS", "Joel Sulit", "joel@scholarship.edu.ph", "0917 000 0010", "Admin", "Active", 20, "20 scholarships"),
            new(2, "JM", "John Michael Matiga", "michael@scholarship.edu.ph", "0917 000 0011", "Admin", "Active", 20, "20 scholarships")
        };

        private static readonly List<StaffAccountItem> _fallbackModerators = new()
        {
            new(1, "EJ", "Edrei Julieanne", "edrei@scholarship.edu.ph", "0917 000 0020", "Moderator", "Active", 20, "20 applications"),
            new(2, "ML", "Mark Aldren Llagas", "aldren@scholarship.edu.ph", "0917 000 0021", "Moderator", "Active", 18, "18 applications"),
            new(3, "CD", "Chloe Marielle Dayao", "chloe@scholarship.edu.ph", "0917 000 0022", "Moderator", "Active", 15, "15 applications"),
            new(4, "RG", "Raiza Dayne Gelindon", "raiza@scholarship.edu.ph", "0917 000 0023", "Moderator", "Active", 12, "12 applications")
        };

        private static readonly List<StaffAccountItem> _fallbackValidators = new()
        {
            new(1, "CA", "Chantelle Venice Alejandrino", "chantelle@scholarship.edu.ph", "0917 000 0030", "Validator", "Active", 45, "45 documents"),
            new(2, "RB", "Rjay Barbero", "rjay@scholarship.edu.ph", "0917 000 0031", "Validator", "Active", 38, "38 documents"),
            new(3, "MT", "Mhaya Tapiador", "mhaya@scholarship.edu.ph", "0917 000 0032", "Validator", "Active", 32, "32 documents"),
            new(4, "CV", "Clark Daren Villabroza", "clark@scholarship.edu.ph", "0917 000 0033", "Validator", "Active", 29, "29 documents")
        };

        private static DataTable? _applicantTableCache;

        public DatabaseRepository(string? connectionString = null)
        {
            _connectionString = connectionString ?? LoadConnectionStringFromConfig();
        }

        internal string ConnectionString => _connectionString;

        internal static void InvalidateApplicantCache() => _applicantTableCache = null;

        private static string LoadConnectionStringFromConfig()
        {
            try
            {
                string configPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
                if (File.Exists(configPath))
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(configPath));
                    if (doc.RootElement.TryGetProperty("ConnectionStrings", out var csSection) &&
                        csSection.TryGetProperty("ScholarshipTrackerDB", out var dbConn))
                    {
                        var val = dbConn.GetString();
                        if (!string.IsNullOrWhiteSpace(val))
                            return val;
                    }
                }
            }
            catch { }

            return "Server=localhost;Database=ScholarshipTrackerDB;Trusted_Connection=True;TrustServerCertificate=True;";
        }

        /// <summary>
        /// True when SQL Server was reachable but rejected the data (duplicate key, FK, truncation, NULL...).
        /// Those errors must be reported to the user; falling back to the in-memory copy would hide the
        /// failure and the record would vanish on the next reload.
        /// </summary>
        private static bool IsDataError(Exception ex) =>
            ex is SqlException sql && (sql.Number is 2627 or 2601 or 547 or 515 or 8152 or 245 or 241 or 242 or 8114 or 2628);

        private static string DescribeDataError(Exception ex, string whatFailed)
        {
            if (ex is SqlException sql)
            {
                if (sql.Number is 2627 or 2601)
                    return $"{whatFailed}: a record with the same name or email already exists.";
                if (sql.Number is 8152 or 2628)
                    return $"{whatFailed}: one of the values is too long for its database column.";
                if (sql.Number == 547)
                    return $"{whatFailed}: it is still referenced by other records.";
            }
            return $"{whatFailed}: {ex.Message.Split('\n')[0]}";
        }

        public bool TestConnection(out string statusMessage)
        {
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                statusMessage = $"Connected to SQL Server ({conn.DataSource} / {conn.Database})";
                return true;
            }
            catch (Exception ex)
            {
                statusMessage = $"Offline fallback active ({ex.Message.Split('\n')[0]})";
                return false;
            }
        }

        // Static properties for PortalSignUpForm / PortalLandingForm
        public static IEnumerable<StaffAccountItem> Admins => new DatabaseRepository().GetAdmins();
        public static IEnumerable<StaffAccountItem> Moderators => new DatabaseRepository().GetModerators();
        public static IEnumerable<StaffAccountItem> Validators => new DatabaseRepository().GetValidators();
        public static IEnumerable<StaffAccountItem> Applicants
        {
            get
            {
                var dt = new DatabaseRepository().GetTableOrFallback("Applicant");
                var list = new List<StaffAccountItem>();
                foreach (DataRow r in dt.Rows)
                {
                    int id = Convert.ToInt32(r["applicant_id"]);
                    string name = r["applicant_name"]?.ToString() ?? "Applicant";
                    string contact = r["applicant_contact_info"]?.ToString() ?? "";
                    string email = dt.Columns.Contains("applicant_email") && r["applicant_email"] is not DBNull
                        ? r["applicant_email"]?.ToString() ?? ""
                        : $"{name.ToLowerInvariant().Replace(" ", ".")}@plv.edu.ph";
                    list.Add(new StaffAccountItem(id, MakeInitials(name), name, email, contact, "Applicant", "Active", 1, "1 application"));
                }
                return list;
            }
        }

        // ====================================================================
        // SCHOLARSHIPS (SQL dbo.Scholarship + Fallback)
        // ====================================================================
        public List<ScholarshipItem> GetScholarships()
        {
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                const string sql = @"
                    SELECT s.scholarship_id, s.scholarship_name, s.s_description, s.eligibility,
                           s.requirements, s.deadline, s.scholarship_status, s.sponsor,
                           (SELECT COUNT(*) FROM Application a WHERE a.scholarship_id = s.scholarship_id) AS app_count
                    FROM Scholarship s
                    ORDER BY s.scholarship_id ASC;";
                using var cmd = new SqlCommand(sql, conn);
                using var rdr = cmd.ExecuteReader();
                var list = new List<ScholarshipItem>();
                while (rdr.Read())
                {
                    int id = rdr.GetInt32(0);
                    string name = rdr.IsDBNull(1) ? "" : rdr.GetString(1);
                    string desc = rdr.IsDBNull(2) ? "" : rdr.GetString(2);
                    string elig = rdr.IsDBNull(3) ? "" : rdr.GetString(3);
                    string reqs = rdr.IsDBNull(4) ? "" : rdr.GetString(4);
                    string deadline = rdr.IsDBNull(5) ? "" : rdr.GetDateTime(5).ToString("yyyy-MM-dd");
                    string status = rdr.IsDBNull(6) ? "Open" : rdr.GetString(6);
                    string sponsor = rdr.IsDBNull(7) ? "Sponsor" : rdr.GetString(7);
                    int appCount = rdr.IsDBNull(8) ? 0 : rdr.GetInt32(8);
                    string category = sponsor.Equals("Government", StringComparison.OrdinalIgnoreCase) ? "GOVERNMENT" : "FOUNDATION";

                    list.Add(new ScholarshipItem(
                        id, name, category, status, sponsor, "Philippines",
                        desc, elig, reqs, deadline, desc, appCount, false));
                }
                return list;
            }
            catch
            {
                return _fallbackScholarships.ToList();
            }
        }

        public (bool Ok, string Message) AddScholarship(ScholarshipItem item)
        {
            bool savedToDatabase = false;
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                const string sql = @"
                    INSERT INTO Scholarship (scholarship_name, s_description, eligibility, requirements, deadline, scholarship_status, sponsor)
                    VALUES (@name, @desc, @elig, @reqs, @deadline, @status, @sponsor);";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@name", item.Title);
                cmd.Parameters.AddWithValue("@desc", item.Description);
                cmd.Parameters.AddWithValue("@elig", string.IsNullOrWhiteSpace(item.WhoCanApply) ? "GPA > 2.00" : item.WhoCanApply);
                cmd.Parameters.AddWithValue("@reqs", string.IsNullOrWhiteSpace(item.Requirements) ? "TOR, Valid ID" : item.Requirements);
                cmd.Parameters.AddWithValue("@deadline", DateTime.TryParse(item.Deadline, out var dt) ? dt.Date : DateTime.Today.AddMonths(2));
                cmd.Parameters.AddWithValue("@status", string.IsNullOrWhiteSpace(item.Status) ? "Open" : item.Status);
                cmd.Parameters.AddWithValue("@sponsor", item.Provider);
                cmd.ExecuteNonQuery();
                savedToDatabase = true;
            }
            catch (Exception ex) when (IsDataError(ex))
            {
                return (false, DescribeDataError(ex, "The scholarship was not saved"));
            }
            catch
            {
                int nextId = _fallbackScholarships.Count > 0 ? _fallbackScholarships.Max(s => s.ScholarshipId) + 1 : 1;
                _fallbackScholarships.Insert(0, item with { ScholarshipId = nextId });
            }

            if (savedToDatabase)
                AddRoleNotification(PortalRole.Moderator, new NotificationItem(
                    0, 0, "New scholarship added", $"The scholarship {item.Title} was added.", "Scholarship added", "Just now", true));
            return (true, $"{item.Title} was added.");
        }

        /// <summary>Updates a scholarship. The id is used when known; titles are not unique in the database.</summary>
        public (bool Ok, string Message) UpdateScholarship(string originalTitle, ScholarshipItem updated, int scholarshipId = 0)
        {
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                const string sql = @"
                    UPDATE Scholarship
                    SET scholarship_name = @name,
                        s_description = @desc,
                        eligibility = @elig,
                        requirements = @reqs,
                        deadline = @deadline,
                        scholarship_status = @status,
                        sponsor = @sponsor
                    WHERE (@id > 0 AND scholarship_id = @id) OR (@id <= 0 AND scholarship_name = @orig);";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@name", updated.Title);
                cmd.Parameters.AddWithValue("@desc", updated.Description);
                cmd.Parameters.AddWithValue("@elig", string.IsNullOrWhiteSpace(updated.WhoCanApply) ? "GPA > 2.00" : updated.WhoCanApply);
                cmd.Parameters.AddWithValue("@reqs", string.IsNullOrWhiteSpace(updated.Requirements) ? "TOR, Valid ID" : updated.Requirements);
                cmd.Parameters.AddWithValue("@deadline", DateTime.TryParse(updated.Deadline, out var dt) ? dt.Date : DateTime.Today.AddMonths(2));
                cmd.Parameters.AddWithValue("@status", string.IsNullOrWhiteSpace(updated.Status) ? "Open" : updated.Status);
                cmd.Parameters.AddWithValue("@sponsor", updated.Provider);
                cmd.Parameters.AddWithValue("@orig", originalTitle);
                cmd.Parameters.AddWithValue("@id", scholarshipId);
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex) when (IsDataError(ex))
            {
                return (false, DescribeDataError(ex, "The scholarship was not saved"));
            }
            catch
            {
                int idx = scholarshipId > 0
                    ? _fallbackScholarships.FindIndex(s => s.ScholarshipId == scholarshipId)
                    : _fallbackScholarships.FindIndex(s => s.Title.Equals(originalTitle, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    // Keep identity/derived fields; the editor does not carry them.
                    var old = _fallbackScholarships[idx];
                    _fallbackScholarships[idx] = updated with { ScholarshipId = old.ScholarshipId, ApplicantsCount = old.ApplicantsCount, Applied = old.Applied };
                }
            }

            return (true, $"{updated.Title} was updated.");
        }

        public (bool Ok, string Message) DeleteScholarship(string title, int scholarshipId = 0)
        {
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                // Both deletes in one transaction so a failure cannot leave applications deleted but the scholarship kept.
                using var tx = conn.BeginTransaction();
                using (var cmdDelApps = new SqlCommand(
                    "DELETE FROM Application WHERE scholarship_id IN (SELECT scholarship_id FROM Scholarship WHERE (@id > 0 AND scholarship_id = @id) OR (@id <= 0 AND scholarship_name = @t));", conn, tx))
                {
                    cmdDelApps.Parameters.AddWithValue("@t", title);
                    cmdDelApps.Parameters.AddWithValue("@id", scholarshipId);
                    cmdDelApps.ExecuteNonQuery();
                }

                using (var cmd = new SqlCommand("DELETE FROM Scholarship WHERE (@id > 0 AND scholarship_id = @id) OR (@id <= 0 AND scholarship_name = @t);", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@t", title);
                    cmd.Parameters.AddWithValue("@id", scholarshipId);
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
            catch (Exception ex) when (IsDataError(ex))
            {
                return (false, DescribeDataError(ex, "The scholarship was not deleted"));
            }
            catch
            {
                if (scholarshipId > 0)
                    _fallbackScholarships.RemoveAll(s => s.ScholarshipId == scholarshipId);
                else
                    _fallbackScholarships.RemoveAll(s => s.Title.Equals(title, StringComparison.OrdinalIgnoreCase));
            }

            return (true, $"{title} was deleted.");
        }

        // ====================================================================
        // APPLICATIONS (SQL dbo.Application JOIN Applicant & Scholarship)
        // ====================================================================
        public List<ApplicationItem> GetApplications()
        {
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                string sql = BuildApplicationSelectSql(conn, scopeToApplicant: false, filterById: false);
                using var cmd = new SqlCommand(sql, conn);
                using var rdr = cmd.ExecuteReader();
                var list = new List<ApplicationItem>();
                while (rdr.Read())
                    list.Add(ReadApplication(rdr));
                return list;
            }
            catch
            {
                return _fallbackApplications.ToList();
            }
        }

        public ApplicantProfileItem GetApplicantProfile(long authenticatedAccountId)
        {
            if (authenticatedAccountId <= 0)
                throw new InvalidOperationException("A valid authenticated applicant account is required.");

            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                const string sql = @"
                    SELECT applicant.applicant_id, applicant.applicant_name, applicant.applicant_age,
                           applicant.applicant_contact_info, applicant.applicant_program, applicant.applicant_gpa,
                           applicant.current_school, applicant.family_background
                    FROM dbo.AuthAccount AS account
                    INNER JOIN dbo.Applicant AS applicant ON applicant.applicant_id = account.applicant_id
                    WHERE account.account_id = @accountId AND account.role = 'Applicant' AND account.is_active = 1;";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@accountId", authenticatedAccountId);
                using var reader = cmd.ExecuteReader();
                if (!reader.Read())
                    throw new InvalidOperationException("The authenticated applicant profile was not found or is no longer active.");

                return new ApplicantProfileItem(
                    reader.GetInt32(0),
                    reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                    reader.IsDBNull(2) ? 0 : reader.GetInt32(2),
                    reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                    reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                    reader.IsDBNull(5) ? 0m : reader.GetDecimal(5),
                    reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
                    reader.IsDBNull(7) ? string.Empty : reader.GetString(7));
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("The applicant profile could not be loaded from the authentication database.", ex);
            }
        }

        public List<ApplicationItem> GetApplicationsForApplicant(long authenticatedAccountId)
        {
            if (authenticatedAccountId <= 0)
                throw new InvalidOperationException("A valid authenticated applicant account is required.");

            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                string sql = BuildApplicationSelectSql(conn, scopeToApplicant: true, filterById: false);
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@accountId", authenticatedAccountId);
                using var reader = cmd.ExecuteReader();
                var applications = new List<ApplicationItem>();
                while (reader.Read())
                    applications.Add(ReadApplication(reader));
                return applications;
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("The authenticated applicant's applications could not be loaded.", ex);
            }
        }

        public ApplicationItem? GetApplicationForApplicant(long authenticatedAccountId, int applicationId)
        {
            if (authenticatedAccountId <= 0 || applicationId <= 0)
                throw new InvalidOperationException("A valid authenticated applicant account and application are required.");

            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                string sql = BuildApplicationSelectSql(conn, scopeToApplicant: true, filterById: true);
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@accountId", authenticatedAccountId);
                cmd.Parameters.AddWithValue("@applicationId", applicationId);
                using var reader = cmd.ExecuteReader();
                return reader.Read() ? ReadApplication(reader) : null;
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("The requested application could not be verified for this account.", ex);
            }
        }

        private static string BuildApplicationSelectSql(SqlConnection connection, bool scopeToApplicant, bool filterById)
        {
            bool legacyApplicationSchema = HasColumn(connection, "dbo.Application", "submitted_date");
            bool legacyScholarshipSchema = HasColumn(connection, "dbo.Scholarship", "title");
            string submittedColumn = legacyApplicationSchema ? "a.submitted_date" : "a.submission_date";
            string statusColumn = legacyApplicationSchema ? "a.status" : "a.application_status";
            string scholarshipNameColumn = legacyScholarshipSchema ? "s.title" : "s.scholarship_name";
            string sponsorColumn = legacyScholarshipSchema ? "s.provider" : "s.sponsor";
            string codeColumn = HasColumn(connection, "dbo.Application", "application_code")
                ? "COALESCE(NULLIF(a.application_code, ''), CONCAT('APP-2026-', RIGHT('0000' + CONVERT(varchar(20), a.application_id), 4)))"
                : "CONCAT('APP-2026-', RIGHT('0000' + CONVERT(varchar(20), a.application_id), 4))";
            string notesColumn = HasColumn(connection, "dbo.Application", "remarks")
                ? "ISNULL(a.remarks, CONCAT('Status: ', ISNULL(" + statusColumn + ", 'Pending'), ' (ScholarshipTrackerDB)'))"
                : "CONCAT('Status: ', ISNULL(" + statusColumn + ", 'Pending'), ' (ScholarshipTrackerDB)')";
            string accountJoin = scopeToApplicant
                ? @"INNER JOIN dbo.AuthAccount AS account
                        ON account.account_id = @accountId AND account.role = 'Applicant'
                       AND account.is_active = 1 AND account.applicant_id = a.applicant_id"
                : string.Empty;
            string applicationFilter = filterById ? "WHERE a.application_id = @applicationId" : string.Empty;

            return $@"
                SELECT a.application_id, {codeColumn} AS application_code, a.applicant_id,
                       ISNULL(ap.applicant_name, '') AS applicant_name,
                       ISNULL(ap.applicant_program, '') AS applicant_program,
                       a.scholarship_id, ISNULL({scholarshipNameColumn}, 'Scholarship') AS scholarship_name,
                       ISNULL({sponsorColumn}, '') AS sponsor, {submittedColumn} AS submitted_date,
                       ISNULL({statusColumn}, 'Pending') AS application_status, {notesColumn} AS reviewer_notes
                FROM dbo.Application AS a
                {accountJoin}
                INNER JOIN dbo.Applicant AS ap ON ap.applicant_id = a.applicant_id
                LEFT JOIN dbo.Scholarship AS s ON s.scholarship_id = a.scholarship_id
                {applicationFilter}
                ORDER BY a.application_id DESC;";
        }

        private static bool HasColumn(SqlConnection connection, string tableName, string columnName)
        {
            using var command = new SqlCommand("SELECT CASE WHEN COL_LENGTH(@tableName, @columnName) IS NULL THEN 0 ELSE 1 END;", connection);
            command.Parameters.AddWithValue("@tableName", tableName);
            command.Parameters.AddWithValue("@columnName", columnName);
            return Convert.ToInt32(command.ExecuteScalar()) == 1;
        }

        private static ApplicationItem ReadApplication(SqlDataReader reader)
        {
            int applicationId = reader.GetInt32(0);
            string code = reader.IsDBNull(1) ? $"APP-2026-{applicationId:D4}" : reader.GetString(1);
            int applicantId = reader.GetInt32(2);
            string applicantName = reader.IsDBNull(3) ? string.Empty : reader.GetString(3);
            string program = reader.IsDBNull(4) ? string.Empty : reader.GetString(4);
            int scholarshipId = reader.IsDBNull(5) ? 0 : reader.GetInt32(5);
            string scholarshipName = reader.IsDBNull(6) ? "Scholarship" : reader.GetString(6);
            string sponsor = reader.IsDBNull(7) ? string.Empty : reader.GetString(7);
            string submitted = reader.IsDBNull(8) ? string.Empty : reader.GetValue(8) is DateTime date
                ? date.ToString("yyyy-MM-dd")
                : Convert.ToString(reader.GetValue(8), CultureInfo.InvariantCulture) ?? string.Empty;
            string status = reader.IsDBNull(9) ? "Pending" : reader.GetString(9);
            string notes = reader.IsDBNull(10) ? $"Status: {status} (ScholarshipTrackerDB)" : reader.GetString(10);
            return new ApplicationItem(applicationId, code, applicantId, applicantName, program,
                scholarshipId, scholarshipName, sponsor, submitted, status, notes, 3, 3);
        }

        public (bool SavedToSql, string Message) SubmitApplication(long authenticatedAccountId, int scholarshipId, string applicantName, string scholarshipTitle)
        {
            if (authenticatedAccountId <= 0)
                throw new InvalidOperationException("A valid authenticated applicant account is required to submit an application.");

            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                bool legacyApplicationSchema = HasColumn(conn, "dbo.Application", "submitted_date");
                string submittedColumn = legacyApplicationSchema ? "submitted_date" : "submission_date";
                string statusColumn = legacyApplicationSchema ? "status" : "application_status";
                var insertColumns = new List<string> { "applicant_id", "scholarship_id", submittedColumn, statusColumn };
                var selectValues = new List<string> { "account.applicant_id", "@scholarshipId", legacyApplicationSchema ? "CONVERT(varchar(10), GETDATE(), 23)" : "CAST(GETDATE() AS date)", "'Pending'" };
                string applicationCode = $"APP-{DateTime.Now.Year}-{Guid.NewGuid():N}";
                if (HasColumn(conn, "dbo.Application", "application_code"))
                {
                    insertColumns.Insert(0, "application_code");
                    selectValues.Insert(0, "@applicationCode");
                }
                bool hasRemarks = HasColumn(conn, "dbo.Application", "remarks");
                if (hasRemarks)
                {
                    insertColumns.Add("remarks");
                    selectValues.Add("@remarks");
                }

                string sql = $@"
                    INSERT INTO dbo.Application ({string.Join(", ", insertColumns)})
                    OUTPUT INSERTED.applicant_id
                    SELECT {string.Join(", ", selectValues)}
                    FROM dbo.AuthAccount AS account
                    WHERE account.account_id = @accountId AND account.role = 'Applicant' AND account.is_active = 1;";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@accountId", authenticatedAccountId);
                cmd.Parameters.AddWithValue("@scholarshipId", scholarshipId);
                if (insertColumns.Contains("application_code"))
                    cmd.Parameters.AddWithValue("@applicationCode", applicationCode);
                if (hasRemarks)
                    cmd.Parameters.AddWithValue("@remarks", "Submitted via Applicant Portal.");
                object? result = cmd.ExecuteScalar();
                if (result is null || result == DBNull.Value)
                    throw new InvalidOperationException("The authenticated applicant account is invalid or inactive.");
                int applicantId = Convert.ToInt32(result);

                AddRoleNotification(PortalRole.Validator, new NotificationItem(
                    0, applicantId, "Application submitted for review", $"{applicantName} submitted an application for {scholarshipTitle}.", "Application review", "Just now", true));

                return (true, $"Application for {scholarshipTitle} saved to SQL Server (dbo.Application).");
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("The application could not be submitted to the database.", ex);
            }
        }

        public void UpdateApplicationStatus(string code, string newStatus, string notes)
        {
            int appId = 0;
            if (code.StartsWith("APP-2026-", StringComparison.OrdinalIgnoreCase))
                int.TryParse(code.Substring(9), out appId);

            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                const string sql = "UPDATE Application SET application_status = @st WHERE application_id = @id;";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@st", newStatus);
                cmd.Parameters.AddWithValue("@id", appId);
                cmd.ExecuteNonQuery();
            }
            catch
            {
                int idx = _fallbackApplications.FindIndex(a => a.Code.Equals(code, StringComparison.OrdinalIgnoreCase) || a.ApplicationId == appId);
                if (idx >= 0)
                {
                    var app = _fallbackApplications[idx];
                    _fallbackApplications[idx] = app with { Status = newStatus, ReviewerNotes = notes };
                }
            }
        }

        // ====================================================================
        // DOCUMENTS (SQL dbo.Document JOIN Applicant)
        // ====================================================================
        public List<DocumentItem> GetDocuments()
        {
            try
            {
                return GetDocumentsFromDatabase(null, null);
            }
            catch
            {
                return _fallbackDocuments.ToList();
            }
        }

        public List<DocumentItem> GetDocumentsForValidator(long authenticatedAccountId)
        {
            if (authenticatedAccountId <= 0)
                throw new InvalidOperationException("A signed-in Validator account is required to view submitted documents.");

            try
            {
                return GetDocumentsFromDatabase(authenticatedAccountId, null);
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("Applicant documents could not be loaded from the database.", ex);
            }
        }

        public List<DocumentItem> GetDocumentsForApplicant(long authenticatedAccountId)
        {
            if (authenticatedAccountId <= 0)
                throw new InvalidOperationException("A signed-in Applicant account is required to view submitted documents.");

            try
            {
                return GetDocumentsFromDatabase(null, authenticatedAccountId);
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("Your submitted documents could not be loaded from the database.", ex);
            }
        }

        private List<DocumentItem> GetDocumentsFromDatabase(long? validatorAccountId, long? applicantAccountId)
        {
            using var conn = new SqlConnection(_connectionString);
            conn.Open();
            EnsureDocumentSchema(conn);
            if (validatorAccountId.HasValue || applicantAccountId.HasValue)
            {
                bool isValidator = validatorAccountId.HasValue;
                long accountId = validatorAccountId ?? applicantAccountId!.Value;
                string authorizationSql = isValidator
                    ? @"SELECT CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.AuthAccount AS account
                        INNER JOIN dbo.Validator AS staff ON staff.validator_id = account.staff_id AND staff.is_active = 1
                        WHERE account.account_id = @accountId AND account.role = 'Validator' AND account.is_active = 1)
                        THEN 1 ELSE 0 END;"
                    : @"SELECT CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.AuthAccount AS account
                        WHERE account.account_id = @accountId AND account.role = 'Applicant' AND account.is_active = 1
                          AND EXISTS (SELECT 1 FROM dbo.Applicant AS applicant WHERE applicant.applicant_id = account.applicant_id))
                        THEN 1 ELSE 0 END;";
                using var authorization = new SqlCommand(authorizationSql, conn);
                authorization.Parameters.Add("@accountId", System.Data.SqlDbType.BigInt).Value = accountId;
                if (Convert.ToInt32(authorization.ExecuteScalar()) != 1)
                    throw new InvalidOperationException(isValidator
                        ? "The signed-in account is not an active Validator account."
                        : "The signed-in account is not an active Applicant account.");
            }
            bool hasApplicantId = HasColumn(conn, "dbo.Document", "applicant_id");
            bool hasLegacyApplicantName = HasColumn(conn, "dbo.Document", "applicant_name");
            bool hasMessageColumn = HasColumn(conn, "dbo.Document", "document_message");
            bool hasSubmissionDateColumn = HasColumn(conn, "dbo.Document", "document_submission_date");
            bool hasDocumentStatusColumn = HasColumn(conn, "dbo.Document", "document_status");
            bool hasLegacyFileName = HasColumn(conn, "dbo.Document", "file_name");
            bool legacyScholarshipSchema = HasColumn(conn, "dbo.Scholarship", "title");
            string applicantIdExpression = hasApplicantId
                ? "COALESCE(d.applicant_id, app.applicant_id, ap.applicant_id)"
                : "COALESCE(app.applicant_id, ap.applicant_id)";
            string applicantNameExpression = hasLegacyApplicantName
                ? "COALESCE(ap.applicant_name, d.applicant_name, 'Unknown applicant')"
                : "COALESCE(ap.applicant_name, 'Unknown applicant')";
            string documentTypeExpression = hasMessageColumn ? "d.document_message" : "d.doc_type";
            string submissionDateExpression = hasSubmissionDateColumn ? "d.document_submission_date" : "TRY_CONVERT(date, d.uploaded_date)";
            string statusExpression = hasDocumentStatusColumn ? "d.document_status" : "d.status";
            string fileNameExpression = hasLegacyFileName ? "COALESCE(d.actual_file_name, d.file_name)" : "d.actual_file_name";
            string scholarshipNameExpression = legacyScholarshipSchema ? "s.title" : "s.scholarship_name";
            string applicantScope = hasLegacyApplicantName
                ? $"(account.applicant_id = {applicantIdExpression} OR LOWER(account.display_name) = LOWER(d.applicant_name))"
                : $"account.applicant_id = {applicantIdExpression}";
            string applicantJoin = hasApplicantId
                ? hasLegacyApplicantName
                    ? "(ap.applicant_id = COALESCE(d.applicant_id, app.applicant_id) OR (d.applicant_id IS NULL AND app.applicant_id IS NULL AND LOWER(ap.applicant_name) = LOWER(d.applicant_name)))"
                    : "ap.applicant_id = COALESCE(d.applicant_id, app.applicant_id)"
                : hasLegacyApplicantName
                    ? "((app.applicant_id IS NOT NULL AND ap.applicant_id = app.applicant_id) OR (app.applicant_id IS NULL AND LOWER(ap.applicant_name) = LOWER(d.applicant_name)))"
                    : "ap.applicant_id = app.applicant_id";

            using var cmd = new SqlCommand($@"
                SELECT d.document_id, ISNULL({applicantIdExpression}, 0), {applicantNameExpression},
                       ISNULL({documentTypeExpression}, 'Supporting Document'), {submissionDateExpression},
                       ISNULL({statusExpression}, 'Pending'), {fileNameExpression}, d.content_type,
                       CASE WHEN d.file_content IS NULL THEN CAST(0 AS bit) ELSE CAST(1 AS bit) END,
                       DATALENGTH(d.file_content), d.application_id,
                       ISNULL({scholarshipNameExpression}, 'Unlinked legacy document')
                FROM dbo.Document AS d
                LEFT JOIN dbo.Application AS app ON app.application_id = d.application_id
                LEFT JOIN dbo.Applicant AS ap ON {applicantJoin}
                LEFT JOIN dbo.Scholarship AS s ON s.scholarship_id = app.scholarship_id
                WHERE (@validatorAccountId IS NULL AND @applicantAccountId IS NULL)
                   OR (@validatorAccountId IS NOT NULL AND EXISTS (
                    SELECT 1 FROM dbo.AuthAccount AS account
                    INNER JOIN dbo.Validator AS validator ON validator.validator_id = account.staff_id AND validator.is_active = 1
                    WHERE account.account_id = @validatorAccountId AND account.role = 'Validator' AND account.is_active = 1))
                   OR (@applicantAccountId IS NOT NULL AND EXISTS (
                    SELECT 1 FROM dbo.AuthAccount AS account
                    WHERE account.account_id = @applicantAccountId AND account.role = 'Applicant' AND account.is_active = 1
                      AND {applicantScope}))
                ORDER BY d.document_id DESC;", conn);
            cmd.Parameters.Add("@validatorAccountId", System.Data.SqlDbType.BigInt).Value = validatorAccountId.HasValue ? validatorAccountId.Value : DBNull.Value;
            cmd.Parameters.Add("@applicantAccountId", System.Data.SqlDbType.BigInt).Value = applicantAccountId.HasValue ? applicantAccountId.Value : DBNull.Value;
            using var rdr = cmd.ExecuteReader();
            var list = new List<DocumentItem>();
            while (rdr.Read())
            {
                int docId = rdr.GetInt32(0);
                int appId = rdr.GetInt32(1);
                string applicantName = rdr.GetString(2);
                string docType = rdr.GetString(3);
                string uploaded = rdr.IsDBNull(4) ? "Unknown" : rdr.GetDateTime(4).ToString("yyyy-MM-dd");
                string status = rdr.GetString(5);
                string fileName = rdr.IsDBNull(6) ? string.Empty : rdr.GetString(6);
                string contentType = rdr.IsDBNull(7) ? string.Empty : rdr.GetString(7);
                bool hasFile = rdr.GetBoolean(8);
                long fileLength = rdr.IsDBNull(9) ? 0 : rdr.GetInt64(9);
                int? applicationId = rdr.IsDBNull(10) ? null : rdr.GetInt32(10);
                string application = rdr.GetString(11);
                if (applicationId.HasValue)
                    application = $"Application #{applicationId.Value} — {application}";
                string sizeLabel = fileLength == 0 ? "Unavailable" : $"{Math.Max(1, (fileLength + 1023) / 1024)} KB";
                list.Add(new DocumentItem(docId, appId, fileName, docType, applicantName, uploaded, status, sizeLabel,
                    docType, contentType, hasFile, applicationId, application));
            }
            return list;
        }

        public DocumentFile GetDocumentFileForValidator(long authenticatedAccountId, int documentId)
        {
            if (authenticatedAccountId <= 0 || documentId <= 0)
                throw new InvalidOperationException("A signed-in Validator and a valid document are required.");

            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                EnsureDocumentSchema(conn);
                using var cmd = new SqlCommand(@"
                    SELECT d.actual_file_name, d.content_type, d.file_content
                    FROM dbo.Document AS d
                    WHERE d.document_id = @documentId AND d.file_content IS NOT NULL
                      AND EXISTS (
                        SELECT 1 FROM dbo.AuthAccount AS account
                        INNER JOIN dbo.Validator AS validator ON validator.validator_id = account.staff_id AND validator.is_active = 1
                        WHERE account.account_id = @accountId AND account.role = 'Validator' AND account.is_active = 1);", conn);
                cmd.Parameters.Add("@documentId", System.Data.SqlDbType.Int).Value = documentId;
                cmd.Parameters.Add("@accountId", System.Data.SqlDbType.BigInt).Value = authenticatedAccountId;
                using var reader = cmd.ExecuteReader();
                if (!reader.Read())
                    throw new InvalidOperationException("This document is unavailable or your Validator account is not authorized to access it.");
                string fileName = Path.GetFileName(reader.GetString(0));
                string contentType = reader.IsDBNull(1) ? "application/octet-stream" : reader.GetString(1);
                byte[] content = (byte[])reader[2];
                return new DocumentFile(content, fileName, contentType);
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("The applicant document could not be retrieved from the database.", ex);
            }
        }

        public void AddDocument(long authenticatedAccountId, int applicationId, string fileName, string contentType, byte[] content, string docType)
        {
            if (authenticatedAccountId <= 0 || applicationId <= 0 || content.Length == 0)
                throw new InvalidOperationException("A signed-in applicant and a non-empty document file are required.");
            if (content.Length > 25 * 1024 * 1024)
                throw new InvalidOperationException("Documents must be 25 MB or smaller.");

            string safeFileName = Path.GetFileName(fileName);
            string msg = docType.Length > 50 ? docType[..50] : docType;
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                EnsureDocumentSchema(conn);
                var columns = new List<string>();
                var values = new List<string>();
                void AddColumn(string column, string value)
                {
                    if (HasColumn(conn, "dbo.Document", column))
                    {
                        columns.Add(column);
                        values.Add(value);
                    }
                }

                AddColumn("applicant_id", "account.applicant_id");
                AddColumn("application_id", "application.application_id");
                AddColumn("document_message", "@type");
                AddColumn("doc_type", "@type");
                AddColumn("document_submission_date", "CAST(GETDATE() AS date)");
                AddColumn("uploaded_date", "CONVERT(varchar(10), GETDATE(), 23)");
                AddColumn("document_status", "'Submitted'");
                AddColumn("status", "'Submitted'");
                AddColumn("actual_file_name", "@fileName");
                AddColumn("file_name", "@fileName");
                AddColumn("content_type", "@contentType");
                AddColumn("file_content", "@content");
                AddColumn("applicant_name", "account.display_name");
                AddColumn("remarks", "@type");

                using var cmd = new SqlCommand($@"
                    INSERT INTO dbo.Document ({string.Join(", ", columns)})
                    SELECT {string.Join(", ", values)}
                    FROM dbo.AuthAccount AS account
                    INNER JOIN dbo.Application AS application ON application.application_id = @applicationId AND application.applicant_id = account.applicant_id
                    WHERE account.account_id = @accountId AND account.role = 'Applicant' AND account.is_active = 1
                      AND EXISTS (SELECT 1 FROM dbo.Applicant applicant WHERE applicant.applicant_id = account.applicant_id);", conn);
                cmd.Parameters.Add("@type", System.Data.SqlDbType.VarChar, 50).Value = msg;
                cmd.Parameters.Add("@fileName", System.Data.SqlDbType.NVarChar, 255).Value = safeFileName;
                cmd.Parameters.Add("@contentType", System.Data.SqlDbType.VarChar, 100).Value = contentType;
                cmd.Parameters.Add("@content", System.Data.SqlDbType.VarBinary, -1).Value = content;
                cmd.Parameters.Add("@accountId", System.Data.SqlDbType.BigInt).Value = authenticatedAccountId;
                cmd.Parameters.Add("@applicationId", System.Data.SqlDbType.Int).Value = applicationId;
                if (cmd.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("The application could not be verified for the signed-in Applicant account.");
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("The document could not be saved to database storage.", ex);
            }
        }

        private void EnsureDocumentSchema(SqlConnection conn)
        {
            if (_documentSchemaReady)
                return;

            using var cmd = new SqlCommand(@"
                IF COL_LENGTH(N'dbo.Document', N'application_id') IS NULL
                    ALTER TABLE dbo.Document ADD application_id int NULL REFERENCES dbo.Application(application_id);
                IF COL_LENGTH(N'dbo.Document', N'actual_file_name') IS NULL
                    ALTER TABLE dbo.Document ADD actual_file_name nvarchar(255) NULL;
                IF COL_LENGTH(N'dbo.Document', N'content_type') IS NULL
                    ALTER TABLE dbo.Document ADD content_type varchar(100) NULL;
                IF COL_LENGTH(N'dbo.Document', N'file_content') IS NULL
                    ALTER TABLE dbo.Document ADD file_content varbinary(max) NULL;", conn);
            cmd.ExecuteNonQuery();
            _documentSchemaReady = true;
        }

        public void UpdateDocumentStatus(int documentId, string fileName, string newStatus, string note)
        {
            int applicantId = 0;
            bool updatedInDatabase = false;
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                const string sql = "UPDATE Document SET document_status = @st OUTPUT INSERTED.applicant_id WHERE document_id = @id AND ISNULL(document_status, '') <> @st;";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@st", newStatus);
                cmd.Parameters.AddWithValue("@id", documentId);
                object? result = cmd.ExecuteScalar();
                if (result is not null && result != DBNull.Value)
                {
                    applicantId = Convert.ToInt32(result);
                    updatedInDatabase = true;
                }
            }
            catch
            {
                int idx = _fallbackDocuments.FindIndex(d => d.DocumentId == documentId || d.FileName.Equals(fileName, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    var d = _fallbackDocuments[idx];
                    applicantId = d.ApplicantId;
                    _fallbackDocuments[idx] = d with { Status = newStatus, MetaNote = string.IsNullOrWhiteSpace(note) ? d.MetaNote : note };
                }
            }

            if (updatedInDatabase && applicantId > 0 && (newStatus.Equals("Verified", StringComparison.OrdinalIgnoreCase) ||
                                    newStatus.Equals("Needs correction", StringComparison.OrdinalIgnoreCase)))
                AddRoleNotification(PortalRole.Moderator, new NotificationItem(
                    0, 0, "Application validation completed", $"Document {fileName} was validated: {newStatus}.", "Validation complete", "Just now", true));
        }

        public void UpdateDocumentStatus(string fileName, string newStatus, string note)
        {
            int docId = 0;
            if (fileName.StartsWith("DOC-", StringComparison.OrdinalIgnoreCase) && fileName.Length >= 7)
                int.TryParse(fileName.Substring(4, 3), out docId);
            UpdateDocumentStatus(docId, fileName, newStatus, note);
        }

        // ====================================================================
        // STAFF TABLES (SQL dbo.Admin, dbo.Moderator, dbo.Validator)
        // ====================================================================
        public List<StaffAccountItem> GetAdmins() => GetStaffFromSql("Admin", "admin_id", "admin_email", "20 scholarships", _fallbackAdmins);
        public List<StaffAccountItem> GetModerators() => GetStaffFromSql("Moderator", "moderator_id", "moderator_email", "18 applications", _fallbackModerators);
        public List<StaffAccountItem> GetValidators() => GetStaffFromSql("Validator", "validator_id", "validator_email", "35 documents", _fallbackValidators);

        private List<StaffAccountItem> GetStaffFromSql(string table, string idCol, string emailCol, string metricLabel, List<StaffAccountItem> fallback)
        {
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                string sql = $"SELECT {idCol}, username, {emailCol}, is_active FROM {table} ORDER BY {idCol} ASC;";
                using var cmd = new SqlCommand(sql, conn);
                using var rdr = cmd.ExecuteReader();
                var list = new List<StaffAccountItem>();
                while (rdr.Read())
                {
                    int id = rdr.GetInt32(0);
                    string username = rdr.GetString(1);
                    string email = rdr.GetString(2);
                    bool active = rdr.GetBoolean(3);
                    list.Add(new StaffAccountItem(
                        id, MakeInitials(username), username, email, "0917 000 0000",
                        table, active ? "Active" : "Inactive", 20, metricLabel));
                }
                return list;
            }
            catch
            {
                return fallback.ToList();
            }
        }

        public (bool Ok, string Message) UpsertStaff(List<StaffAccountItem> targetList, StaffAccountItem item, string? originalName = null)
        {
            string role = item.Role;
            string table = role.Equals("Moderator", StringComparison.OrdinalIgnoreCase) ? "Moderator" :
                           role.Equals("Validator", StringComparison.OrdinalIgnoreCase) ? "Validator" : "Admin";
            string emailCol = $"{table.ToLowerInvariant()}_email";
            bool isActive = item.Status.Equals("Active", StringComparison.OrdinalIgnoreCase);

            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                if (!string.IsNullOrWhiteSpace(originalName))
                {
                    string updSql = $"UPDATE {table} SET username = @u, {emailCol} = @e, is_active = @act WHERE username = @orig;";
                    using var cmd = new SqlCommand(updSql, conn);
                    cmd.Parameters.AddWithValue("@u", item.Name);
                    cmd.Parameters.AddWithValue("@e", item.Email);
                    cmd.Parameters.AddWithValue("@act", isActive);
                    cmd.Parameters.AddWithValue("@orig", originalName);
                    int rows = cmd.ExecuteNonQuery();
                    if (rows == 0)
                    {
                        string insSql = $"INSERT INTO {table} (username, {emailCol}, is_active) VALUES (@u, @e, @act);";
                        using var insCmd = new SqlCommand(insSql, conn);
                        insCmd.Parameters.AddWithValue("@u", item.Name);
                        insCmd.Parameters.AddWithValue("@e", item.Email);
                        insCmd.Parameters.AddWithValue("@act", isActive);
                        insCmd.ExecuteNonQuery();
                    }
                }
                else
                {
                    string insSql = $"INSERT INTO {table} (username, {emailCol}, is_active) VALUES (@u, @e, @act);";
                    using var cmd = new SqlCommand(insSql, conn);
                    cmd.Parameters.AddWithValue("@u", item.Name);
                    cmd.Parameters.AddWithValue("@e", item.Email);
                    cmd.Parameters.AddWithValue("@act", isActive);
                    cmd.ExecuteNonQuery();
                }
            }
            catch (Exception ex) when (IsDataError(ex))
            {
                return (false, DescribeDataError(ex, $"The {table.ToLowerInvariant()} account was not saved"));
            }
            catch
            {
                var fallback = table == "Moderator" ? _fallbackModerators : table == "Validator" ? _fallbackValidators : _fallbackAdmins;
                int idx = string.IsNullOrWhiteSpace(originalName) ? -1 : fallback.FindIndex(x => x.Name.Equals(originalName, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) fallback[idx] = item;
                else fallback.Insert(0, item);
            }

            return (true, $"{item.Role} account for {item.Name} saved.");
        }

        public void DeleteStaff(List<StaffAccountItem> targetList, string name, string roleLabel = "Moderator")
        {
            string table = roleLabel.Equals("Validator", StringComparison.OrdinalIgnoreCase) ? "Validator" :
                           roleLabel.Equals("Admin", StringComparison.OrdinalIgnoreCase) ? "Admin" : "Moderator";
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                using var cmd = new SqlCommand($"DELETE FROM {table} WHERE username = @u;", conn);
                cmd.Parameters.AddWithValue("@u", name);
                cmd.ExecuteNonQuery();
            }
            catch
            {
                // Only touch the list of the role being edited; the same name may exist under another role.
                var fallback = table == "Validator" ? _fallbackValidators : table == "Admin" ? _fallbackAdmins : _fallbackModerators;
                fallback.RemoveAll(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            }


        }

        // ====================================================================
        // NOTIFICATIONS (account-scoped dbo.Notifications records)
        // ====================================================================
        public List<NotificationItem> GetNotifications(PortalRole role, long accountId)
        {
            if (accountId <= 0)
                throw new InvalidOperationException("A valid signed-in account is required to read notifications.");

            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                EnsureNotificationSchema(conn);
                using var cmd = new SqlCommand(@"
                    SELECT notification_id, ISNULL(applicant_id, 0),
                           ISNULL(notif_title, CONCAT('Notification #', notification_id)),
                           ISNULL(notif_message, ''), ISNULL(notif_category, 'System activity'),
                           COALESCE(notif_created_at, CAST(notif_date AS datetime2), SYSUTCDATETIME()),
                           CASE WHEN LOWER(ISNULL(notif_status, 'Unread')) = 'unread' THEN 1 ELSE 0 END,
                           target_account_id, target_role
                    FROM dbo.Notifications
                    WHERE target_account_id = @accountId AND target_role = @role
                      AND notif_title IS NOT NULL AND notif_message IS NOT NULL
                      AND EXISTS (SELECT 1 FROM dbo.AuthAccount a
                          WHERE a.account_id = @accountId AND a.role = @role AND a.is_active = 1
                            AND ((a.role = 'Applicant' AND EXISTS (SELECT 1 FROM dbo.Applicant ap WHERE ap.applicant_id = a.applicant_id))
                              OR (a.role = 'Admin' AND EXISTS (SELECT 1 FROM dbo.Admin staff WHERE staff.admin_id = a.staff_id AND staff.is_active = 1))
                              OR (a.role = 'Moderator' AND EXISTS (SELECT 1 FROM dbo.Moderator staff WHERE staff.moderator_id = a.staff_id AND staff.is_active = 1))
                              OR (a.role = 'Validator' AND EXISTS (SELECT 1 FROM dbo.Validator staff WHERE staff.validator_id = a.staff_id AND staff.is_active = 1))))
                       AND ((@role = 'Validator' AND notif_category = 'Application review')
                         OR (@role = 'Moderator' AND notif_category IN ('Applicant registration', 'Scholarship added', 'Validation complete'))
                         OR (@role = 'Admin' AND notif_category = 'Applicant registration'))
                     ORDER BY COALESCE(notif_created_at, CAST(notif_date AS datetime2)) DESC, notification_id DESC;", conn);
                cmd.Parameters.AddWithValue("@accountId", accountId);
                cmd.Parameters.AddWithValue("@role", role.ToString());
                using var rdr = cmd.ExecuteReader();
                var list = new List<NotificationItem>();
                while (rdr.Read())
                {
                    DateTime received = rdr.GetDateTime(5);
                    list.Add(new NotificationItem(
                        rdr.GetInt32(0), rdr.GetInt32(1), rdr.GetString(2), rdr.GetString(3), rdr.GetString(4),
                        received.ToLocalTime().ToString("yyyy-MM-dd HH:mm"), rdr.GetInt32(6) == 1,
                        rdr.GetInt64(7), Enum.Parse<PortalRole>(rdr.GetString(8), ignoreCase: true)));
                }
                return list;
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("Notifications could not be loaded from the database.", ex);
            }
        }

        public void MarkNotificationRead(int notificationId, PortalRole role, long accountId)
        {
            if (notificationId <= 0 || accountId <= 0)
                throw new InvalidOperationException("A valid notification and signed-in account are required.");
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                EnsureNotificationSchema(conn);
                using var cmd = new SqlCommand(@"UPDATE dbo.Notifications SET notif_status = 'Read'
                    WHERE notification_id = @id AND target_role = @role AND target_account_id = @accountId
                      AND notif_title IS NOT NULL AND notif_message IS NOT NULL
                      AND ((@role = 'Validator' AND notif_category = 'Application review')
                        OR (@role = 'Moderator' AND notif_category IN ('Applicant registration', 'Scholarship added', 'Validation complete'))
                        OR (@role = 'Admin' AND notif_category = 'Applicant registration'))
                      AND EXISTS (SELECT 1 FROM dbo.AuthAccount a
                          WHERE a.account_id = @accountId AND a.role = @role AND a.is_active = 1
                            AND ((a.role = 'Applicant' AND EXISTS (SELECT 1 FROM dbo.Applicant ap WHERE ap.applicant_id = a.applicant_id))
                              OR (a.role = 'Admin' AND EXISTS (SELECT 1 FROM dbo.Admin staff WHERE staff.admin_id = a.staff_id AND staff.is_active = 1))
                              OR (a.role = 'Moderator' AND EXISTS (SELECT 1 FROM dbo.Moderator staff WHERE staff.moderator_id = a.staff_id AND staff.is_active = 1))
                              OR (a.role = 'Validator' AND EXISTS (SELECT 1 FROM dbo.Validator staff WHERE staff.validator_id = a.staff_id AND staff.is_active = 1))));", conn);
                cmd.Parameters.AddWithValue("@id", notificationId);
                cmd.Parameters.AddWithValue("@role", role.ToString());
                cmd.Parameters.AddWithValue("@accountId", accountId);
                if (cmd.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("This notification is no longer available to your account.");
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("The notification read status could not be saved.", ex);
            }
        }

        public void MarkAllNotificationsRead(PortalRole role, long accountId)
        {
            if (accountId <= 0)
                throw new InvalidOperationException("A valid signed-in account is required to update notifications.");
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                EnsureNotificationSchema(conn);
                using var cmd = new SqlCommand(@"UPDATE dbo.Notifications SET notif_status = 'Read'
                    WHERE target_role = @role AND target_account_id = @accountId AND ISNULL(notif_status, 'Unread') <> 'Read'
                      AND notif_title IS NOT NULL AND notif_message IS NOT NULL
                      AND ((@role = 'Validator' AND notif_category = 'Application review')
                        OR (@role = 'Moderator' AND notif_category IN ('Applicant registration', 'Scholarship added', 'Validation complete'))
                        OR (@role = 'Admin' AND notif_category = 'Applicant registration'))
                      AND EXISTS (SELECT 1 FROM dbo.AuthAccount a
                          WHERE a.account_id = @accountId AND a.role = @role AND a.is_active = 1
                            AND ((a.role = 'Applicant' AND EXISTS (SELECT 1 FROM dbo.Applicant ap WHERE ap.applicant_id = a.applicant_id))
                              OR (a.role = 'Admin' AND EXISTS (SELECT 1 FROM dbo.Admin staff WHERE staff.admin_id = a.staff_id AND staff.is_active = 1))
                              OR (a.role = 'Moderator' AND EXISTS (SELECT 1 FROM dbo.Moderator staff WHERE staff.moderator_id = a.staff_id AND staff.is_active = 1))
                              OR (a.role = 'Validator' AND EXISTS (SELECT 1 FROM dbo.Validator staff WHERE staff.validator_id = a.staff_id AND staff.is_active = 1))));", conn);
                cmd.Parameters.AddWithValue("@role", role.ToString());
                cmd.Parameters.AddWithValue("@accountId", accountId);
                cmd.ExecuteNonQuery();
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("Notification read statuses could not be saved.", ex);
            }
        }

        private void AddRoleNotification(PortalRole role, NotificationItem item)
        {
            bool permittedEvent = role switch
            {
                PortalRole.Validator => item.Category == "Application review",
                PortalRole.Moderator => item.Category is "Applicant registration" or "Scholarship added" or "Validation complete",
                PortalRole.Admin => item.Category == "Applicant registration",
                _ => false
            };
            if (!permittedEvent)
                throw new InvalidOperationException("This event is not configured to notify the selected role.");

            InsertNotification(role, item.Title, item.Message, item.Category);
        }

        private void InsertNotification(PortalRole role, string title, string message, string category)
        {
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                EnsureNotificationSchema(conn);
                using var cmd = new SqlCommand(@"
                    INSERT INTO dbo.Notifications
                        (applicant_id, target_account_id, target_role, notif_title, notif_message, notif_category, notif_date, notif_created_at, notif_status)
                    SELECT account.applicant_id, account.account_id, @role, @title, @message, @category, CAST(GETDATE() AS date), SYSUTCDATETIME(), 'Unread'
                    FROM dbo.AuthAccount AS account
                    WHERE account.role = @role AND account.is_active = 1
                      AND ((account.role = 'Admin' AND EXISTS (SELECT 1 FROM dbo.Admin staff WHERE staff.admin_id = account.staff_id AND staff.is_active = 1))
                        OR (account.role = 'Moderator' AND EXISTS (SELECT 1 FROM dbo.Moderator staff WHERE staff.moderator_id = account.staff_id AND staff.is_active = 1))
                        OR (account.role = 'Validator' AND EXISTS (SELECT 1 FROM dbo.Validator staff WHERE staff.validator_id = account.staff_id AND staff.is_active = 1)));", conn);
                cmd.Parameters.AddWithValue("@role", role.ToString());
                cmd.Parameters.AddWithValue("@title", title);
                cmd.Parameters.AddWithValue("@message", message);
                cmd.Parameters.AddWithValue("@category", category);
                int affected = cmd.ExecuteNonQuery();
                if (affected == 0)
                    throw new InvalidOperationException($"No active {role} accounts were found to receive the notification.");
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("The system event occurred, but its notification could not be saved.", ex);
            }
        }

        public void AddApplicantRegistrationNotifications(SqlConnection conn, SqlTransaction transaction, string applicantName)
        {
            EnsureNotificationSchema(conn, transaction);
            using var cmd = new SqlCommand(@"
                INSERT INTO dbo.Notifications
                    (applicant_id, target_account_id, target_role, notif_title, notif_message, notif_category, notif_date, notif_created_at, notif_status)
                SELECT NULL, recipient.account_id, recipient.role, N'New Applicant registered', @message,
                       N'Applicant registration', CAST(GETDATE() AS date), SYSUTCDATETIME(), 'Unread'
                FROM dbo.AuthAccount AS recipient
                WHERE recipient.role IN ('Moderator', 'Admin') AND recipient.is_active = 1
                  AND ((recipient.role = 'Admin' AND EXISTS (SELECT 1 FROM dbo.Admin staff WHERE staff.admin_id = recipient.staff_id AND staff.is_active = 1))
                    OR (recipient.role = 'Moderator' AND EXISTS (SELECT 1 FROM dbo.Moderator staff WHERE staff.moderator_id = recipient.staff_id AND staff.is_active = 1)));", conn, transaction);
            cmd.Parameters.AddWithValue("@message", $"Applicant {applicantName} registered.");
            cmd.ExecuteNonQuery();
        }

        private void EnsureNotificationSchema(SqlConnection conn, SqlTransaction? transaction = null)
        {
            if (_notificationSchemaReady)
                return;

            using var cmd = new SqlCommand(@"
                IF OBJECT_ID(N'dbo.Notifications', N'U') IS NULL
                    CREATE TABLE dbo.Notifications (
                        notification_id int NOT NULL IDENTITY(1,1) PRIMARY KEY,
                        applicant_id int NULL,
                        notif_date date NULL,
                        notif_status varchar(20) NULL);
                IF COL_LENGTH(N'dbo.Notifications', N'target_role') IS NULL
                    ALTER TABLE dbo.Notifications ADD target_role varchar(20) NOT NULL CONSTRAINT DF_Notifications_target_role DEFAULT ('Applicant');
                IF COL_LENGTH(N'dbo.Notifications', N'target_account_id') IS NULL
                    ALTER TABLE dbo.Notifications ADD target_account_id bigint NULL;
                IF COL_LENGTH(N'dbo.Notifications', N'notif_title') IS NULL
                    ALTER TABLE dbo.Notifications ADD notif_title nvarchar(200) NULL;
                IF COL_LENGTH(N'dbo.Notifications', N'notif_message') IS NULL
                    ALTER TABLE dbo.Notifications ADD notif_message nvarchar(max) NULL;
                IF COL_LENGTH(N'dbo.Notifications', N'notif_category') IS NULL
                    ALTER TABLE dbo.Notifications ADD notif_category nvarchar(100) NULL;
                IF COL_LENGTH(N'dbo.Notifications', N'notif_created_at') IS NULL
                    ALTER TABLE dbo.Notifications ADD notif_created_at datetime2 NULL;
                IF OBJECT_ID(N'dbo.AuthAccount', N'U') IS NOT NULL
                    UPDATE n SET target_account_id = a.account_id
                    FROM dbo.Notifications AS n
                    INNER JOIN dbo.AuthAccount AS a ON a.applicant_id = n.applicant_id AND a.role = 'Applicant'
                    WHERE n.target_role = 'Applicant' AND n.target_account_id IS NULL AND n.applicant_id IS NOT NULL;
                     IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Notifications') AND name = N'IX_Notifications_Recipient')
                         CREATE INDEX IX_Notifications_Recipient ON dbo.Notifications (target_role, target_account_id, notif_created_at DESC) INCLUDE (notif_status);", conn, transaction);
                cmd.ExecuteNonQuery();
            _notificationSchemaReady = true;
        }

        // ====================================================================
        // APPLICANT CRUD (SQL dbo.Applicant + Exact 20-Row PDF Seed Fallback)
        // ====================================================================
        public (bool SavedToSql, string Message) InsertApplicantToSql(
            string name, int age, string contact, string program, decimal gpa, string school, string familyBg)
        {
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                const string sql = @"
                    INSERT INTO Applicant (applicant_name, applicant_age, applicant_contact_info, applicant_program, applicant_gpa, current_school, family_background)
                    VALUES (@name, @age, @contact, @program, @gpa, @school, @familyBg);";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@name", name);
                cmd.Parameters.AddWithValue("@age", age);
                cmd.Parameters.AddWithValue("@contact", contact);
                cmd.Parameters.AddWithValue("@program", program);
                cmd.Parameters.AddWithValue("@gpa", gpa);
                cmd.Parameters.AddWithValue("@school", school);
                cmd.Parameters.AddWithValue("@familyBg", familyBg);
                cmd.ExecuteNonQuery();
                _applicantTableCache = null;
                return (true, "Saved directly to SQL Server (ScholarshipTrackerDB.dbo.Applicant).");
            }
            catch (Exception ex) when (IsDataError(ex))
            {
                return (false, DescribeDataError(ex, "The applicant was not saved"));
            }
            catch (Exception ex)
            {
                var dt = GetTableOrFallback("Applicant");
                int nextId = dt.Rows.Count > 0 ? dt.Rows.Cast<DataRow>().Max(r => Convert.ToInt32(r["applicant_id"])) + 1 : 1;
                dt.Rows.Add(nextId, name, age, contact, program, gpa, school, familyBg);
                _applicantTableCache = dt;
                return (false, $"SQL Server offline ({ex.Message.Split('\n')[0]}). Saved to local session table.");
            }
        }

        public (bool SavedToSql, string Message) UpdateApplicantInSql(
            int id, string name, int age, string contact, string program, decimal gpa, string school, string familyBg)
        {
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                const string sql = @"
                    UPDATE Applicant
                    SET applicant_name = @name, applicant_age = @age, applicant_contact_info = @contact,
                        applicant_program = @program, applicant_gpa = @gpa, current_school = @school, family_background = @familyBg
                    WHERE applicant_id = @id;";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@id", id);
                cmd.Parameters.AddWithValue("@name", name);
                cmd.Parameters.AddWithValue("@age", age);
                cmd.Parameters.AddWithValue("@contact", contact);
                cmd.Parameters.AddWithValue("@program", program);
                cmd.Parameters.AddWithValue("@gpa", gpa);
                cmd.Parameters.AddWithValue("@school", school);
                cmd.Parameters.AddWithValue("@familyBg", familyBg);
                cmd.ExecuteNonQuery();
                _applicantTableCache = null;
                return (true, $"Updated applicant #{id} in SQL Server.");
            }
            catch (Exception ex) when (IsDataError(ex))
            {
                return (false, DescribeDataError(ex, "The applicant was not saved"));
            }
            catch
            {
                var dt = GetTableOrFallback("Applicant");
                foreach (DataRow row in dt.Rows)
                {
                    if (Convert.ToInt32(row["applicant_id"]) == id)
                    {
                        row["applicant_name"] = name;
                        row["applicant_age"] = age;
                        row["applicant_contact_info"] = contact;
                        row["applicant_program"] = program;
                        row["applicant_gpa"] = gpa;
                        row["current_school"] = school;
                        row["family_background"] = familyBg;
                    }
                }
                return (false, $"Updated applicant #{id} in local session table.");
            }
        }

        public (bool DeletedFromSql, string Message) DeleteApplicantFromSql(int id)
        {
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                // One transaction: either the applicant and all dependent rows go, or nothing does.
                using var tx = conn.BeginTransaction();
                foreach (string sql in new[]
                {
                    "DELETE FROM Notifications WHERE applicant_id = @id;",
                    "DELETE FROM Document WHERE applicant_id = @id;",
                    "DELETE FROM Application WHERE applicant_id = @id;",
                    "DELETE FROM Applicant WHERE applicant_id = @id;"
                })
                {
                    using var cmd = new SqlCommand(sql, conn, tx);
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
                _applicantTableCache = null;
                return (true, $"Deleted applicant #{id} from SQL Server.");
            }
            catch (Exception ex) when (IsDataError(ex))
            {
                return (false, DescribeDataError(ex, "The applicant was not deleted"));
            }
            catch
            {
                var dt = GetTableOrFallback("Applicant");
                var toRemove = dt.Rows.Cast<DataRow>().Where(r => Convert.ToInt32(r["applicant_id"]) == id).ToList();
                foreach (var r in toRemove) dt.Rows.Remove(r);
                return (false, $"Deleted applicant #{id} from local session table.");
            }
        }

        public DataTable GetTableOrFallback(string tableName)
        {
            if (tableName == "Applicant" && _applicantTableCache != null)
                return _applicantTableCache;

            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                using var da = new SqlDataAdapter($"SELECT * FROM {tableName}", conn);
                var dt = new DataTable();
                da.Fill(dt);
                if (tableName == "Applicant") _applicantTableCache = dt;
                return dt;
            }
            catch
            {
                var dt = BuildSeedFallback(tableName);
                if (tableName == "Applicant") _applicantTableCache = dt;
                return dt;
            }
        }

        private static DataTable BuildSeedFallback(string tableName)
        {
            var dt = new DataTable(tableName);
            dt.Columns.AddRange(new[] {
                new DataColumn("applicant_id", typeof(int)),
                new DataColumn("applicant_name"),
                new DataColumn("applicant_age", typeof(int)),
                new DataColumn("applicant_contact_info"),
                new DataColumn("applicant_program"),
                new DataColumn("applicant_gpa", typeof(decimal)),
                new DataColumn("current_school"),
                new DataColumn("family_background")
            });
            string school = "Pamantasan ng Lungsod ng Valenzuela";
            string prog = "BS Information Technology";
            dt.Rows.Add(1, "Christian Patrick Pascual", 19, "09171234501", prog, 1.50m, school, "Both parents are minimum-wage earners");
            dt.Rows.Add(2, "Gabriela Allison Carbonell", 19, "09171234502", prog, 1.75m, school, "Lives with grandparents who provide financial support");
            dt.Rows.Add(3, "Hanie Malicdem", 20, "09171234503", prog, 1.25m, school, "Both parents are minimum-wage earners");
            dt.Rows.Add(4, "Vincent Paul Macachor", 19, "09171234504", prog, 2.00m, school, "Family relies on one working parent");
            dt.Rows.Add(5, "John Darius Costales", 19, "09171234505", prog, 1.50m, school, "Lives with grandparents who provide financial support");
            dt.Rows.Add(6, "Dian Kenneth Santos", 19, "09171234506", prog, 1.75m, school, "Supported by parents with limited income");
            dt.Rows.Add(7, "Rjay Barbero", 19, "09171234507", prog, 1.50m, school, "Supported by parents with limited income");
            dt.Rows.Add(8, "Jyron Pajulas", 19, "09171234508", prog, 1.50m, school, "Both parents are minimum-wage earners");
            dt.Rows.Add(9, "John Darius Costales", 19, "09171234505", prog, 1.50m, school, "Active in student organization");
            dt.Rows.Add(10, "Nathalie Nicole Tubao", 19, "09171234510", prog, 1.50m, school, "Supported by parents with limited income");
            dt.Rows.Add(11, "Karl Salcedo", 19, "09181234511", prog, 1.50m, school, "Household depends on one income source");
            dt.Rows.Add(12, "Joseph Zarie Isaga", 20, "09181234512", prog, 1.75m, school, "Household depends on one income source");
            dt.Rows.Add(13, "Jairus Mercado", 19, "09181234513", prog, 1.25m, school, "Family relies on financial assistance from relatives");
            dt.Rows.Add(14, "Rodel Laguna", 19, "09181234514", prog, 2.00m, school, "Supported by parents with limited income");
            dt.Rows.Add(15, "Brent Rabago", 19, "09181234515", prog, 1.50m, school, "Household depends on one income source");
            dt.Rows.Add(16, "Rainshia Acosta", 19, "09181234516", prog, 1.75m, school, "Student from a low-income household");
            dt.Rows.Add(17, "Xavier Oso", 19, "09181234517", prog, 1.75m, school, "Family relies on financial assistance from relatives");
            dt.Rows.Add(18, "Carl Andy", 19, "09181234518", prog, 2.00m, school, "Supported by parents with limited income");
            dt.Rows.Add(19, "Carl Arconada", 19, "09181234519", prog, 1.50m, school, "Both parents are minimum-wage earners");
            dt.Rows.Add(20, "Kurt Euwan Galban", 19, "09181234520", prog, 1.75m, school, "Family relies on financial assistance from relatives");
            return dt;
        }

        private static string MakeInitials(string name)
        {
            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2) return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
            return name.Length >= 2 ? name[..2].ToUpperInvariant() : "ST";
        }
    }
}
