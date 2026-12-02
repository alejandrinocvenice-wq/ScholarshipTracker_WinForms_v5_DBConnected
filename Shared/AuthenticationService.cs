using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace ScholarshipTracker.WinForms.Shared;

public sealed record AuthenticatedAccount(long AccountId, string DisplayName, PortalRole Role, int? ApplicantId);
public sealed record AccountRegistrationResult(PortalRole Role, bool RequiresEmailVerification, AuthenticatedAccount? Account = null);

public sealed class AuthenticationService
{
    private const int PasswordIterations = 600_000;
    private const int ResetTokenLifetimeMinutes = 15;
    private const int PasswordSaltLength = 16;
    private const int PasswordHashLength = 32;
    private readonly string _connectionString;

    public AuthenticationService(string? connectionString = null)
    {
        _connectionString = connectionString ?? new DatabaseRepository().ConnectionString;
    }

    public AuthenticatedAccount Authenticate(string emailOrName, string password)
    {
        if (string.IsNullOrWhiteSpace(emailOrName) || string.IsNullOrEmpty(password))
            throw new InvalidOperationException("Enter your email or full name and password.");

        try
        {
            EnsureAuthSchema();
            using var connection = new SqlConnection(_connectionString);
            connection.Open();
            using var command = new SqlCommand(
                @"SELECT TOP (2) account_id, display_name, role, applicant_id, password_salt, password_hash, password_iterations
                  FROM dbo.AuthAccount AS account
                  WHERE (email = @identity OR LOWER(display_name) = LOWER(@identity)) AND is_active = 1 AND
                    ((role = 'Applicant' AND EXISTS (SELECT 1 FROM dbo.Applicant a WHERE a.applicant_id = account.applicant_id)) OR
                     (role = 'Admin' AND EXISTS (SELECT 1 FROM dbo.Admin a WHERE a.admin_id = account.staff_id AND a.is_active = 1)) OR
                     (role = 'Moderator' AND EXISTS (SELECT 1 FROM dbo.Moderator m WHERE m.moderator_id = account.staff_id AND m.is_active = 1)) OR
                     (role = 'Validator' AND EXISTS (SELECT 1 FROM dbo.Validator v WHERE v.validator_id = account.staff_id AND v.is_active = 1)));",
                connection);
            command.Parameters.AddWithValue("@identity", NormalizeEmail(emailOrName));
            using var reader = command.ExecuteReader();
            if (!reader.Read())
                throw new InvalidOperationException("The email/name or password is incorrect.");
            long accountId = reader.GetInt64(0);
            string displayName = reader.GetString(1);
            string roleName = reader.GetString(2);
            int? applicantId = reader.IsDBNull(3) ? null : reader.GetInt32(3);
            byte[] salt = (byte[])reader[4];
            byte[] expectedHash = (byte[])reader[5];
            int iterations = reader.GetInt32(6);
            if (reader.Read())
                throw new InvalidOperationException("More than one account uses this name. Sign in with your email address.");
            if (iterations is < 100_000 or > 1_000_000 || salt.Length != PasswordSaltLength || expectedHash.Length != PasswordHashLength)
                throw new InvalidOperationException("The email address or password is incorrect.");
            byte[] actualHash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expectedHash.Length);
            if (!CryptographicOperations.FixedTimeEquals(actualHash, expectedHash) ||
                !Enum.TryParse(roleName, ignoreCase: true, out PortalRole role) ||
                !Enum.IsDefined(role) ||
                (role == PortalRole.Applicant) != applicantId.HasValue)
                throw new InvalidOperationException("The email address or password is incorrect.");

            return new AuthenticatedAccount(accountId, displayName, role, applicantId);
        }
        catch (SqlException ex)
        {
            throw DatabaseError(ex);
        }
    }

    public AccountRegistrationResult CreateAccount(string name, string email, string password)
    {
        string cleanName = name.Trim();
        string cleanEmail = NormalizeEmail(email);
        ValidateNameAndEmail(cleanName, cleanEmail);
        ValidatePassword(password);

        byte[] salt = RandomNumberGenerator.GetBytes(PasswordSaltLength);
        byte[] passwordHash = Rfc2898DeriveBytes.Pbkdf2(password, salt, PasswordIterations, HashAlgorithmName.SHA256, PasswordHashLength);

        try
        {
            EnsureAuthSchema();
            using var connection = new SqlConnection(_connectionString);
            connection.Open();
            using var transaction = connection.BeginTransaction();
            using (var cleanupPending = new SqlCommand(@"
                DELETE FROM dbo.AuthAccount
                WHERE is_active = 0 AND reset_token_expires_at <= SYSUTCDATETIME();", connection, transaction))
                cleanupPending.ExecuteNonQuery();

            PortalRole? staffRole = null;
            int staffId = 0;
            using (var findStaff = new SqlCommand(@"
                SELECT TOP 1 role, staff_id FROM (
                    SELECT 'Admin' AS role, admin_id AS staff_id FROM dbo.Admin
                        WHERE is_active = 1 AND LOWER(admin_email) = @email AND LOWER(username) = LOWER(@name)
                    UNION ALL
                    SELECT 'Moderator', moderator_id FROM dbo.Moderator
                        WHERE is_active = 1 AND LOWER(moderator_email) = @email AND LOWER(username) = LOWER(@name)
                    UNION ALL
                    SELECT 'Validator', validator_id FROM dbo.Validator
                        WHERE is_active = 1 AND LOWER(validator_email) = @email AND LOWER(username) = LOWER(@name)
                ) staff;", connection, transaction))
            {
                findStaff.Parameters.AddWithValue("@email", cleanEmail);
                findStaff.Parameters.AddWithValue("@name", cleanName);
                using var reader = findStaff.ExecuteReader();
                if (reader.Read())
                {
                    staffRole = Enum.Parse<PortalRole>(reader.GetString(0));
                    staffId = reader.GetInt32(1);
                }
            }

            using (var duplicateCheck = new SqlCommand(@"
                SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.AuthAccount WHERE email = @email)
                    OR EXISTS (SELECT 1 FROM dbo.Applicant WHERE LOWER(applicant_email) = @email)
                    THEN 1 ELSE 0 END;", connection, transaction))
            {
                duplicateCheck.Parameters.AddWithValue("@email", cleanEmail);
                if (Convert.ToInt32(duplicateCheck.ExecuteScalar()) != 0)
                    throw new InvalidOperationException("An account with this email address already exists.");
            }

            if (staffRole.HasValue)
            {
                SmtpSettings smtp = SmtpSettings.Load();
                string verificationCode = CreateSecureCode();
                byte[] verificationHash = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(verificationCode));
                using (var insertStaffAccount = new SqlCommand(@"
                    INSERT INTO dbo.AuthAccount
                        (email, display_name, role, password_salt, password_hash, password_iterations, staff_id,
                         is_active, reset_token_hash, reset_token_expires_at)
                    VALUES (@email, @name, @role, @salt, @hash, @iterations, @staffId, 0, @codeHash,
                            DATEADD(minute, @lifetime, SYSUTCDATETIME()));", connection, transaction))
                {
                    insertStaffAccount.Parameters.AddWithValue("@email", cleanEmail);
                    insertStaffAccount.Parameters.AddWithValue("@name", cleanName);
                    insertStaffAccount.Parameters.AddWithValue("@role", staffRole.Value.ToString());
                    insertStaffAccount.Parameters.AddWithValue("@salt", salt);
                    insertStaffAccount.Parameters.AddWithValue("@hash", passwordHash);
                    insertStaffAccount.Parameters.AddWithValue("@iterations", PasswordIterations);
                    insertStaffAccount.Parameters.AddWithValue("@staffId", staffId);
                    insertStaffAccount.Parameters.AddWithValue("@codeHash", verificationHash);
                    insertStaffAccount.Parameters.AddWithValue("@lifetime", ResetTokenLifetimeMinutes);
                    insertStaffAccount.ExecuteNonQuery();
                }
                try
                {
                    smtp.SendStaffVerificationCode(cleanEmail, verificationCode);
                }
                catch (SmtpException ex)
                {
                    throw new InvalidOperationException("The staff verification email could not be sent. Verify the configured SMTP settings and try again.", ex);
                }
                transaction.Commit();
                return new AccountRegistrationResult(staffRole.Value, true);
            }

            using (var staffEmailCheck = new SqlCommand(@"
                SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.Admin WHERE LOWER(admin_email) = @email)
                    OR EXISTS (SELECT 1 FROM dbo.Moderator WHERE LOWER(moderator_email) = @email)
                    OR EXISTS (SELECT 1 FROM dbo.Validator WHERE LOWER(validator_email) = @email)
                    THEN 1 ELSE 0 END;", connection, transaction))
            {
                staffEmailCheck.Parameters.AddWithValue("@email", cleanEmail);
                if (Convert.ToInt32(staffEmailCheck.ExecuteScalar()) != 0)
                    throw new InvalidOperationException("This email belongs to an existing staff record. Enter its matching name to verify the staff account.");
            }

            int applicantId;
            using (var insertApplicant = new SqlCommand(@"
                INSERT INTO dbo.Applicant
                    (applicant_name, applicant_age, applicant_contact_info, applicant_email, applicant_program,
                     applicant_gpa, current_school, family_background)
                VALUES (@name, NULL, NULL, @email, NULL, NULL, NULL, NULL);
                SELECT CAST(SCOPE_IDENTITY() AS int);", connection, transaction))
            {
                insertApplicant.Parameters.AddWithValue("@name", cleanName);
                insertApplicant.Parameters.AddWithValue("@email", cleanEmail);
                applicantId = Convert.ToInt32(insertApplicant.ExecuteScalar());
            }

            using (var insertAccount = new SqlCommand(@"
                INSERT INTO dbo.AuthAccount
                    (email, display_name, role, password_salt, password_hash, password_iterations, applicant_id, is_active)
                VALUES (@email, @name, 'Applicant', @salt, @hash, @iterations, @applicantId, 1);
                SELECT CAST(SCOPE_IDENTITY() AS bigint);", connection, transaction))
            {
                insertAccount.Parameters.AddWithValue("@email", cleanEmail);
                insertAccount.Parameters.AddWithValue("@name", cleanName);
                insertAccount.Parameters.AddWithValue("@salt", salt);
                insertAccount.Parameters.AddWithValue("@hash", passwordHash);
                insertAccount.Parameters.AddWithValue("@iterations", PasswordIterations);
                insertAccount.Parameters.AddWithValue("@applicantId", applicantId);
                long accountId = Convert.ToInt64(insertAccount.ExecuteScalar());
                new DatabaseRepository(_connectionString).AddApplicantRegistrationNotifications(connection, transaction, cleanName);
                transaction.Commit();
                DatabaseRepository.InvalidateApplicantCache();
                var account = new AuthenticatedAccount(accountId, cleanName, PortalRole.Applicant, applicantId);
                return new AccountRegistrationResult(PortalRole.Applicant, false, account);
            }
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            throw new InvalidOperationException("An account with this email address already exists.", ex);
        }
        catch (SqlException ex)
        {
            throw DatabaseError(ex);
        }
    }

    public void VerifyStaffAccount(string verificationCode)
    {
        if (string.IsNullOrWhiteSpace(verificationCode))
            throw new InvalidOperationException("Enter the verification code from your email.");
        byte[] verificationHash = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(verificationCode.Trim()));

        try
        {
            EnsureAuthSchema();
            using var connection = new SqlConnection(_connectionString);
            connection.Open();
            using var update = new SqlCommand(@"
                UPDATE account
                SET is_active = 1, reset_token_hash = NULL, reset_token_expires_at = NULL
                FROM dbo.AuthAccount AS account
                WHERE account.is_active = 0
                  AND account.reset_token_hash = @codeHash
                  AND account.reset_token_expires_at > SYSUTCDATETIME()
                  AND ((account.role = 'Admin' AND EXISTS (SELECT 1 FROM dbo.Admin a WHERE a.admin_id = account.staff_id AND a.is_active = 1))
                    OR (account.role = 'Moderator' AND EXISTS (SELECT 1 FROM dbo.Moderator m WHERE m.moderator_id = account.staff_id AND m.is_active = 1))
                    OR (account.role = 'Validator' AND EXISTS (SELECT 1 FROM dbo.Validator v WHERE v.validator_id = account.staff_id AND v.is_active = 1)));", connection);
            update.Parameters.AddWithValue("@codeHash", verificationHash);
            if (update.ExecuteNonQuery() != 1)
                throw new InvalidOperationException("This verification code is invalid, expired, or has already been used. Register again to request a new code.");
        }
        catch (SqlException ex)
        {
            throw DatabaseError(ex);
        }
    }

    public bool RequestPasswordReset(string email)
    {
        string cleanEmail = NormalizeEmail(email);
        ValidateEmail(cleanEmail);
        SmtpSettings smtp = SmtpSettings.Load();
        string token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        byte[] tokenHash = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token));

        try
        {
            EnsureAuthSchema();
            using var connection = new SqlConnection(_connectionString);
            connection.Open();
            long accountId;
            using (var findAccount = new SqlCommand(
                @"SELECT account_id FROM dbo.AuthAccount AS account
                  WHERE email = @email AND is_active = 1 AND
                    ((role = 'Applicant' AND EXISTS (SELECT 1 FROM dbo.Applicant a WHERE a.applicant_id = account.applicant_id)) OR
                     (role = 'Admin' AND EXISTS (SELECT 1 FROM dbo.Admin a WHERE a.admin_id = account.staff_id AND a.is_active = 1)) OR
                     (role = 'Moderator' AND EXISTS (SELECT 1 FROM dbo.Moderator m WHERE m.moderator_id = account.staff_id AND m.is_active = 1)) OR
                     (role = 'Validator' AND EXISTS (SELECT 1 FROM dbo.Validator v WHERE v.validator_id = account.staff_id AND v.is_active = 1));", connection))
            {
                findAccount.Parameters.AddWithValue("@email", cleanEmail);
                object? result = findAccount.ExecuteScalar();
                if (result is null || result == DBNull.Value)
                    return false;
                accountId = Convert.ToInt64(result);
            }

            using (var saveToken = new SqlCommand(@"
                UPDATE dbo.AuthAccount
                SET reset_token_hash = @tokenHash,
                    reset_token_expires_at = DATEADD(minute, @lifetime, SYSUTCDATETIME())
                WHERE account_id = @accountId AND is_active = 1;", connection))
            {
                saveToken.Parameters.AddWithValue("@tokenHash", tokenHash);
                saveToken.Parameters.AddWithValue("@lifetime", ResetTokenLifetimeMinutes);
                saveToken.Parameters.AddWithValue("@accountId", accountId);
                if (saveToken.ExecuteNonQuery() != 1)
                    return false;
            }

            try
            {
                smtp.SendResetCode(cleanEmail, token);
            }
            catch (SmtpException ex)
            {
                throw new InvalidOperationException("The password reset email could not be sent. Verify the configured SMTP settings and try again.", ex);
            }
            return true;
        }
        catch (SqlException ex)
        {
            throw DatabaseError(ex);
        }
    }

    public void ResetPassword(string token, string newPassword)
    {
        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("Enter the reset code from your email.");
        ValidatePassword(newPassword);

        byte[] tokenHash = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token.Trim()));
        byte[] salt = RandomNumberGenerator.GetBytes(PasswordSaltLength);
        byte[] passwordHash = Rfc2898DeriveBytes.Pbkdf2(newPassword, salt, PasswordIterations, HashAlgorithmName.SHA256, PasswordHashLength);

        try
        {
            EnsureAuthSchema();
            using var connection = new SqlConnection(_connectionString);
            connection.Open();
            using var transaction = connection.BeginTransaction();
            using var update = new SqlCommand(@"
                UPDATE dbo.AuthAccount
                SET password_salt = @salt,
                    password_hash = @hash,
                    password_iterations = @iterations,
                    reset_token_hash = NULL,
                    reset_token_expires_at = NULL
                WHERE reset_token_hash = @tokenHash
                  AND reset_token_expires_at > SYSUTCDATETIME()
                  AND is_active = 1;", connection, transaction);
            update.Parameters.AddWithValue("@salt", salt);
            update.Parameters.AddWithValue("@hash", passwordHash);
            update.Parameters.AddWithValue("@iterations", PasswordIterations);
            update.Parameters.AddWithValue("@tokenHash", tokenHash);
            if (update.ExecuteNonQuery() != 1)
                throw new InvalidOperationException("This reset code is invalid, expired, or has already been used. Request a new code.");
            transaction.Commit();
        }
        catch (SqlException ex)
        {
            throw DatabaseError(ex);
        }
    }

    public static bool IsValidPassword(string password)
    {
        return password.Length is >= 8 and <= 128 &&
               password.Any(char.IsUpper) && password.Any(char.IsLower) && password.Any(char.IsDigit);
    }

    private static void ValidatePassword(string password)
    {
        if (!IsValidPassword(password))
            throw new InvalidOperationException("Use at least 8 characters, including an uppercase letter, a lowercase letter, and a number.");
    }

    private static void ValidateNameAndEmail(string name, string email)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100)
            throw new InvalidOperationException("Enter a name between 1 and 100 characters.");
        ValidateEmail(email);
    }

    private static void ValidateEmail(string email)
    {
        try
        {
            var address = new MailAddress(email);
            if (!string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase) || email.Length > 254)
                throw new FormatException();
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("Enter a valid email address.");
        }
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static string CreateSecureCode()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private void EnsureAuthSchema()
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        using var command = new SqlCommand(@"
            IF OBJECT_ID(N'dbo.Applicant', N'U') IS NULL
                THROW 51000, 'The Applicant table is missing. Run the ScholarshipTrackerDB database script first.', 1;
            IF COL_LENGTH(N'dbo.Applicant', N'applicant_email') IS NULL
                ALTER TABLE dbo.Applicant ADD applicant_email varchar(254) NULL;
            IF OBJECT_ID(N'dbo.AuthAccount', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.AuthAccount (
                    account_id bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                    email varchar(254) NOT NULL,
                    display_name nvarchar(100) NOT NULL,
                    role varchar(20) NOT NULL,
                    password_salt varbinary(16) NOT NULL,
                    password_hash varbinary(32) NOT NULL,
                    password_iterations int NOT NULL,
                    applicant_id int NULL,
                    staff_id int NULL,
                    is_active bit NOT NULL CONSTRAINT DF_AuthAccount_IsActive DEFAULT 1,
                    reset_token_hash varbinary(32) NULL,
                    reset_token_expires_at datetime2(0) NULL,
                    CONSTRAINT CK_AuthAccount_Role CHECK (role IN ('Applicant', 'Validator', 'Moderator', 'Admin')),
                    CONSTRAINT FK_AuthAccount_Applicant FOREIGN KEY (applicant_id) REFERENCES dbo.Applicant(applicant_id)
                );
                CREATE UNIQUE INDEX UX_AuthAccount_Email ON dbo.AuthAccount(email);
                CREATE UNIQUE INDEX UX_AuthAccount_ApplicantId ON dbo.AuthAccount(applicant_id) WHERE applicant_id IS NOT NULL;
                CREATE UNIQUE INDEX UX_AuthAccount_StaffId ON dbo.AuthAccount(role, staff_id) WHERE staff_id IS NOT NULL;
            END;
            IF COL_LENGTH(N'dbo.AuthAccount', N'staff_id') IS NULL
                ALTER TABLE dbo.AuthAccount ADD staff_id int NULL;
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.AuthAccount') AND name = N'UX_AuthAccount_StaffId')
                CREATE UNIQUE INDEX UX_AuthAccount_StaffId ON dbo.AuthAccount(role, staff_id) WHERE staff_id IS NOT NULL;", connection);
        command.ExecuteNonQuery();
    }

    private static InvalidOperationException DatabaseError(SqlException ex)
    {
        if (ex.Number is 2601 or 2627)
            return new InvalidOperationException("An account with this email address already exists.", ex);
        if (ex.Number == 51000)
            return new InvalidOperationException("The authentication database is not initialized. Run the ScholarshipTrackerDB database script first.", ex);
        return new InvalidOperationException("The authentication database request failed. Check the SQL Server connection and database permissions, then try again.", ex);
    }

    private sealed record SmtpSettings(string Host, int Port, bool EnableSsl, string? UserName, string? Password, string FromAddress)
    {
        public static SmtpSettings Load()
        {
            string? host = Environment.GetEnvironmentVariable("SCHOLARSHIP_SMTP_HOST");
            int port = int.TryParse(Environment.GetEnvironmentVariable("SCHOLARSHIP_SMTP_PORT"), out int configuredPort) ? configuredPort : 587;
            bool enableSsl = !string.Equals(Environment.GetEnvironmentVariable("SCHOLARSHIP_SMTP_SSL"), "false", StringComparison.OrdinalIgnoreCase);
            string? userName = Environment.GetEnvironmentVariable("SCHOLARSHIP_SMTP_USERNAME");
            string? password = Environment.GetEnvironmentVariable("SCHOLARSHIP_SMTP_PASSWORD");
            string? from = Environment.GetEnvironmentVariable("SCHOLARSHIP_SMTP_FROM");

            string configPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            if (File.Exists(configPath))
            {
                try
                {
                    using var document = JsonDocument.Parse(File.ReadAllText(configPath));
                    if (document.RootElement.TryGetProperty("Smtp", out JsonElement smtp))
                    {
                        host ??= ReadString(smtp, "Host");
                        if (!int.TryParse(Environment.GetEnvironmentVariable("SCHOLARSHIP_SMTP_PORT"), out _)
                            && smtp.TryGetProperty("Port", out JsonElement configuredPortElement)
                            && configuredPortElement.TryGetInt32(out int appPort))
                            port = appPort;
                        if (Environment.GetEnvironmentVariable("SCHOLARSHIP_SMTP_SSL") is null
                            && smtp.TryGetProperty("EnableSsl", out JsonElement sslElement)
                            && (sslElement.ValueKind is JsonValueKind.True or JsonValueKind.False))
                            enableSsl = sslElement.GetBoolean();
                        userName ??= ReadString(smtp, "UserName");
                        password ??= ReadString(smtp, "Password");
                        from ??= ReadString(smtp, "FromAddress");
                    }
                }
                catch (JsonException ex)
                {
                    throw new InvalidOperationException("The SMTP configuration in appsettings.json is invalid.", ex);
                }
                catch (IOException ex)
                {
                    throw new InvalidOperationException("The SMTP configuration file could not be read.", ex);
                }
            }

            if (string.IsNullOrWhiteSpace(host) || port is < 1 or > 65535 || string.IsNullOrWhiteSpace(from))
                throw new InvalidOperationException("Password reset email is not configured. Set the SMTP settings described in README.md.");
            try
            {
                _ = new MailAddress(from);
            }
            catch (FormatException ex)
            {
                throw new InvalidOperationException("The configured SMTP sender address is invalid.", ex);
            }
            return new SmtpSettings(host, port, enableSsl, userName, password, from);
        }

        public void SendResetCode(string recipient, string token)
        {
            SendCode(recipient, "Scholarship Tracker password reset", "password reset", token);
        }

        public void SendStaffVerificationCode(string recipient, string token)
        {
            SendCode(recipient, "Scholarship Tracker staff account verification", "staff account verification", token);
        }

        private void SendCode(string recipient, string subject, string purpose, string token)
        {
            using var message = new MailMessage(FromAddress, recipient)
            {
                Subject = subject,
                Body = $"Your Scholarship Tracker {purpose} code is:\r\n\r\n{token}\r\n\r\nIt expires in {ResetTokenLifetimeMinutes} minutes and can only be used once. If you did not request this, ignore this email."
            };
            using var client = new SmtpClient(Host, Port)
            {
                EnableSsl = EnableSsl,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                Timeout = 15000
            };
            if (!string.IsNullOrWhiteSpace(UserName))
                client.Credentials = new NetworkCredential(UserName, Password);
            client.Send(message);
        }

        private static string? ReadString(JsonElement element, string propertyName)
        {
            return element.TryGetProperty(propertyName, out JsonElement value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }
    }
}
