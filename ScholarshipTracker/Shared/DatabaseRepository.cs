using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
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

    public record ValidatorReportItem(
        int ReportId, int ApplicantId, int? DocumentId, string Applicant, string Validator,
        string Reason, string Details, string EvidenceText, string EvidenceFileName,
        byte[]? EvidenceContent, string Status, string Outcome, string Submitted);

    public record WorkflowActivityItem(
        int ActivityId, long ActorAccountId, string Role, string Actor, string ActivityType,
        string Target, string Status, string Details, DateTime CreatedAt);

    public record ApplicantProfileItem(
        int Id, string Name, int Age, string Contact, string Program, decimal Gpa, string School, string FamilyBg);

    public record DocumentItem(
        int DocumentId, int ApplicantId, string FileName, string DocType, string Applicant,
        string Uploaded, string Status, string SizeLabel, string MetaNote,
        string ContentType = "", bool HasStoredFile = false, int? ApplicationId = null, string Application = "",
        string ChecklistJson = "", string Feedback = "");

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
        private static string? _resolvedConnectionString;

        public DatabaseRepository(string? connectionString = null)
        {
            _connectionString = connectionString ?? ResolveWorkingConnectionString();
        }

        internal string ConnectionString => _connectionString;

        internal static void InvalidateApplicantCache() => _applicantTableCache = null;

        public static void ResetResolvedConnectionString() => _resolvedConnectionString = null;

        public static string SaveServerInstanceToConfig(string serverName)
        {
            string cleanServer = InputSanitizer.SanitizePlainText(serverName, 120);
            if (string.IsNullOrWhiteSpace(cleanServer))
                throw new InvalidOperationException("Enter a valid SQL Server instance name (e.g., localhost\\SQLEXPRESS or localhost).");

            string connStr = $"Server={cleanServer};Database=ScholarshipTrackerDB;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=5;";
            string configPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");

            var configObj = new
            {
                ConnectionStrings = new
                {
                    ScholarshipTrackerDB = connStr,
                    FallbackServers = new[] { cleanServer, "localhost\\SQLEXPRESS", "localhost", "(localdb)\\MSSQLLocalDB" }
                },
                Security = new
                {
                    AllowLocalDevReset = true
                }
            };

            string json = JsonSerializer.Serialize(configObj, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(configPath, json);
            _resolvedConnectionString = connStr;
            return connStr;
        }

        private static string ResolveWorkingConnectionString()
        {
            if (!string.IsNullOrWhiteSpace(_resolvedConnectionString))
                return _resolvedConnectionString;

            var candidates = new List<string>();
            try
            {
                string configPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
                if (File.Exists(configPath))
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(configPath));
                    if (doc.RootElement.TryGetProperty("ConnectionStrings", out var csSection))
                    {
                        if (csSection.TryGetProperty("ScholarshipTrackerDB", out var dbConn))
                        {
                            var val = dbConn.GetString();
                            if (!string.IsNullOrWhiteSpace(val))
                                candidates.Add(EnsureShortTimeout(val));
                        }
                        if (csSection.TryGetProperty("FallbackServers", out var fallbacks) && fallbacks.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var srv in fallbacks.EnumerateArray())
                            {
                                string? s = srv.GetString();
                                if (!string.IsNullOrWhiteSpace(s))
                                    candidates.Add($"Server={s};Database=ScholarshipTrackerDB;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=3;");
                            }
                        }
                    }
                }
            }
            catch { }

            candidates.Add("Server=localhost\\SQLEXPRESS;Database=ScholarshipTrackerDB;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=3;");
            candidates.Add("Server=localhost;Database=ScholarshipTrackerDB;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=3;");
            candidates.Add("Server=(localdb)\\MSSQLLocalDB;Database=ScholarshipTrackerDB;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=3;");

            foreach (string candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (TryConnectOrCreateDatabase(candidate))
                {
                    _resolvedConnectionString = candidate;
                    return candidate;
                }
            }

            string defaultConn = candidates.First();
            _resolvedConnectionString = defaultConn;
            return defaultConn;
        }

        private static string EnsureShortTimeout(string connStr)
        {
            var builder = new SqlConnectionStringBuilder(connStr);
            if (builder.ConnectTimeout > 5)
                builder.ConnectTimeout = 5;
            return builder.ConnectionString;
        }

        private static bool TryConnectOrCreateDatabase(string targetConnStr)
        {
            try
            {
                using var conn = new SqlConnection(targetConnStr);
                conn.Open();
                return true;
            }
            catch (SqlException ex) when (ex.Number == 4060)
            {
                // Database does not exist yet on this reachable SQL Server instance; create ScholarshipTrackerDB automatically
                try
                {
                    var builder = new SqlConnectionStringBuilder(targetConnStr) { InitialCatalog = "master" };
                    using var masterConn = new SqlConnection(builder.ConnectionString);
                    masterConn.Open();
                    using var cmd = new SqlCommand("IF DB_ID(N'ScholarshipTrackerDB') IS NULL CREATE DATABASE [ScholarshipTrackerDB];", masterConn);
                    cmd.ExecuteNonQuery();
                    return true;
                }
                catch
                {
                    return false;
                }
            }
            catch
            {
                return false;
            }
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
                bool legacySchema = HasColumn(conn, "dbo.Scholarship", "title");
                string titleColumn = legacySchema ? "s.title" : "s.scholarship_name";
                string descriptionColumn = legacySchema ? "s.description" : "s.s_description";
                string statusColumn = legacySchema ? "s.status" : "s.scholarship_status";
                string providerColumn = legacySchema ? "s.provider" : "s.sponsor";
                string locationColumn = HasColumn(conn, "dbo.Scholarship", "location") ? "s.location" : "'Philippines'";
                string benefitColumn = HasColumn(conn, "dbo.Scholarship", "benefit") ? "s.benefit" : "''";
                string requirementsColumn = HasColumn(conn, "dbo.Scholarship", "requirements") ? "s.requirements" : "''";
                const string sqlTemplate = @"
                    SELECT s.scholarship_id, {0}, {1}, s.eligibility, {2}, TRY_CONVERT(date, s.deadline), {3}, {4}, {5}, {6},
                           (SELECT COUNT(*) FROM Application a WHERE a.scholarship_id = s.scholarship_id) AS app_count
                    FROM dbo.Scholarship s
                    ORDER BY s.scholarship_id ASC;";
                string sql = string.Format(CultureInfo.InvariantCulture, sqlTemplate, titleColumn, descriptionColumn,
                    requirementsColumn, statusColumn, providerColumn, locationColumn, benefitColumn);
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
                    string location = rdr.IsDBNull(8) ? "Philippines" : rdr.GetString(8);
                    string benefit = rdr.IsDBNull(9) ? desc : rdr.GetString(9);
                    int appCount = rdr.IsDBNull(10) ? 0 : rdr.GetInt32(10);
                    string category = sponsor.Equals("Government", StringComparison.OrdinalIgnoreCase) ? "GOVERNMENT" : "FOUNDATION";

                    list.Add(new ScholarshipItem(
                        id, name, category, status, sponsor, location,
                        benefit, FormatScholarshipEligibility(elig), reqs, deadline, desc, appCount, appCount > 0));
                }
                return list;
            }
            catch
            {
                return _fallbackScholarships.Select(scholarship => scholarship with
                {
                    WhoCanApply = FormatScholarshipEligibility(scholarship.WhoCanApply)
                }).ToList();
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
                cmd.Parameters.AddWithValue("@elig", string.IsNullOrWhiteSpace(item.WhoCanApply) ? "GPA <= 2.00 (lower is better)" : item.WhoCanApply);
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
                cmd.Parameters.AddWithValue("@elig", string.IsNullOrWhiteSpace(updated.WhoCanApply) ? "GPA <= 2.00 (lower is better)" : updated.WhoCanApply);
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
                bool legacySchema = HasColumn(conn, "dbo.Scholarship", "title");
                string nameColumn = legacySchema ? "title" : "scholarship_name";
                string statusColumn = legacySchema ? "status" : "scholarship_status";

                // Keep historical applications/documents intact. Archive by closing
                // the scholarship rather than deleting rows referenced by foreign keys.
                using var cmd = new SqlCommand($@"
                    UPDATE dbo.Scholarship
                    SET [{statusColumn}] = 'Closed'
                    WHERE (@id > 0 AND scholarship_id = @id)
                       OR (@id <= 0 AND [{nameColumn}] = @title);", conn);
                cmd.Parameters.Add("@title", SqlDbType.NVarChar, 200).Value = title ?? string.Empty;
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = scholarshipId;
                int affected = cmd.ExecuteNonQuery();
                if (affected == 0)
                    return (false, "No matching scholarship was found.");
                return (true, $"{title} was closed and archived. Existing applications and documents were preserved.");
            }
            catch (Exception ex) when (IsDataError(ex))
            {
                return (false, DescribeDataError(ex, "The scholarship could not be archived"));
            }
            catch (Exception ex)
            {
                return (false, $"The scholarship could not be archived: {ex.Message.Split('\n')[0]}");
            }
        }

        // APPLICATIONS (SQL dbo.Application JOIN Applicant & Scholarship)
        // ====================================================================
        public List<ApplicationItem> GetApplications()
        {
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                EnsureCoreDomainSchema(conn);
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
                EnsureCoreDomainSchema(conn);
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
                EnsureCoreDomainSchema(conn);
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
                throw new InvalidOperationException($"The authenticated applicant's applications could not be loaded ({ex.Message.Split('\n')[0]}).", ex);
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
                EnsureCoreDomainSchema(conn);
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

        private static void EnsureCoreDomainSchema(SqlConnection connection, SqlTransaction? transaction = null)
        {
            using var command = new SqlCommand(@"
                IF OBJECT_ID(N'dbo.Applicant', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.Applicant (
                        applicant_id            int NOT NULL IDENTITY(1, 1) PRIMARY KEY,
                        applicant_name          varchar(100),
                        applicant_age           int,
                        applicant_contact_info  varchar(150),
                        applicant_email         varchar(254),
                        applicant_program       varchar(200),
                        applicant_gpa           decimal(3, 2),
                        current_school          varchar(250),
                        family_background       varchar(500)
                    );
                END;

                IF OBJECT_ID(N'dbo.Scholarship', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.Scholarship (
                        scholarship_id      int NOT NULL IDENTITY(1, 1) PRIMARY KEY,
                        scholarship_name    varchar(200) NOT NULL,
                        sponsor             varchar(200) NOT NULL,
                        category            varchar(100) NULL,
                        amount              decimal(12, 2) NULL,
                        eligibility         varchar(500) NULL,
                        deadline            date NULL,
                        description         varchar(1000) NULL
                    );
                END;

                IF OBJECT_ID(N'dbo.Application', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.Application (
                        application_id      int NOT NULL IDENTITY(1, 1) PRIMARY KEY,
                        application_code    varchar(64) NULL,
                        applicant_id        int NOT NULL,
                        scholarship_id      int NOT NULL,
                        submission_date     date NOT NULL CONSTRAINT DF_Application_SubmissionDate DEFAULT (CAST(GETDATE() AS date)),
                        application_status  varchar(50) NOT NULL CONSTRAINT DF_Application_Status DEFAULT ('Pending'),
                        remarks             varchar(500) NULL,
                        CONSTRAINT FK_Application_Applicant FOREIGN KEY (applicant_id) REFERENCES dbo.Applicant(applicant_id),
                        CONSTRAINT FK_Application_Scholarship FOREIGN KEY (scholarship_id) REFERENCES dbo.Scholarship(scholarship_id)
                    );
                END;
                IF COL_LENGTH(N'dbo.Application', N'application_code') IS NULL
                    ALTER TABLE dbo.Application ADD application_code varchar(64) NULL;
                IF EXISTS (
                    SELECT 1 FROM sys.columns c
                    INNER JOIN sys.types t ON t.user_type_id = c.user_type_id
                    WHERE c.object_id = OBJECT_ID(N'dbo.Application')
                      AND c.name = N'application_code'
                      AND t.name IN (N'varchar', N'char')
                      AND c.max_length < 64
                )
                    EXEC(N'ALTER TABLE dbo.Application ALTER COLUMN application_code varchar(64) NULL;');
                IF EXISTS (
                    SELECT 1 FROM sys.columns c
                    INNER JOIN sys.types t ON t.user_type_id = c.user_type_id
                    WHERE c.object_id = OBJECT_ID(N'dbo.Application')
                      AND c.name = N'application_code'
                      AND t.name IN (N'nvarchar', N'nchar')
                      AND c.max_length < 128
                )
                    EXEC(N'ALTER TABLE dbo.Application ALTER COLUMN application_code nvarchar(64) NULL;');
                IF COL_LENGTH(N'dbo.Application', N'submission_date') IS NULL
                    ALTER TABLE dbo.Application ADD submission_date date NULL CONSTRAINT DF_Application_SubmissionDate2 DEFAULT (CAST(GETDATE() AS date));
                IF COL_LENGTH(N'dbo.Application', N'application_status') IS NULL
                    ALTER TABLE dbo.Application ADD application_status varchar(50) NULL CONSTRAINT DF_Application_Status2 DEFAULT ('Pending');
                IF COL_LENGTH(N'dbo.Application', N'remarks') IS NULL
                    ALTER TABLE dbo.Application ADD remarks varchar(500) NULL;
                IF COL_LENGTH(N'dbo.Applicant', N'applicant_email') IS NULL
                    ALTER TABLE dbo.Applicant ADD applicant_email varchar(254) NULL;
                IF COL_LENGTH(N'dbo.Scholarship', N'category') IS NULL
                    ALTER TABLE dbo.Scholarship ADD category varchar(100) NULL;
                IF COL_LENGTH(N'dbo.Scholarship', N'amount') IS NULL
                    ALTER TABLE dbo.Scholarship ADD amount decimal(12, 2) NULL;
                IF COL_LENGTH(N'dbo.Scholarship', N'description') IS NULL
                    ALTER TABLE dbo.Scholarship ADD description varchar(1000) NULL;
                IF COL_LENGTH(N'dbo.Scholarship', N'scholarship_status') IS NULL
                    ALTER TABLE dbo.Scholarship ADD scholarship_status varchar(20) NULL;
                IF COL_LENGTH(N'dbo.Scholarship', N'requirements') IS NULL
                    ALTER TABLE dbo.Scholarship ADD requirements varchar(1000) NULL;", connection, transaction);
            command.ExecuteNonQuery();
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

        private static bool HasColumn(SqlConnection connection, string tableName, string columnName, SqlTransaction? transaction = null)
        {
            using var command = new SqlCommand("SELECT CASE WHEN COL_LENGTH(@tableName, @columnName) IS NULL THEN 0 ELSE 1 END;", connection, transaction);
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

        public static bool IsApplicantGpaEligible(decimal? applicantGpa, string scholarshipEligibility, out string message)
        {
            if (!applicantGpa.HasValue || applicantGpa.Value < 1.00m || applicantGpa.Value > 5.00m)
            {
                message = "Your GPA is missing or invalid. Update your Applicant profile with a GPA from 1.00 to 5.00 before applying.";
                return false;
            }

            if (!TryGetMinimumRequiredGpa(scholarshipEligibility, out decimal minimumGpa, out bool hasGpaRequirement) || !hasGpaRequirement)
            {
                message = "This scholarship's GPA requirement is missing or invalid, so eligibility cannot be confirmed. Please contact the scholarship administrator.";
                return false;
            }

            if (hasGpaRequirement && applicantGpa.Value > minimumGpa)
            {
                message = $"Your GPA ({applicantGpa.Value:F2}) is numerically higher than the required grade of {minimumGpa:F2}. On the Philippine college scale, lower numbers are better.";
                return false;
            }

            message = string.Empty;
            return true;
        }

        public static string FormatScholarshipEligibility(string eligibility)
        {
            if (string.IsNullOrWhiteSpace(eligibility))
                return eligibility;

            Match gpaMatch = Regex.Match(eligibility, @"\b(?:GPA|GWA)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!gpaMatch.Success || eligibility.Contains("(lower is better)", StringComparison.OrdinalIgnoreCase))
                return eligibility;

            int clauseEnd = eligibility.IndexOfAny(new[] { ',', ';', '\r', '\n' }, gpaMatch.Index);
            if (clauseEnd < 0)
                clauseEnd = eligibility.Length;
            string clause = eligibility[gpaMatch.Index..clauseEnd];
            if (!TryGetMinimumRequiredGpa(clause, out decimal requiredGrade, out bool hasRequirement) || !hasRequirement)
                return eligibility;

            var values = Regex.Matches(clause, @"(?<![\w.])\d+(?:\.\d+)?(?![\w.])").Cast<Match>()
                .Where(match => decimal.TryParse(match.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value) && value >= 1.00m && value <= 5.00m)
                .ToArray();
            if (values.Length == 0)
                return eligibility;

            string trailingText = clause[(values[^1].Index + values[^1].Length)..].TrimStart(' ', '+', '/', '>', '<', '=');
            string suffix = trailingText.Length == 0 ? string.Empty : $" {trailingText}";
            return eligibility[..gpaMatch.Index] + $"GPA <= {requiredGrade:F2} (lower is better)" + suffix + eligibility[clauseEnd..];
        }

        private static bool TryGetMinimumRequiredGpa(string eligibility, out decimal minimumGpa, out bool hasGpaRequirement)
        {
            minimumGpa = 0m;
            hasGpaRequirement = false;
            if (string.IsNullOrWhiteSpace(eligibility))
                return true;

            Match gpaMatch = Regex.Match(eligibility, @"\b(?:GPA|GWA)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!gpaMatch.Success)
                return true;

            hasGpaRequirement = true;
            string requirementClause = Regex.Split(eligibility[gpaMatch.Index..], @"[,;\r\n]")[0];
            var compatibleValues = Regex.Matches(requirementClause, @"(?<![\w.])\d+(?:\.\d+)?(?![\w.])")
                .Cast<Match>()
                .Select(match => decimal.TryParse(match.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value)
                    ? (Valid: value >= 1.00m && value <= 5.00m, Value: value)
                    : (Valid: false, Value: 0m))
                .Where(candidate => candidate.Valid)
                .Select(candidate => candidate.Value)
                .Distinct()
                .ToArray();

            if (compatibleValues.Length != 1)
                return false;

            minimumGpa = compatibleValues[0];
            return true;
        }

        public (bool SavedToSql, string Message) SubmitApplication(long authenticatedAccountId, int scholarshipId, string applicantName, string scholarshipTitle)
        {
            if (authenticatedAccountId <= 0 || scholarshipId <= 0)
                throw new InvalidOperationException("A valid authenticated Applicant account and scholarship are required to submit an application.");

            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                EnsureWorkflowSchema(conn);
                EnsureCoreDomainSchema(conn);
                EnsureNotificationSchema(conn);
                using var transaction = conn.BeginTransaction();
                decimal? applicantGpa;
                string eligibility;
                using (var eligibilityCommand = new SqlCommand(@"
                    SELECT applicant.applicant_gpa, scholarship.eligibility
                    FROM dbo.AuthAccount AS account WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN dbo.Applicant AS applicant WITH (UPDLOCK, HOLDLOCK) ON applicant.applicant_id = account.applicant_id
                    INNER JOIN dbo.Scholarship AS scholarship WITH (UPDLOCK, HOLDLOCK) ON scholarship.scholarship_id = @scholarshipId
                    WHERE account.account_id = @accountId AND account.role = 'Applicant' AND account.is_active = 1;", conn, transaction))
                {
                    eligibilityCommand.Parameters.Add("@accountId", System.Data.SqlDbType.BigInt).Value = authenticatedAccountId;
                    eligibilityCommand.Parameters.Add("@scholarshipId", System.Data.SqlDbType.Int).Value = scholarshipId;
                    using var reader = eligibilityCommand.ExecuteReader();
                    if (!reader.Read())
                        throw new InvalidOperationException("The Applicant account or selected scholarship is unavailable.");
                    applicantGpa = reader.IsDBNull(0) ? null : reader.GetDecimal(0);
                    eligibility = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                }

                if (!IsApplicantGpaEligible(applicantGpa, eligibility, out string eligibilityMessage))
                    throw new InvalidOperationException(eligibilityMessage);

                using (var dupCmd = new SqlCommand(@"
                    SELECT COUNT(1)
                    FROM dbo.Application AS app
                    INNER JOIN dbo.AuthAccount AS account ON account.applicant_id = app.applicant_id
                    WHERE account.account_id = @accountId AND app.scholarship_id = @scholarshipId;", conn, transaction))
                {
                    dupCmd.Parameters.Add("@accountId", SqlDbType.BigInt).Value = authenticatedAccountId;
                    dupCmd.Parameters.Add("@scholarshipId", SqlDbType.Int).Value = scholarshipId;
                    if (Convert.ToInt32(dupCmd.ExecuteScalar()) > 0)
                        throw new InvalidOperationException("You have already submitted an application for this scholarship.");
                }

                bool legacyApplicationSchema = HasColumn(conn, "dbo.Application", "submitted_date", transaction);
                string submittedColumn = legacyApplicationSchema ? "submitted_date" : "submission_date";
                string statusColumn = legacyApplicationSchema ? "status" : "application_status";
                var insertColumns = new List<string> { "applicant_id", "scholarship_id", submittedColumn, statusColumn };
                var selectValues = new List<string> { "account.applicant_id", "@scholarshipId", legacyApplicationSchema ? "CONVERT(varchar(10), GETDATE(), 23)" : "CAST(GETDATE() AS date)", "'Pending'" };
                string applicationCode = $"APP-{DateTime.Now.Year}-{Guid.NewGuid():N}";
                if (HasColumn(conn, "dbo.Application", "application_code", transaction))
                {
                    insertColumns.Insert(0, "application_code");
                    selectValues.Insert(0, "@applicationCode");
                }
                bool hasRemarks = HasColumn(conn, "dbo.Application", "remarks", transaction);
                if (hasRemarks)
                {
                    insertColumns.Add("remarks");
                    selectValues.Add("@remarks");
                }

                string sql = $@"
                    INSERT INTO dbo.Application ({string.Join(", ", insertColumns)})
                    OUTPUT INSERTED.application_id, INSERTED.applicant_id
                    SELECT {string.Join(", ", selectValues)}
                    FROM dbo.AuthAccount AS account
                    WHERE account.account_id = @accountId AND account.role = 'Applicant' AND account.is_active = 1;";
                using var cmd = new SqlCommand(sql, conn, transaction);
                cmd.Parameters.AddWithValue("@accountId", authenticatedAccountId);
                cmd.Parameters.AddWithValue("@scholarshipId", scholarshipId);
                if (insertColumns.Contains("application_code"))
                    cmd.Parameters.AddWithValue("@applicationCode", applicationCode);
                if (hasRemarks)
                    cmd.Parameters.AddWithValue("@remarks", "Submitted via Applicant Portal.");
                int applicationId;
                int applicantId;
                using (var result = cmd.ExecuteReader())
                {
                    if (!result.Read())
                        throw new InvalidOperationException("The authenticated applicant account is invalid or inactive.");
                    applicationId = result.GetInt32(0);
                    applicantId = result.GetInt32(1);
                }
                RecordWorkflowActivity(conn, transaction, authenticatedAccountId, PortalRole.Applicant,
                    "Application submitted", applicationId, scholarshipTitle, "Pending", "Applicant submitted an application for review.");
                using (var notification = new SqlCommand(@"
                    INSERT INTO dbo.Notifications
                        (applicant_id, target_account_id, target_role, notif_title, notif_message, notif_category, notif_date, notif_created_at, notif_status)
                    SELECT NULL, account.account_id, 'Validator', N'Application submitted for review', @message,
                           N'Application review', CAST(GETDATE() AS date), SYSUTCDATETIME(), 'Unread'
                    FROM dbo.AuthAccount AS account
                    INNER JOIN dbo.Validator AS validator ON validator.validator_id = account.staff_id AND validator.is_active = 1
                    WHERE account.role = 'Validator' AND account.is_active = 1;", conn, transaction))
                {
                    notification.Parameters.Add("@message", SqlDbType.NVarChar, -1).Value = $"{applicantName} submitted an application for {scholarshipTitle}.";
                    notification.ExecuteNonQuery();
                }
                transaction.Commit();

                return (true, $"Application for {scholarshipTitle} saved to SQL Server (dbo.Application).");
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException($"The application could not be submitted to the database: {ex.Message.Split('\n')[0]}", ex);
            }
        }

        public void UpdateApplicationStatus(long moderatorAccountId, string code, string newStatus, string notes)
        {
            if (moderatorAccountId <= 0 || string.IsNullOrWhiteSpace(code))
                throw new InvalidOperationException("A signed-in Moderator and a valid application are required.");
            if (newStatus is not ("Approved" or "Rejected" or "Pending" or "Under Review"))
                throw new InvalidOperationException("Choose a supported application status.");
            string cleanNotes = InputSanitizer.SanitizePlainText(notes, 1000);
            string codeSuffix = code.Split('-').LastOrDefault() ?? string.Empty;
            bool hasNumericApplicationId = int.TryParse(codeSuffix, NumberStyles.None, CultureInfo.InvariantCulture, out int appId) && appId > 0;

            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                EnsureCoreDomainSchema(conn);
                EnsureNotificationSchema(conn);
                EnsureWorkflowSchema(conn);
                bool legacyApplicationSchema = HasColumn(conn, "dbo.Application", "submitted_date");
                bool hasApplicationCode = HasColumn(conn, "dbo.Application", "application_code");
                bool legacyScholarshipSchema = HasColumn(conn, "dbo.Scholarship", "title");
                string scholarshipTitleColumn = legacyScholarshipSchema ? "s.title" : "s.scholarship_name";
                if (!hasApplicationCode && !hasNumericApplicationId)
                    throw new InvalidOperationException("The selected application code is invalid for this database schema.");
                string applicationPredicate = hasApplicationCode
                    ? "(a.application_code = @code OR (@id > 0 AND a.application_id = @id))"
                    : "a.application_id = @id";
                string statusColumn = legacyApplicationSchema ? "status" : "application_status";
                bool hasRemarks = HasColumn(conn, "dbo.Application", "remarks");
                using var transaction = conn.BeginTransaction();
                string scholarshipTitle;
                int applicantId;
                string previousStatus;
                using (var read = new SqlCommand($@"
                    SELECT a.application_id, a.applicant_id, ISNULL({scholarshipTitleColumn}, 'Scholarship'), ISNULL(a.{statusColumn}, 'Pending')
                    FROM dbo.Application AS a WITH (UPDLOCK, HOLDLOCK)
                    LEFT JOIN dbo.Scholarship AS s ON s.scholarship_id = a.scholarship_id
                    WHERE {applicationPredicate}
                      AND EXISTS (SELECT 1 FROM dbo.AuthAccount AS account
                        INNER JOIN dbo.Moderator AS staff ON staff.moderator_id = account.staff_id AND staff.is_active = 1
                        WHERE account.account_id = @accountId AND account.role = 'Moderator' AND account.is_active = 1);", conn, transaction))
                {
                    read.Parameters.Add("@id", SqlDbType.Int).Value = hasNumericApplicationId ? appId : 0;
                    if (hasApplicationCode)
                        read.Parameters.Add("@code", SqlDbType.VarChar, 100).Value = code;
                    read.Parameters.Add("@accountId", SqlDbType.BigInt).Value = moderatorAccountId;
                    using var reader = read.ExecuteReader();
                    if (!reader.Read())
                        throw new InvalidOperationException("The application was not found or your Moderator account is unauthorized.");
                    appId = reader.GetInt32(0);
                    applicantId = reader.GetInt32(1);
                    scholarshipTitle = reader.GetString(2);
                    previousStatus = reader.GetString(3);
                }

                string updateSql = hasRemarks
                    ? $"UPDATE dbo.Application SET {statusColumn} = @status, remarks = @notes WHERE application_id = @id;"
                    : $"UPDATE dbo.Application SET {statusColumn} = @status WHERE application_id = @id;";
                using (var update = new SqlCommand(updateSql, conn, transaction))
                {
                    update.Parameters.Add("@status", SqlDbType.VarChar, 50).Value = newStatus;
                    update.Parameters.Add("@id", SqlDbType.Int).Value = appId;
                    if (hasRemarks)
                        update.Parameters.Add("@notes", SqlDbType.NVarChar, 500).Value = cleanNotes.Length > 500 ? cleanNotes[..500] : cleanNotes;
                    if (update.ExecuteNonQuery() != 1)
                        throw new InvalidOperationException("The application status could not be updated.");
                }

                bool statusChanged = !previousStatus.Equals(newStatus, StringComparison.OrdinalIgnoreCase);
                bool hasMessage = !string.IsNullOrWhiteSpace(cleanNotes);
                if (statusChanged || hasMessage)
                {
                    string notifTitle = statusChanged ? "Application status updated" : "Message from Moderator";
                    string notifBody = statusChanged
                        ? $"Your application {code} for {scholarshipTitle} is now {newStatus}." +
                          (hasMessage ? $" Moderator remarks: {cleanNotes}" : string.Empty)
                        : $"Moderator update on your application {code} ({scholarshipTitle}, status: {newStatus}): {cleanNotes}";

                    using var notify = new SqlCommand(@"
                        INSERT INTO dbo.Notifications
                            (applicant_id, target_account_id, target_role, notif_title, notif_message, notif_category, notif_date, notif_created_at, notif_status)
                        SELECT applicant.applicant_id, account.account_id, 'Applicant', @title, @message,
                               'Application status', CAST(GETDATE() AS date), SYSUTCDATETIME(), 'Unread'
                        FROM dbo.AuthAccount AS account
                        INNER JOIN dbo.Applicant AS applicant ON applicant.applicant_id = account.applicant_id
                        WHERE account.role = 'Applicant' AND account.is_active = 1 AND applicant.applicant_id = @applicantId;", conn, transaction);
                    notify.Parameters.Add("@title", SqlDbType.NVarChar, 200).Value = notifTitle;
                    notify.Parameters.Add("@message", SqlDbType.NVarChar, -1).Value = notifBody;
                    notify.Parameters.Add("@applicantId", SqlDbType.Int).Value = applicantId;
                    if (notify.ExecuteNonQuery() == 0)
                        throw new InvalidOperationException("No active Applicant account was found for this application; the status change was not saved.");
                }

                RecordWorkflowActivity(conn, transaction, moderatorAccountId, PortalRole.Moderator,
                    statusChanged ? "Application status changed" : "Moderator note sent", appId, code, newStatus,
                    $"Previous status: {previousStatus}. Remarks: {cleanNotes}");
                transaction.Commit();
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException($"The application status and Applicant notification could not be saved ({ex.Message.Split('\n')[0]}).", ex);
            }
        }

        public ApplicantProfileItem GetApplicantProfileForStaff(long staffAccountId, PortalRole role, int applicantId)
        {
            if (staffAccountId <= 0 || applicantId <= 0 || role is not (PortalRole.Validator or PortalRole.Moderator or PortalRole.Admin))
                throw new InvalidOperationException("An authorized staff account and valid Applicant are required.");
            string staffTable = role switch
            {
                PortalRole.Validator => "Validator",
                PortalRole.Moderator => "Moderator",
                PortalRole.Admin => "Admin",
                _ => throw new InvalidOperationException("This role cannot view Applicant records.")
            };
            string staffIdColumn = role switch
            {
                PortalRole.Validator => "validator_id",
                PortalRole.Moderator => "moderator_id",
                _ => "admin_id"
            };
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                using var cmd = new SqlCommand($@"
                    SELECT applicant.applicant_id, applicant.applicant_name, applicant.applicant_age,
                           applicant.applicant_contact_info, applicant.applicant_program, applicant.applicant_gpa,
                           applicant.current_school, applicant.family_background
                    FROM dbo.Applicant AS applicant
                    WHERE applicant.applicant_id = @applicantId
                      AND EXISTS (SELECT 1 FROM dbo.AuthAccount AS account
                        INNER JOIN dbo.{staffTable} AS staff ON staff.{staffIdColumn} = account.staff_id AND staff.is_active = 1
                        WHERE account.account_id = @accountId AND account.role = @role AND account.is_active = 1);", conn);
                cmd.Parameters.Add("@applicantId", SqlDbType.Int).Value = applicantId;
                cmd.Parameters.Add("@accountId", SqlDbType.BigInt).Value = staffAccountId;
                cmd.Parameters.Add("@role", SqlDbType.VarChar, 20).Value = role.ToString();
                using var reader = cmd.ExecuteReader();
                if (!reader.Read())
                    throw new InvalidOperationException("The Applicant record could not be found or your staff account is unauthorized.");
                return new ApplicantProfileItem(reader.GetInt32(0), reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                    reader.IsDBNull(2) ? 0 : reader.GetInt32(2), reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                    reader.IsDBNull(4) ? string.Empty : reader.GetString(4), reader.IsDBNull(5) ? 0m : reader.GetDecimal(5),
                    reader.IsDBNull(6) ? string.Empty : reader.GetString(6), reader.IsDBNull(7) ? string.Empty : reader.GetString(7));
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("Applicant information could not be loaded from the database.", ex);
            }
        }

        public int SubmitValidatorReport(long validatorAccountId, int applicantId, int? documentId,
            string reason, string details, string evidenceText, string evidenceFileName, byte[]? evidenceContent)
        {
            if (validatorAccountId <= 0 || applicantId <= 0 || string.IsNullOrWhiteSpace(reason) || string.IsNullOrWhiteSpace(details))
                throw new InvalidOperationException("Select an Applicant and provide a report reason and detailed explanation.");
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                EnsureNotificationSchema(conn);
                EnsureWorkflowSchema(conn);
                using var transaction = conn.BeginTransaction();
                using (var authorize = new SqlCommand(@"
                    SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.AuthAccount AS account
                        INNER JOIN dbo.Validator AS staff ON staff.validator_id = account.staff_id AND staff.is_active = 1
                        WHERE account.account_id = @accountId AND account.role = 'Validator' AND account.is_active = 1)
                      AND EXISTS (SELECT 1 FROM dbo.Applicant WHERE applicant_id = @applicantId)
                      AND (@documentId IS NULL OR EXISTS (SELECT 1 FROM dbo.Document WHERE document_id = @documentId))
                    THEN 1 ELSE 0 END;", conn, transaction))
                {
                    authorize.Parameters.Add("@accountId", SqlDbType.BigInt).Value = validatorAccountId;
                    authorize.Parameters.Add("@applicantId", SqlDbType.Int).Value = applicantId;
                    authorize.Parameters.Add("@documentId", SqlDbType.Int).Value = (object?)documentId ?? DBNull.Value;
                    if (Convert.ToInt32(authorize.ExecuteScalar()) != 1)
                        throw new InvalidOperationException("The Applicant or document was not found, or your Validator account is unauthorized.");
                }

                int reportId;
                using (var insert = new SqlCommand(@"
                    INSERT INTO dbo.ValidatorReport
                        (applicant_id, document_id, validator_account_id, reason, details, evidence_text, evidence_file_name, evidence_content, report_status, outcome, created_at, updated_at)
                    VALUES (@applicantId, @documentId, @validatorId, @reason, @details, @evidenceText, @fileName, @content, 'Submitted', N'', SYSUTCDATETIME(), SYSUTCDATETIME());
                    SELECT CONVERT(int, SCOPE_IDENTITY());", conn, transaction))
                {
                    insert.Parameters.Add("@applicantId", SqlDbType.Int).Value = applicantId;
                    insert.Parameters.Add("@documentId", SqlDbType.Int).Value = (object?)documentId ?? DBNull.Value;
                    insert.Parameters.Add("@validatorId", SqlDbType.BigInt).Value = validatorAccountId;
                    insert.Parameters.Add("@reason", SqlDbType.NVarChar, 200).Value = reason.Trim();
                    insert.Parameters.Add("@details", SqlDbType.NVarChar, -1).Value = details.Trim();
                    insert.Parameters.Add("@evidenceText", SqlDbType.NVarChar, -1).Value = evidenceText.Trim();
                    insert.Parameters.Add("@fileName", SqlDbType.NVarChar, 255).Value = string.IsNullOrWhiteSpace(evidenceFileName) ? DBNull.Value : evidenceFileName;
                    insert.Parameters.Add("@content", SqlDbType.VarBinary, -1).Value = (object?)evidenceContent ?? DBNull.Value;
                    reportId = Convert.ToInt32(insert.ExecuteScalar());
                }

                const string reportNotice = "A Validator submitted a suspected-integrity report. This is an allegation requiring review, not a finding.";
                foreach (string targetRole in new[] { "Admin", "Moderator" })
                {
                    using var notify = new SqlCommand(@"
                        INSERT INTO dbo.Notifications
                            (applicant_id, target_account_id, target_role, notif_title, notif_message, notif_category, notif_date, notif_created_at, notif_status)
                        SELECT NULL, account.account_id, @role, N'Validator report submitted', @message, 'Validator report',
                               CAST(GETDATE() AS date), SYSUTCDATETIME(), 'Unread'
                        FROM dbo.AuthAccount AS account
                        WHERE account.role = @role AND account.is_active = 1
                          AND ((@role = 'Admin' AND EXISTS (SELECT 1 FROM dbo.Admin staff WHERE staff.admin_id = account.staff_id AND staff.is_active = 1))
                            OR (@role = 'Moderator' AND EXISTS (SELECT 1 FROM dbo.Moderator staff WHERE staff.moderator_id = account.staff_id AND staff.is_active = 1)));", conn, transaction);
                    notify.Parameters.Add("@role", SqlDbType.VarChar, 20).Value = targetRole;
                    notify.Parameters.Add("@message", SqlDbType.NVarChar, -1).Value = $"Validator report #{reportId} concerns Applicant #{applicantId}. {reportNotice}";
                    notify.ExecuteNonQuery();
                }
                RecordWorkflowActivity(conn, transaction, validatorAccountId, PortalRole.Validator,
                    "Validator report submitted", reportId, $"Applicant #{applicantId}", "Submitted", reason.Trim());
                transaction.Commit();
                return reportId;
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("The Validator report and Admin notification could not be saved.", ex);
            }
        }

        public List<ValidatorReportItem> GetValidatorReports(long adminAccountId)
        {
            if (adminAccountId <= 0)
                throw new InvalidOperationException("A signed-in Admin account is required to review reports.");
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                EnsureWorkflowSchema(conn);
                using var cmd = new SqlCommand(@"
                    SELECT report.report_id, report.applicant_id, report.document_id, ISNULL(applicant.applicant_name, ''),
                           ISNULL(reporter.display_name, 'Unknown Validator'), report.reason, report.details, report.evidence_text,
                           report.evidence_file_name, report.evidence_content, report.report_status, report.outcome, report.created_at
                    FROM dbo.ValidatorReport AS report
                    INNER JOIN dbo.Applicant AS applicant ON applicant.applicant_id = report.applicant_id
                    LEFT JOIN dbo.AuthAccount AS reporter ON reporter.account_id = report.validator_account_id AND reporter.role = 'Validator'
                    WHERE EXISTS (SELECT 1 FROM dbo.AuthAccount AS account
                        INNER JOIN dbo.Admin AS staff ON staff.admin_id = account.staff_id AND staff.is_active = 1
                        WHERE account.account_id = @accountId AND account.role = 'Admin' AND account.is_active = 1)
                    ORDER BY report.created_at DESC, report.report_id DESC;", conn);
                cmd.Parameters.Add("@accountId", SqlDbType.BigInt).Value = adminAccountId;
                using var reader = cmd.ExecuteReader();
                var reports = new List<ValidatorReportItem>();
                while (reader.Read())
                    reports.Add(new ValidatorReportItem(reader.GetInt32(0), reader.GetInt32(1), reader.IsDBNull(2) ? null : reader.GetInt32(2),
                        reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetString(6), reader.GetString(7),
                        reader.IsDBNull(8) ? string.Empty : reader.GetString(8), reader.IsDBNull(9) ? null : (byte[])reader[9],
                        reader.GetString(10), reader.GetString(11), reader.GetDateTime(12).ToLocalTime().ToString("yyyy-MM-dd HH:mm")));
                return reports;
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("Validator reports could not be loaded for investigation.", ex);
            }
        }

        public void UpdateValidatorReport(long adminAccountId, int reportId, string status, string outcome, bool notifyApplicant)
        {
            if (adminAccountId <= 0 || reportId <= 0 || status is not ("Submitted" or "Under Investigation" or "Resolved" or "Dismissed"))
                throw new InvalidOperationException("Choose a valid report and investigation status.");
            if (notifyApplicant && status == "Under Investigation" && string.IsNullOrWhiteSpace(outcome))
                throw new InvalidOperationException("Provide the reason and relevant details before notifying the Applicant.");
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                EnsureNotificationSchema(conn);
                EnsureWorkflowSchema(conn);
                using var transaction = conn.BeginTransaction();
                int applicantId;
                string oldStatus;
                using (var read = new SqlCommand(@"
                    SELECT report.applicant_id, report.report_status FROM dbo.ValidatorReport AS report WITH (UPDLOCK, HOLDLOCK)
                    WHERE report.report_id = @reportId AND EXISTS (SELECT 1 FROM dbo.AuthAccount AS account
                        INNER JOIN dbo.Admin AS staff ON staff.admin_id = account.staff_id AND staff.is_active = 1
                        WHERE account.account_id = @accountId AND account.role = 'Admin' AND account.is_active = 1);", conn, transaction))
                {
                    read.Parameters.Add("@reportId", SqlDbType.Int).Value = reportId;
                    read.Parameters.Add("@accountId", SqlDbType.BigInt).Value = adminAccountId;
                    using var reader = read.ExecuteReader();
                    if (!reader.Read())
                        throw new InvalidOperationException("The report was not found or your Admin account is unauthorized.");
                    applicantId = reader.GetInt32(0);
                    oldStatus = reader.GetString(1);
                }
                using (var update = new SqlCommand(@"UPDATE dbo.ValidatorReport SET report_status = @status, outcome = @outcome,
                    updated_at = SYSUTCDATETIME() WHERE report_id = @reportId;", conn, transaction))
                {
                    update.Parameters.Add("@status", SqlDbType.VarChar, 40).Value = status;
                    update.Parameters.Add("@outcome", SqlDbType.NVarChar, -1).Value = outcome.Trim();
                    update.Parameters.Add("@reportId", SqlDbType.Int).Value = reportId;
                    update.ExecuteNonQuery();
                }
                if (notifyApplicant && status == "Under Investigation" && oldStatus != "Under Investigation")
                {
                    using var notify = new SqlCommand(@"
                        INSERT INTO dbo.Notifications
                            (applicant_id, target_account_id, target_role, notif_title, notif_message, notif_category, notif_date, notif_created_at, notif_status)
                        SELECT applicant.applicant_id, account.account_id, 'Applicant', N'Your account is under investigation', @message,
                               'Investigation notice', CAST(GETDATE() AS date), SYSUTCDATETIME(), 'Unread'
                        FROM dbo.AuthAccount AS account
                        INNER JOIN dbo.Applicant AS applicant ON applicant.applicant_id = account.applicant_id
                        WHERE account.role = 'Applicant' AND account.is_active = 1 AND applicant.applicant_id = @applicantId;", conn, transaction);
                    notify.Parameters.Add("@message", SqlDbType.NVarChar, -1).Value =
                        $"An Admin is reviewing a concern regarding your account. Reason: {outcome.Trim()}. No finding has been made. Contact the Admin team if you need to provide information.";
                    notify.Parameters.Add("@applicantId", SqlDbType.Int).Value = applicantId;
                    if (notify.ExecuteNonQuery() == 0)
                        throw new InvalidOperationException("No active Applicant account was found; the investigation notice could not be delivered.");
                }
                RecordWorkflowActivity(conn, transaction, adminAccountId, PortalRole.Admin,
                    "Validator report investigated", reportId, $"Applicant #{applicantId}", status, outcome.Trim());
                transaction.Commit();
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("The report investigation and notification could not be saved.", ex);
            }
        }

        public void SetApplicantAccountActive(long adminAccountId, int applicantId, bool isActive, string reason)
        {
            if (adminAccountId <= 0 || applicantId <= 0 || string.IsNullOrWhiteSpace(reason))
                throw new InvalidOperationException("An Admin decision and reason are required to change account access.");
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                EnsureWorkflowSchema(conn);
                bool hasApplicantActive = HasColumn(conn, "dbo.Applicant", "is_active");
                using var transaction = conn.BeginTransaction();
                using (var authorize = new SqlCommand(@"
                    SELECT COUNT(*) FROM dbo.AuthAccount AS account
                    INNER JOIN dbo.Admin AS staff ON staff.admin_id = account.staff_id AND staff.is_active = 1
                    WHERE account.account_id = @adminAccountId AND account.role = 'Admin' AND account.is_active = 1
                      AND EXISTS (SELECT 1 FROM dbo.AuthAccount AS applicantAccount
                        WHERE applicantAccount.role = 'Applicant' AND applicantAccount.applicant_id = @applicantId);", conn, transaction))
                {
                    authorize.Parameters.Add("@adminAccountId", SqlDbType.BigInt).Value = adminAccountId;
                    authorize.Parameters.Add("@applicantId", SqlDbType.Int).Value = applicantId;
                    if (Convert.ToInt32(authorize.ExecuteScalar()) != 1)
                        throw new InvalidOperationException("The Applicant account was not found or your Admin account is unauthorized.");
                }
                using (var update = new SqlCommand($@"
                    UPDATE dbo.AuthAccount SET is_active = @active WHERE role = 'Applicant' AND applicant_id = @applicantId;
                    {(hasApplicantActive ? "UPDATE dbo.Applicant SET is_active = @active WHERE applicant_id = @applicantId;" : string.Empty)}", conn, transaction))
                {
                    update.Parameters.Add("@active", SqlDbType.Bit).Value = isActive;
                    update.Parameters.Add("@applicantId", SqlDbType.Int).Value = applicantId;
                    if (update.ExecuteNonQuery() == 0)
                        throw new InvalidOperationException("No Applicant account status was changed.");
                }
                RecordWorkflowActivity(conn, transaction, adminAccountId, PortalRole.Admin,
                    isActive ? "Applicant account reactivated" : "Applicant account suspended", applicantId,
                    $"Applicant #{applicantId}", isActive ? "Active" : "Suspended", reason.Trim());
                transaction.Commit();
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("The Admin account decision could not be saved.", ex);
            }
        }

        public int SendAdminBroadcastNotifications(long adminAccountId, IReadOnlyCollection<PortalRole> roles, string title, string message)
        {
            string cleanTitle = InputSanitizer.SanitizePlainText(title, 200);
            string cleanMessage = InputSanitizer.SanitizePlainText(message, 4000);
            if (adminAccountId <= 0 || roles.Count == 0 || string.IsNullOrWhiteSpace(cleanTitle) || string.IsNullOrWhiteSpace(cleanMessage))
                throw new InvalidOperationException("Select at least one recipient role and enter a notification title and message.");
            if (roles.Any(role => !Enum.IsDefined(role)))
                throw new InvalidOperationException("One or more notification recipient roles are invalid.");
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                EnsureCoreDomainSchema(conn);
                EnsureNotificationSchema(conn);
                EnsureWorkflowSchema(conn);
                using var transaction = conn.BeginTransaction();
                using (var authorize = new SqlCommand(@"SELECT COUNT(*) FROM dbo.AuthAccount AS account
                    INNER JOIN dbo.Admin AS staff ON staff.admin_id = account.staff_id AND staff.is_active = 1
                    WHERE account.account_id = @accountId AND account.role = 'Admin' AND account.is_active = 1;", conn, transaction))
                {
                    authorize.Parameters.Add("@accountId", SqlDbType.BigInt).Value = adminAccountId;
                    if (Convert.ToInt32(authorize.ExecuteScalar()) != 1)
                        throw new InvalidOperationException("Only an active Admin can send system notifications.");
                }
                int delivered = 0;
                foreach (PortalRole role in roles.Distinct())
                {
                    using var send = new SqlCommand(@"
                        INSERT INTO dbo.Notifications
                            (applicant_id, target_account_id, target_role, notif_title, notif_message, notif_category, notif_date, notif_created_at, notif_status)
                        SELECT CASE WHEN @role = 'Applicant' THEN account.applicant_id ELSE NULL END,
                               account.account_id, @role, @title, @message, 'Admin broadcast',
                               CAST(GETDATE() AS date), SYSUTCDATETIME(), 'Unread'
                        FROM dbo.AuthAccount AS account
                        WHERE account.role = @role AND account.is_active = 1
                          AND ((@role = 'Applicant' AND EXISTS (SELECT 1 FROM dbo.Applicant AS applicant WHERE applicant.applicant_id = account.applicant_id))
                            OR (@role = 'Validator' AND EXISTS (SELECT 1 FROM dbo.Validator AS staff WHERE staff.validator_id = account.staff_id AND staff.is_active = 1))
                            OR (@role = 'Moderator' AND EXISTS (SELECT 1 FROM dbo.Moderator AS staff WHERE staff.moderator_id = account.staff_id AND staff.is_active = 1))
                            OR (@role = 'Admin' AND EXISTS (SELECT 1 FROM dbo.Admin AS staff WHERE staff.admin_id = account.staff_id AND staff.is_active = 1)));", conn, transaction);
                    send.Parameters.Add("@role", SqlDbType.VarChar, 20).Value = role.ToString();
                    send.Parameters.Add("@title", SqlDbType.NVarChar, 200).Value = cleanTitle;
                    send.Parameters.Add("@message", SqlDbType.NVarChar, -1).Value = cleanMessage;
                    delivered += send.ExecuteNonQuery();
                }
                if (delivered == 0)
                    throw new InvalidOperationException("No active registered accounts in the selected roles were found. Ensure recipients have signed up and verified their accounts.");
                RecordWorkflowActivity(conn, transaction, adminAccountId, PortalRole.Admin,
                    "System notification broadcast", 0, string.Join(", ", roles.Distinct()), "Sent", cleanTitle);
                transaction.Commit();
                return delivered;
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException($"The broadcast notifications could not be saved ({ex.Message.Split('\n')[0]}).", ex);
            }
        }

        public List<WorkflowActivityItem> GetWorkflowActivity(long adminAccountId, string roleFilter, long? actorAccountId,
            string activityFilter, DateTime? from, DateTime? to)
        {
            if (adminAccountId <= 0)
                throw new InvalidOperationException("A signed-in Admin account is required to view monitoring records.");
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                EnsureWorkflowSchema(conn);
                using var cmd = new SqlCommand(@"
                    SELECT activity_id, actor_account_id, actor_role, actor_name, activity_type, target_name, status, details, created_at
                    FROM dbo.WorkflowAudit
                    WHERE EXISTS (SELECT 1 FROM dbo.AuthAccount AS account
                        INNER JOIN dbo.Admin AS staff ON staff.admin_id = account.staff_id AND staff.is_active = 1
                        WHERE account.account_id = @adminAccountId AND account.role = 'Admin' AND account.is_active = 1)
                      AND (@role = '' OR actor_role = @role)
                      AND (@actorId IS NULL OR actor_account_id = @actorId)
                      AND (@activity = '' OR activity_type = @activity)
                      AND (@fromDate IS NULL OR created_at >= @fromDate)
                      AND (@toDate IS NULL OR created_at < DATEADD(day, 1, @toDate))
                    ORDER BY created_at DESC, activity_id DESC;", conn);
                cmd.Parameters.Add("@adminAccountId", SqlDbType.BigInt).Value = adminAccountId;
                cmd.Parameters.Add("@role", SqlDbType.VarChar, 20).Value = roleFilter;
                cmd.Parameters.Add("@actorId", SqlDbType.BigInt).Value = (object?)actorAccountId ?? DBNull.Value;
                cmd.Parameters.Add("@activity", SqlDbType.NVarChar, 120).Value = activityFilter;
                cmd.Parameters.Add("@fromDate", SqlDbType.Date).Value = (object?)from?.Date ?? DBNull.Value;
                cmd.Parameters.Add("@toDate", SqlDbType.Date).Value = (object?)to?.Date ?? DBNull.Value;
                using var reader = cmd.ExecuteReader();
                var activity = new List<WorkflowActivityItem>();
                while (reader.Read())
                    activity.Add(new WorkflowActivityItem(reader.GetInt32(0), reader.GetInt64(1), reader.GetString(2),
                        reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetString(6), reader.GetString(7),
                        reader.GetDateTime(8).ToLocalTime()));
                return activity;
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("Staff activity records could not be loaded.", ex);
            }
        }

        private static void RecordWorkflowActivity(SqlConnection conn, SqlTransaction transaction, long actorAccountId,
            PortalRole actorRole, string activityType, int targetId, string targetName, string status, string details)
        {
            using var cmd = new SqlCommand(@"
                INSERT INTO dbo.WorkflowAudit
                    (actor_account_id, actor_role, actor_name, activity_type, target_id, target_name, status, details, created_at)
                SELECT account.account_id, account.role, account.display_name, @activityType, @targetId, @targetName, @status, @details, SYSUTCDATETIME()
                FROM dbo.AuthAccount AS account
                WHERE account.account_id = @accountId AND account.role = @role AND account.is_active = 1;", conn, transaction);
            cmd.Parameters.Add("@accountId", SqlDbType.BigInt).Value = actorAccountId;
            cmd.Parameters.Add("@role", SqlDbType.VarChar, 20).Value = actorRole.ToString();
            cmd.Parameters.Add("@activityType", SqlDbType.NVarChar, 120).Value = activityType;
            cmd.Parameters.Add("@targetId", SqlDbType.Int).Value = targetId;
            cmd.Parameters.Add("@targetName", SqlDbType.NVarChar, 300).Value = targetName;
            cmd.Parameters.Add("@status", SqlDbType.NVarChar, 50).Value = status;
            cmd.Parameters.Add("@details", SqlDbType.NVarChar, -1).Value = details;
            if (cmd.ExecuteNonQuery() != 1)
                throw new InvalidOperationException("The activity could not be recorded for the authenticated account.");
        }

        private static void EnsureWorkflowSchema(SqlConnection conn)
        {
            using var cmd = new SqlCommand(@"
                IF OBJECT_ID(N'dbo.ValidatorReport', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.ValidatorReport
                    (
                        report_id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
                        applicant_id int NOT NULL,
                        document_id int NULL,
                        validator_account_id bigint NOT NULL,
                        reason nvarchar(200) NOT NULL,
                        details nvarchar(max) NOT NULL,
                        evidence_text nvarchar(max) NOT NULL CONSTRAINT DF_ValidatorReport_evidence_text DEFAULT (N''),
                        evidence_file_name nvarchar(255) NULL,
                        evidence_content varbinary(max) NULL,
                        report_status varchar(40) NOT NULL CONSTRAINT DF_ValidatorReport_status DEFAULT ('Submitted'),
                        outcome nvarchar(max) NOT NULL CONSTRAINT DF_ValidatorReport_outcome DEFAULT (N''),
                        created_at datetime2 NOT NULL CONSTRAINT DF_ValidatorReport_created DEFAULT SYSUTCDATETIME(),
                        updated_at datetime2 NOT NULL CONSTRAINT DF_ValidatorReport_updated DEFAULT SYSUTCDATETIME()
                    );
                    CREATE INDEX IX_ValidatorReport_Status ON dbo.ValidatorReport(report_status, created_at DESC);
                END;
                IF OBJECT_ID(N'dbo.WorkflowAudit', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.WorkflowAudit
                    (
                        activity_id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
                        actor_account_id bigint NOT NULL,
                        actor_role varchar(20) NOT NULL,
                        actor_name nvarchar(100) NOT NULL,
                        activity_type nvarchar(120) NOT NULL,
                        target_id int NOT NULL,
                        target_name nvarchar(300) NOT NULL,
                        status nvarchar(50) NOT NULL,
                        details nvarchar(max) NOT NULL,
                        created_at datetime2 NOT NULL CONSTRAINT DF_WorkflowAudit_created DEFAULT SYSUTCDATETIME()
                    );
                    CREATE INDEX IX_WorkflowAudit_Activity ON dbo.WorkflowAudit(actor_role, created_at DESC);
                END;", conn);
            cmd.ExecuteNonQuery();
        }

        // ====================================================================
        // DOCUMENTS (SQL dbo.Document JOIN Applicant)
        // ====================================================================
        public List<DocumentItem> GetDocuments()
        {
            try
            {
                return GetDocumentsFromDatabase(null, null, activeQueueOnly: false);
            }
            catch
            {
                return _fallbackDocuments.ToList();
            }
        }

        public List<DocumentItem> GetDocumentsForValidator(long authenticatedAccountId)
        {
            return GetValidatorDocuments(authenticatedAccountId, activeQueueOnly: true);
        }

        public List<DocumentItem> GetAllDocumentsForValidator(long authenticatedAccountId)
        {
            return GetValidatorDocuments(authenticatedAccountId, activeQueueOnly: false);
        }

        private List<DocumentItem> GetValidatorDocuments(long authenticatedAccountId, bool activeQueueOnly)
        {
            if (authenticatedAccountId <= 0)
                throw new InvalidOperationException("A signed-in Validator account is required to view submitted documents.");

            try
            {
                return GetDocumentsFromDatabase(authenticatedAccountId, null, activeQueueOnly);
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
                return GetDocumentsFromDatabase(null, authenticatedAccountId, activeQueueOnly: false);
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException($"Your submitted documents could not be loaded from the database ({ex.Message.Split('\n')[0]}).", ex);
            }
        }

        private List<DocumentItem> GetDocumentsFromDatabase(long? validatorAccountId, long? applicantAccountId, bool activeQueueOnly)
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
            string statusExpression = "d.review_status";
            string fileNameExpression = hasLegacyFileName ? "COALESCE(d.actual_file_name, d.file_name)" : "d.actual_file_name";
            string scholarshipNameExpression = legacyScholarshipSchema ? "s.title" : "s.scholarship_name";
            string applicantScope = $"account.applicant_id = {applicantIdExpression}";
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
                       ISNULL({scholarshipNameExpression}, 'Unlinked legacy document'),
                       ISNULL(d.review_checklist, N'[]'), ISNULL(d.review_feedback, N'')
                FROM dbo.Document AS d
                LEFT JOIN dbo.Application AS app ON app.application_id = d.application_id
                LEFT JOIN dbo.Applicant AS ap ON {applicantJoin}
                LEFT JOIN dbo.Scholarship AS s ON s.scholarship_id = app.scholarship_id
                WHERE ((@validatorAccountId IS NULL AND @applicantAccountId IS NULL)
                   OR (@validatorAccountId IS NOT NULL AND EXISTS (
                    SELECT 1 FROM dbo.AuthAccount AS account
                    INNER JOIN dbo.Validator AS validator ON validator.validator_id = account.staff_id AND validator.is_active = 1
                    WHERE account.account_id = @validatorAccountId AND account.role = 'Validator' AND account.is_active = 1))
                   OR (@applicantAccountId IS NOT NULL AND EXISTS (
                    SELECT 1 FROM dbo.AuthAccount AS account
                    WHERE account.account_id = @applicantAccountId AND account.role = 'Applicant' AND account.is_active = 1
                      AND {applicantScope})))
                  AND (@activeQueueOnly = 0 OR LOWER(LTRIM(RTRIM(ISNULL({statusExpression}, 'Pending'))))
                       NOT IN ('verified', 'validated', 'reviewed', 'returned for correction', 'needs correction'))
                ORDER BY d.document_id DESC;", conn);
            cmd.Parameters.Add("@validatorAccountId", System.Data.SqlDbType.BigInt).Value = validatorAccountId.HasValue ? validatorAccountId.Value : DBNull.Value;
            cmd.Parameters.Add("@applicantAccountId", System.Data.SqlDbType.BigInt).Value = applicantAccountId.HasValue ? applicantAccountId.Value : DBNull.Value;
            cmd.Parameters.Add("@activeQueueOnly", System.Data.SqlDbType.Bit).Value = activeQueueOnly;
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
                string checklistJson = rdr.GetString(12);
                string feedback = rdr.GetString(13);
                if (applicationId.HasValue)
                    application = $"Application #{applicationId.Value} — {application}";
                string sizeLabel = fileLength == 0 ? "Unavailable" : $"{Math.Max(1, (fileLength + 1023) / 1024)} KB";
                list.Add(new DocumentItem(docId, appId, fileName, docType, applicantName, uploaded, status, sizeLabel,
                    docType, contentType, hasFile, applicationId, application, checklistJson, feedback));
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
                EnsureCoreDomainSchema(conn);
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
                AddColumn("review_status", "'Submitted'");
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
                throw new InvalidOperationException($"The document could not be saved to database storage ({ex.Message.Split('\n')[0]}).", ex);
            }
        }

        private void EnsureDocumentSchema(SqlConnection conn)
        {
            if (_documentSchemaReady)
                return;

            EnsureCoreDomainSchema(conn);

            using var cmd = new SqlCommand(@"
                IF OBJECT_ID(N'dbo.Document', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.Document (
                        document_id              int NOT NULL IDENTITY(1, 1) PRIMARY KEY,
                        applicant_id             int NULL,
                        application_id           int NULL REFERENCES dbo.Application(application_id),
                        document_message         varchar(200) NULL,
                        document_submission_date date NOT NULL CONSTRAINT DF_Document_SubmissionDate DEFAULT (CAST(GETDATE() AS date)),
                        document_status          varchar(50) NOT NULL CONSTRAINT DF_Document_Status DEFAULT ('Submitted'),
                        actual_file_name         nvarchar(255) NULL,
                        content_type             varchar(100) NULL,
                        file_content             varbinary(max) NULL,
                        review_status            varchar(50) NULL,
                        review_checklist         nvarchar(max) NULL,
                        review_feedback          nvarchar(max) NULL
                    );
                END;

                IF COL_LENGTH(N'dbo.Document', N'applicant_id') IS NULL
                    ALTER TABLE dbo.Document ADD applicant_id int NULL;
                IF COL_LENGTH(N'dbo.Document', N'document_message') IS NULL
                    ALTER TABLE dbo.Document ADD document_message varchar(200) NULL;
                IF COL_LENGTH(N'dbo.Document', N'document_submission_date') IS NULL
                    ALTER TABLE dbo.Document ADD document_submission_date date NULL;
                IF COL_LENGTH(N'dbo.Document', N'document_status') IS NULL
                    ALTER TABLE dbo.Document ADD document_status varchar(50) NULL;
                IF COL_LENGTH(N'dbo.Document', N'application_id') IS NULL
                    ALTER TABLE dbo.Document ADD application_id int NULL REFERENCES dbo.Application(application_id);
                IF COL_LENGTH(N'dbo.Document', N'actual_file_name') IS NULL
                    ALTER TABLE dbo.Document ADD actual_file_name nvarchar(255) NULL;
                IF COL_LENGTH(N'dbo.Document', N'content_type') IS NULL
                    ALTER TABLE dbo.Document ADD content_type varchar(100) NULL;
                IF COL_LENGTH(N'dbo.Document', N'file_content') IS NULL
                    ALTER TABLE dbo.Document ADD file_content varbinary(max) NULL;
                IF COL_LENGTH(N'dbo.Document', N'review_status') IS NULL
                    ALTER TABLE dbo.Document ADD review_status varchar(50) NULL;
                IF COL_LENGTH(N'dbo.Document', N'review_checklist') IS NULL
                    ALTER TABLE dbo.Document ADD review_checklist nvarchar(max) NULL;
                IF COL_LENGTH(N'dbo.Document', N'review_feedback') IS NULL
                    ALTER TABLE dbo.Document ADD review_feedback nvarchar(max) NULL;", conn);
            cmd.ExecuteNonQuery();

            string legacyStatusColumn = HasColumn(conn, "dbo.Document", "document_status") ? "document_status" :
                HasColumn(conn, "dbo.Document", "status") ? "status" : string.Empty;
            string migrateReviewStatus = string.IsNullOrEmpty(legacyStatusColumn)
                ? "UPDATE dbo.Document SET review_status = COALESCE(NULLIF(review_status, ''), 'Pending');"
                : $@"UPDATE dbo.Document
                    SET review_status = CASE
                        WHEN NULLIF(review_status, '') IS NULL
                          OR (LOWER(LTRIM(RTRIM(review_status))) = 'pending'
                              AND LOWER(LTRIM(RTRIM(ISNULL([{legacyStatusColumn}], '')))) IN ('verified', 'validated', 'reviewed', 'returned for correction', 'needs correction'))
                        THEN COALESCE(NULLIF([{legacyStatusColumn}], ''), 'Pending')
                        ELSE review_status
                    END;";
            string migrateLegacyFeedback = HasColumn(conn, "dbo.Document", "remarks")
                ? "UPDATE dbo.Document SET review_feedback = CONVERT(nvarchar(max), remarks) WHERE ISNULL(review_feedback, N'') = N'' AND LOWER(LTRIM(RTRIM(review_status))) IN ('needs correction', 'returned for correction') AND remarks IS NOT NULL;"
                : string.Empty;
            using var migrate = new SqlCommand($@"
                {migrateReviewStatus}
                UPDATE dbo.Document SET review_checklist = N'[]' WHERE review_checklist IS NULL;
                UPDATE dbo.Document SET review_feedback = N'' WHERE review_feedback IS NULL;
                {migrateLegacyFeedback}
                ALTER TABLE dbo.Document ALTER COLUMN review_status varchar(50) NOT NULL;
                ALTER TABLE dbo.Document ALTER COLUMN review_checklist nvarchar(max) NOT NULL;
                ALTER TABLE dbo.Document ALTER COLUMN review_feedback nvarchar(max) NOT NULL;
                IF NOT EXISTS (SELECT 1 FROM sys.default_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.Document') AND name = N'DF_Document_review_status')
                    ALTER TABLE dbo.Document ADD CONSTRAINT DF_Document_review_status DEFAULT ('Pending') FOR review_status;
                IF NOT EXISTS (SELECT 1 FROM sys.default_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.Document') AND name = N'DF_Document_review_checklist')
                    ALTER TABLE dbo.Document ADD CONSTRAINT DF_Document_review_checklist DEFAULT (N'[]') FOR review_checklist;
                IF NOT EXISTS (SELECT 1 FROM sys.default_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.Document') AND name = N'DF_Document_review_feedback')
                    ALTER TABLE dbo.Document ADD CONSTRAINT DF_Document_review_feedback DEFAULT (N'') FOR review_feedback;", conn);
            migrate.ExecuteNonQuery();
            _documentSchemaReady = true;
        }

        public const int ValidatorChecklistItemCount = 5;

        public void SaveDocumentChecklistProgress(long validatorAccountId, int documentId, bool[] checklist)
        {
            if (validatorAccountId <= 0 || documentId <= 0 || checklist.Length != ValidatorChecklistItemCount)
                throw new InvalidOperationException("A valid Validator, document, and complete checklist are required.");

            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                EnsureDocumentSchema(conn);
                using var cmd = new SqlCommand(@"
                    UPDATE dbo.Document SET review_checklist = @checklist
                    WHERE document_id = @documentId
                      AND LOWER(LTRIM(RTRIM(review_status))) NOT IN ('verified', 'validated', 'reviewed', 'returned for correction', 'needs correction')
                      AND EXISTS (SELECT 1 FROM dbo.AuthAccount AS account
                          INNER JOIN dbo.Validator AS validator ON validator.validator_id = account.staff_id AND validator.is_active = 1
                          WHERE account.account_id = @accountId AND account.role = 'Validator' AND account.is_active = 1);", conn);
                cmd.Parameters.Add("@checklist", System.Data.SqlDbType.NVarChar, -1).Value = JsonSerializer.Serialize(checklist);
                cmd.Parameters.Add("@documentId", System.Data.SqlDbType.Int).Value = documentId;
                cmd.Parameters.Add("@accountId", System.Data.SqlDbType.BigInt).Value = validatorAccountId;
                if (cmd.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("Checklist progress could not be saved because the document is no longer active or the Validator account is unauthorized.");
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("Checklist progress could not be saved to the database.", ex);
            }
        }

        public void UpdateDocumentStatus(long validatorAccountId, int documentId, string fileName, string newStatus, string note)
        {
            if (validatorAccountId <= 0 || documentId <= 0)
                throw new InvalidOperationException("A signed-in Validator and a valid document are required.");
            if (!newStatus.Equals("Verified", StringComparison.OrdinalIgnoreCase) &&
                !newStatus.Equals("Returned for Correction", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The document review status is not supported.");

            string persistedStatus = newStatus.Equals("Verified", StringComparison.OrdinalIgnoreCase)
                ? "Verified" : "Returned for Correction";
            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                EnsureDocumentSchema(conn);
                EnsureNotificationSchema(conn);
                EnsureWorkflowSchema(conn);
                bool hasApplicantId = HasColumn(conn, "dbo.Document", "applicant_id");
                bool hasLegacyApplicantName = HasColumn(conn, "dbo.Document", "applicant_name");
                string applicantIdExpression = hasApplicantId
                    ? "COALESCE(d.applicant_id, app.applicant_id, ap.applicant_id)"
                    : "COALESCE(app.applicant_id, ap.applicant_id)";
                string applicantJoin = hasApplicantId
                    ? hasLegacyApplicantName
                        ? "(ap.applicant_id = COALESCE(d.applicant_id, app.applicant_id) OR (d.applicant_id IS NULL AND app.applicant_id IS NULL AND LOWER(ap.applicant_name) = LOWER(d.applicant_name)))"
                        : "ap.applicant_id = COALESCE(d.applicant_id, app.applicant_id)"
                    : hasLegacyApplicantName
                        ? "((app.applicant_id IS NOT NULL AND ap.applicant_id = app.applicant_id) OR (app.applicant_id IS NULL AND LOWER(ap.applicant_name) = LOWER(d.applicant_name)))"
                        : "ap.applicant_id = app.applicant_id";
                using var transaction = conn.BeginTransaction();
                int applicantId;
                string checklistJson;
                using (var read = new SqlCommand($@"
                    SELECT TOP (1) ISNULL({applicantIdExpression}, 0), d.review_checklist
                    FROM dbo.Document AS d WITH (UPDLOCK, HOLDLOCK)
                    LEFT JOIN dbo.Application AS app ON app.application_id = d.application_id
                    LEFT JOIN dbo.Applicant AS ap ON {applicantJoin}
                    WHERE d.document_id = @documentId
                      AND LOWER(LTRIM(RTRIM(d.review_status))) NOT IN ('verified', 'validated', 'reviewed', 'returned for correction', 'needs correction')
                      AND EXISTS (SELECT 1 FROM dbo.AuthAccount AS account
                          INNER JOIN dbo.Validator AS validator ON validator.validator_id = account.staff_id AND validator.is_active = 1
                          WHERE account.account_id = @accountId AND account.role = 'Validator' AND account.is_active = 1);", conn, transaction))
                {
                    read.Parameters.Add("@documentId", System.Data.SqlDbType.Int).Value = documentId;
                    read.Parameters.Add("@accountId", System.Data.SqlDbType.BigInt).Value = validatorAccountId;
                    using var reader = read.ExecuteReader();
                    if (!reader.Read())
                        throw new InvalidOperationException("This document is no longer active or your Validator account is not authorized to review it.");
                    applicantId = reader.GetInt32(0);
                    checklistJson = reader.IsDBNull(1) ? "[]" : reader.GetString(1);
                }

                if (applicantId <= 0)
                    throw new InvalidOperationException("This document is not linked to an Applicant account and cannot be returned or verified.");
                if (persistedStatus == "Verified")
                {
                    bool[]? savedChecklist;
                    try
                    {
                        savedChecklist = JsonSerializer.Deserialize<bool[]>(checklistJson);
                    }
                    catch (JsonException ex)
                    {
                        throw new InvalidOperationException("The saved validation checklist is invalid. Review and save the checklist again.", ex);
                    }
                    if (savedChecklist is null || savedChecklist.Length != ValidatorChecklistItemCount || savedChecklist.Any(checkedItem => !checkedItem))
                        throw new InvalidOperationException("Complete and save every validation checklist item before marking this document as verified.");
                }

                using (var update = new SqlCommand(@"
                    UPDATE dbo.Document
                    SET review_status = @status, review_feedback = @feedback
                    WHERE document_id = @documentId
                      AND LOWER(LTRIM(RTRIM(review_status))) NOT IN ('verified', 'validated', 'reviewed', 'returned for correction', 'needs correction');", conn, transaction))
                {
                    update.Parameters.Add("@status", System.Data.SqlDbType.VarChar, 50).Value = persistedStatus;
                    update.Parameters.Add("@feedback", System.Data.SqlDbType.NVarChar, -1).Value = note.Trim();
                    update.Parameters.Add("@documentId", System.Data.SqlDbType.Int).Value = documentId;
                    if (update.ExecuteNonQuery() != 1)
                        throw new InvalidOperationException("This document has already been reviewed and is no longer in the active queue.");
                }

                string applicantTitle = persistedStatus == "Verified" ? "Document verified" : "Document returned for correction";
                string applicantMessage = persistedStatus == "Verified"
                    ? $"Your {fileName} document was verified by a Validator." + (string.IsNullOrWhiteSpace(note) ? string.Empty : $" Feedback: {note.Trim()}")
                    : $"Your {fileName} document was returned for correction. Reason: {note.Trim()}";
                using (var applicantNotification = new SqlCommand(@"
                    INSERT INTO dbo.Notifications
                        (applicant_id, target_account_id, target_role, notif_title, notif_message, notif_category, notif_date, notif_created_at, notif_status)
                    SELECT applicant.applicant_id, account.account_id, 'Applicant', @title, @message, 'Document validation',
                           CAST(GETDATE() AS date), SYSUTCDATETIME(), 'Unread'
                    FROM dbo.AuthAccount AS account
                    INNER JOIN dbo.Applicant AS applicant ON applicant.applicant_id = account.applicant_id
                    WHERE account.role = 'Applicant' AND account.is_active = 1 AND account.applicant_id = @applicantId;", conn, transaction))
                {
                    applicantNotification.Parameters.Add("@title", System.Data.SqlDbType.NVarChar, 200).Value = applicantTitle;
                    applicantNotification.Parameters.Add("@message", System.Data.SqlDbType.NVarChar, -1).Value = applicantMessage;
                    applicantNotification.Parameters.Add("@applicantId", System.Data.SqlDbType.Int).Value = applicantId;
                    if (applicantNotification.ExecuteNonQuery() == 0)
                        throw new InvalidOperationException("The Applicant account for this document could not be found; review changes were not saved.");
                }

                using (var moderatorNotification = new SqlCommand(@"
                    INSERT INTO dbo.Notifications
                        (applicant_id, target_account_id, target_role, notif_title, notif_message, notif_category, notif_date, notif_created_at, notif_status)
                    SELECT NULL, account.account_id, 'Moderator', N'Application validation completed', @message,
                           N'Validation complete', CAST(GETDATE() AS date), SYSUTCDATETIME(), 'Unread'
                    FROM dbo.AuthAccount AS account
                    WHERE account.role = 'Moderator' AND account.is_active = 1
                      AND EXISTS (SELECT 1 FROM dbo.Moderator AS staff WHERE staff.moderator_id = account.staff_id AND staff.is_active = 1);", conn, transaction))
                {
                    moderatorNotification.Parameters.Add("@message", System.Data.SqlDbType.NVarChar, -1).Value = $"Document {fileName} was reviewed: {persistedStatus}.";
                    moderatorNotification.ExecuteNonQuery();
                }

                RecordWorkflowActivity(conn, transaction, validatorAccountId, PortalRole.Validator,
                    "Document verification/review", documentId, fileName, persistedStatus, note.Trim());
                transaction.Commit();
            }
            catch (SqlException ex)
            {
                throw new InvalidOperationException("The document review and Applicant notification could not be saved.", ex);
            }
        }

        // ====================================================================
        // STAFF TABLES (SQL dbo.Admin, dbo.Moderator, dbo.Validator)
        // ====================================================================
        public List<StaffAccountItem> GetAdmins() => GetStaffFromSql("Admin", "admin_id", "admin_email", "20 scholarships", _fallbackAdmins);
        public List<StaffAccountItem> GetModerators() => GetStaffFromSql("Moderator", "moderator_id", "moderator_email", "18 applications", _fallbackModerators);
        public List<StaffAccountItem> GetValidators() => GetStaffFromSql("Validator", "validator_id", "validator_email", "35 documents", _fallbackValidators);

        private List<StaffAccountItem> GetStaffFromSql(string table, string idCol, string emailCol, string metricLabel, List<StaffAccountItem> fallback)
        {
            string sql = table switch
            {
                "Admin" => "SELECT admin_id, username, admin_email, is_active FROM dbo.Admin ORDER BY admin_id ASC;",
                "Moderator" => "SELECT moderator_id, username, moderator_email, is_active FROM dbo.Moderator ORDER BY moderator_id ASC;",
                "Validator" => "SELECT validator_id, username, validator_email, is_active FROM dbo.Validator ORDER BY validator_id ASC;",
                _ => throw new ArgumentException("Invalid staff role table.", nameof(table))
            };

            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                using var cmd = new SqlCommand(sql, conn);
                using var rdr = cmd.ExecuteReader();
                var list = new List<StaffAccountItem>();
                while (rdr.Read())
                {
                    int id = rdr.GetInt32(0);
                    string username = InputSanitizer.SanitizePlainText(rdr.GetString(1), 100);
                    string email = InputSanitizer.SanitizeEmail(rdr.GetString(2));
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
            bool isActive = item.Status.Equals("Active", StringComparison.OrdinalIgnoreCase);
            string cleanName = InputSanitizer.SanitizePlainText(item.Name, 100);
            string cleanEmail = InputSanitizer.SanitizeEmail(item.Email);
            string? cleanOrig = string.IsNullOrWhiteSpace(originalName) ? null : InputSanitizer.SanitizePlainText(originalName, 100);

            (string updSql, string insSql) = table switch
            {
                "Moderator" => (
                    "UPDATE dbo.Moderator SET username = @u, moderator_email = @e, is_active = @act WHERE username = @orig;",
                    "INSERT INTO dbo.Moderator (username, moderator_email, is_active) VALUES (@u, @e, @act);"
                ),
                "Validator" => (
                    "UPDATE dbo.Validator SET username = @u, validator_email = @e, is_active = @act WHERE username = @orig;",
                    "INSERT INTO dbo.Validator (username, validator_email, is_active) VALUES (@u, @e, @act);"
                ),
                _ => (
                    "UPDATE dbo.Admin SET username = @u, admin_email = @e, is_active = @act WHERE username = @orig;",
                    "INSERT INTO dbo.Admin (username, admin_email, is_active) VALUES (@u, @e, @act);"
                )
            };

            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                if (!string.IsNullOrWhiteSpace(cleanOrig))
                {
                    using var cmd = new SqlCommand(updSql, conn);
                    cmd.Parameters.Add("@u", SqlDbType.VarChar, 100).Value = cleanName;
                    cmd.Parameters.Add("@e", SqlDbType.VarChar, 150).Value = cleanEmail;
                    cmd.Parameters.Add("@act", SqlDbType.Bit).Value = isActive;
                    cmd.Parameters.Add("@orig", SqlDbType.VarChar, 100).Value = cleanOrig;
                    int rows = cmd.ExecuteNonQuery();
                    if (rows == 0)
                    {
                        using var insCmd = new SqlCommand(insSql, conn);
                        insCmd.Parameters.Add("@u", SqlDbType.VarChar, 100).Value = cleanName;
                        insCmd.Parameters.Add("@e", SqlDbType.VarChar, 150).Value = cleanEmail;
                        insCmd.Parameters.Add("@act", SqlDbType.Bit).Value = isActive;
                        insCmd.ExecuteNonQuery();
                    }
                }
                else
                {
                    using var cmd = new SqlCommand(insSql, conn);
                    cmd.Parameters.Add("@u", SqlDbType.VarChar, 100).Value = cleanName;
                    cmd.Parameters.Add("@e", SqlDbType.VarChar, 150).Value = cleanEmail;
                    cmd.Parameters.Add("@act", SqlDbType.Bit).Value = isActive;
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
                int idx = string.IsNullOrWhiteSpace(cleanOrig) ? -1 : fallback.FindIndex(x => x.Name.Equals(cleanOrig, StringComparison.OrdinalIgnoreCase));
                var sanitizedItem = item with { Name = cleanName, Email = cleanEmail };
                if (idx >= 0) fallback[idx] = sanitizedItem;
                else fallback.Insert(0, sanitizedItem);
            }

            return (true, $"{item.Role} account for {cleanName} saved.");
        }

        public void DeleteStaff(List<StaffAccountItem> targetList, string name, string roleLabel = "Moderator")
        {
            string table = roleLabel.Equals("Validator", StringComparison.OrdinalIgnoreCase) ? "Validator" :
                           roleLabel.Equals("Admin", StringComparison.OrdinalIgnoreCase) ? "Admin" : "Moderator";
            string delSql = table switch
            {
                "Validator" => "DELETE FROM dbo.Validator WHERE username = @u;",
                "Admin" => "DELETE FROM dbo.Admin WHERE username = @u;",
                _ => "DELETE FROM dbo.Moderator WHERE username = @u;"
            };
            string cleanName = InputSanitizer.SanitizePlainText(name, 100);

            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                using var cmd = new SqlCommand(delSql, conn);
                cmd.Parameters.Add("@u", SqlDbType.VarChar, 100).Value = cleanName;
                cmd.ExecuteNonQuery();
            }
            catch
            {
                var fallback = table == "Validator" ? _fallbackValidators : table == "Admin" ? _fallbackAdmins : _fallbackModerators;
                fallback.RemoveAll(x => x.Name.Equals(cleanName, StringComparison.OrdinalIgnoreCase));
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
                      AND ((@role = 'Applicant' AND notif_category IN ('Document validation', 'Application status', 'Investigation notice', 'Admin broadcast'))
                                 OR (@role = 'Validator' AND notif_category IN ('Application review', 'Admin broadcast'))
                                 OR (@role = 'Moderator' AND notif_category IN ('Applicant registration', 'Scholarship added', 'Validation complete', 'Validator report', 'Admin broadcast'))
                                 OR (@role = 'Admin' AND notif_category IN ('Applicant registration', 'Scholarship added', 'Validation complete', 'Validator report', 'Admin broadcast')))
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
                      AND ((@role = 'Applicant' AND notif_category IN ('Document validation', 'Application status', 'Investigation notice', 'Admin broadcast'))
                        OR (@role = 'Validator' AND notif_category IN ('Application review', 'Admin broadcast'))
                        OR (@role = 'Moderator' AND notif_category IN ('Applicant registration', 'Scholarship added', 'Validation complete', 'Validator report', 'Admin broadcast'))
                        OR (@role = 'Admin' AND notif_category IN ('Applicant registration', 'Scholarship added', 'Validation complete', 'Validator report', 'Admin broadcast')))
                      ;", conn);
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
                      AND ((@role = 'Applicant' AND notif_category IN ('Document validation', 'Application status', 'Investigation notice', 'Admin broadcast'))
                        OR (@role = 'Validator' AND notif_category IN ('Application review', 'Admin broadcast'))
                        OR (@role = 'Moderator' AND notif_category IN ('Applicant registration', 'Scholarship added', 'Validation complete', 'Validator report', 'Admin broadcast'))
                        OR (@role = 'Admin' AND notif_category IN ('Applicant registration', 'Scholarship added', 'Validation complete', 'Validator report', 'Admin broadcast')))
                      ;", conn);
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
                    SELECT NULL, account.account_id, @role, @title, @message, @category, CAST(GETDATE() AS date), SYSUTCDATETIME(), 'Unread'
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
            // IMPORTANT: execute each DDL statement in its own command. SQL Server can
            // compile a multi-statement batch before earlier ALTER TABLE statements have
            // added the referenced columns, producing "Invalid column name" errors.
            void ExecuteSchema(string sql)
            {
                using var schemaCommand = new SqlCommand(sql, conn, transaction);
                schemaCommand.ExecuteNonQuery();
            }

            ExecuteSchema(@"
                IF OBJECT_ID(N'dbo.Notifications', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.Notifications (
                        notification_id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
                        applicant_id int NULL,
                        notif_date date NULL,
                        notif_status varchar(20) NULL
                    );
                END;");

            ExecuteSchema(@"IF COL_LENGTH(N'dbo.Notifications', N'applicant_id') IS NULL
                ALTER TABLE dbo.Notifications ADD applicant_id int NULL;");
            ExecuteSchema(@"IF EXISTS (
                    SELECT 1 FROM sys.columns
                    WHERE object_id = OBJECT_ID(N'dbo.Notifications')
                      AND name = N'applicant_id' AND is_nullable = 0
                )
                ALTER TABLE dbo.Notifications ALTER COLUMN applicant_id int NULL;");
            ExecuteSchema(@"IF COL_LENGTH(N'dbo.Notifications', N'notif_date') IS NULL
                ALTER TABLE dbo.Notifications ADD notif_date date NULL;");
            ExecuteSchema(@"IF COL_LENGTH(N'dbo.Notifications', N'notif_status') IS NULL
                ALTER TABLE dbo.Notifications ADD notif_status varchar(20) NULL;");
            ExecuteSchema(@"IF COL_LENGTH(N'dbo.Notifications', N'target_role') IS NULL
                ALTER TABLE dbo.Notifications ADD target_role varchar(20) NOT NULL
                    CONSTRAINT DF_Notifications_target_role_runtime DEFAULT ('Applicant') WITH VALUES;");
            ExecuteSchema(@"IF COL_LENGTH(N'dbo.Notifications', N'target_account_id') IS NULL
                ALTER TABLE dbo.Notifications ADD target_account_id bigint NULL;");
            ExecuteSchema(@"IF COL_LENGTH(N'dbo.Notifications', N'notif_title') IS NULL
                ALTER TABLE dbo.Notifications ADD notif_title nvarchar(200) NULL;");
            ExecuteSchema(@"IF COL_LENGTH(N'dbo.Notifications', N'notif_message') IS NULL
                ALTER TABLE dbo.Notifications ADD notif_message nvarchar(max) NULL;");
            ExecuteSchema(@"IF COL_LENGTH(N'dbo.Notifications', N'notif_category') IS NULL
                ALTER TABLE dbo.Notifications ADD notif_category nvarchar(100) NULL;");
            ExecuteSchema(@"IF COL_LENGTH(N'dbo.Notifications', N'notif_created_at') IS NULL
                ALTER TABLE dbo.Notifications ADD notif_created_at datetime2 NULL;");

            // Backfill old Applicant notifications only after both recipient columns exist.
            ExecuteSchema(@"
                IF OBJECT_ID(N'dbo.AuthAccount', N'U') IS NOT NULL
                BEGIN
                    UPDATE n
                       SET n.target_account_id = a.account_id,
                           n.target_role = 'Applicant'
                    FROM dbo.Notifications AS n
                    INNER JOIN dbo.AuthAccount AS a
                       ON a.applicant_id = n.applicant_id AND a.role = 'Applicant'
                    WHERE n.target_account_id IS NULL AND n.applicant_id IS NOT NULL;
                END;");

            ExecuteSchema(@"
                UPDATE dbo.Notifications
                   SET notif_status = 'Unread'
                 WHERE notif_status IS NULL;
                UPDATE dbo.Notifications
                   SET notif_created_at = COALESCE(CAST(notif_date AS datetime2), SYSUTCDATETIME())
                 WHERE notif_created_at IS NULL;");

            ExecuteSchema(@"
                IF NOT EXISTS (
                    SELECT 1 FROM sys.indexes
                    WHERE object_id = OBJECT_ID(N'dbo.Notifications')
                      AND name = N'IX_Notifications_Recipient'
                )
                CREATE INDEX IX_Notifications_Recipient
                    ON dbo.Notifications (target_role, target_account_id, notif_created_at DESC)
                    INCLUDE (notif_status);");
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
                string safeQuery = tableName switch
                {
                    "Applicant" => "SELECT * FROM dbo.Applicant;",
                    "Scholarship" => "SELECT * FROM dbo.Scholarship;",
                    "Application" => "SELECT * FROM dbo.Application;",
                    "Admin" => "SELECT * FROM dbo.Admin;",
                    "Moderator" => "SELECT * FROM dbo.Moderator;",
                    "Validator" => "SELECT * FROM dbo.Validator;",
                    "Document" => "SELECT * FROM dbo.Document;",
                    "Notifications" => "SELECT * FROM dbo.Notifications;",
                    _ => throw new ArgumentException("Unsupported table name.", nameof(tableName))
                };
                using var conn = new SqlConnection(_connectionString);
                conn.Open();
                using var da = new SqlDataAdapter(safeQuery, conn);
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
