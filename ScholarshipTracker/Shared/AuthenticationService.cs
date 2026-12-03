using System;
using System.Data;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace ScholarshipTracker.WinForms.Shared;

public sealed record AuthenticatedAccount(long AccountId, string DisplayName, PortalRole Role, int? ApplicantId);
public sealed record AccountRegistrationResult(PortalRole Role, bool RequiresEmailVerification, AuthenticatedAccount? Account = null);
public sealed record PasswordResetRequestResult(bool Accepted, string UserMessage, string? DevResetCodePath = null);

public sealed class AuthenticationService
{
    private const int PasswordIterations = 600_000;
    private const int ResetTokenLifetimeMinutes = 15;
    private const int MaxResetFailedAttempts = 5;
    private const int ResetLockoutMinutes = 15;
    private const int PasswordSaltLength = 16;
    private const int PasswordHashLength = 32;
    private readonly string _connectionString;

    public AuthenticationService(string? connectionString = null)
    {
        _connectionString = connectionString ?? new DatabaseRepository().ConnectionString;
    }

    public AuthenticatedAccount Authenticate(string emailOrName, string password)
    {
        string cleanIdentity = InputSanitizer.SanitizePlainText(emailOrName, 254);
        if (string.IsNullOrWhiteSpace(cleanIdentity) || string.IsNullOrEmpty(password))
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
            var pIdentity = command.Parameters.Add("@identity", SqlDbType.NVarChar, 254);
            pIdentity.Value = NormalizeEmail(cleanIdentity);

            using var reader = command.ExecuteReader();
            if (!reader.Read())
                throw new InvalidOperationException("The email/name or password is incorrect.");
            long accountId = reader.GetInt64(0);
            string displayName = InputSanitizer.SanitizePlainText(reader.GetString(1), 100);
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
        string cleanName = InputSanitizer.SanitizePlainText(name, 100);
        string cleanEmail = NormalizeEmail(InputSanitizer.SanitizeEmail(email));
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
                findStaff.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = cleanEmail;
                findStaff.Parameters.Add("@name", SqlDbType.NVarChar, 100).Value = cleanName;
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
                duplicateCheck.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = cleanEmail;
                if (Convert.ToInt32(duplicateCheck.ExecuteScalar()) != 0)
                    throw new InvalidOperationException("An account with this email address already exists.");
            }

            if (staffRole.HasValue)
            {
                string verificationCode = CreateSecureCode();
                byte[] verificationHash = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(verificationCode));
                using (var insertStaffAccount = new SqlCommand(@"
                    INSERT INTO dbo.AuthAccount
                        (email, display_name, role, password_salt, password_hash, password_iterations, staff_id,
                         is_active, reset_token_hash, reset_token_expires_at, failed_reset_attempts, reset_locked_until)
                    VALUES (@email, @name, @role, @salt, @hash, @iterations, @staffId, 0, @codeHash,
                            DATEADD(minute, @lifetime, SYSUTCDATETIME()), 0, NULL);", connection, transaction))
                {
                    insertStaffAccount.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = cleanEmail;
                    insertStaffAccount.Parameters.Add("@name", SqlDbType.NVarChar, 100).Value = cleanName;
                    insertStaffAccount.Parameters.Add("@role", SqlDbType.VarChar, 20).Value = staffRole.Value.ToString();
                    insertStaffAccount.Parameters.Add("@salt", SqlDbType.VarBinary, PasswordSaltLength).Value = salt;
                    insertStaffAccount.Parameters.Add("@hash", SqlDbType.VarBinary, PasswordHashLength).Value = passwordHash;
                    insertStaffAccount.Parameters.Add("@iterations", SqlDbType.Int).Value = PasswordIterations;
                    insertStaffAccount.Parameters.Add("@staffId", SqlDbType.Int).Value = staffId;
                    insertStaffAccount.Parameters.Add("@codeHash", SqlDbType.VarBinary, 32).Value = verificationHash;
                    insertStaffAccount.Parameters.Add("@lifetime", SqlDbType.Int).Value = ResetTokenLifetimeMinutes;
                    insertStaffAccount.ExecuteNonQuery();
                }

                if (SmtpSettings.TryLoad(out SmtpSettings? smtp) && smtp is not null)
                {
                    try
                    {
                        smtp.SendStaffVerificationCode(cleanEmail, verificationCode);
                    }
                    catch (SmtpException ex)
                    {
                        throw new InvalidOperationException("The staff verification email could not be sent. Verify the configured SMTP settings and try again.", ex);
                    }
                }
                else if (SmtpSettings.IsLocalDevResetAllowed())
                {
                    SmtpSettings.WriteLocalDevCode("staff-verification", cleanEmail, verificationCode);
                }
                else
                {
                    throw new InvalidOperationException("Staff verification email is not configured. Set SMTP settings in appsettings.json or environment variables.");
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
                staffEmailCheck.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = cleanEmail;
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
                insertApplicant.Parameters.Add("@name", SqlDbType.VarChar, 100).Value = cleanName;
                insertApplicant.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = cleanEmail;
                applicantId = Convert.ToInt32(insertApplicant.ExecuteScalar());
            }

            using (var insertAccount = new SqlCommand(@"
                INSERT INTO dbo.AuthAccount
                    (email, display_name, role, password_salt, password_hash, password_iterations, applicant_id, is_active)
                VALUES (@email, @name, 'Applicant', @salt, @hash, @iterations, @applicantId, 1);
                SELECT CAST(SCOPE_IDENTITY() AS bigint);", connection, transaction))
            {
                insertAccount.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = cleanEmail;
                insertAccount.Parameters.Add("@name", SqlDbType.NVarChar, 100).Value = cleanName;
                insertAccount.Parameters.Add("@salt", SqlDbType.VarBinary, PasswordSaltLength).Value = salt;
                insertAccount.Parameters.Add("@hash", SqlDbType.VarBinary, PasswordHashLength).Value = passwordHash;
                insertAccount.Parameters.Add("@iterations", SqlDbType.Int).Value = PasswordIterations;
                insertAccount.Parameters.Add("@applicantId", SqlDbType.Int).Value = applicantId;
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
        string cleanCode = InputSanitizer.SanitizePlainText(verificationCode, 128);
        if (string.IsNullOrWhiteSpace(cleanCode))
            throw new InvalidOperationException("Enter the verification code from your email.");
        byte[] verificationHash = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(cleanCode));

        try
        {
            EnsureAuthSchema();
            using var connection = new SqlConnection(_connectionString);
            connection.Open();
            using var update = new SqlCommand(@"
                UPDATE account
                SET is_active = 1, reset_token_hash = NULL, reset_token_expires_at = NULL, failed_reset_attempts = 0, reset_locked_until = NULL
                FROM dbo.AuthAccount AS account
                WHERE account.is_active = 0
                  AND account.reset_token_hash = @codeHash
                  AND account.reset_token_expires_at > SYSUTCDATETIME()
                  AND ((account.role = 'Admin' AND EXISTS (SELECT 1 FROM dbo.Admin a WHERE a.admin_id = account.staff_id AND a.is_active = 1))
                    OR (account.role = 'Moderator' AND EXISTS (SELECT 1 FROM dbo.Moderator m WHERE m.moderator_id = account.staff_id AND m.is_active = 1))
                    OR (account.role = 'Validator' AND EXISTS (SELECT 1 FROM dbo.Validator v WHERE v.validator_id = account.staff_id AND v.is_active = 1)));", connection);
            update.Parameters.Add("@codeHash", SqlDbType.VarBinary, 32).Value = verificationHash;
            if (update.ExecuteNonQuery() != 1)
                throw new InvalidOperationException("This verification code is invalid, expired, or has already been used. Register again to request a new code.");
        }
        catch (SqlException ex)
        {
            throw DatabaseError(ex);
        }
    }

    /// <summary>
    /// Initiates a hardened password reset with anti-enumeration behavior, lockout checks,
    /// high-entropy single-use SHA-256 hashed tokens, and SMTP or local-dev delivery.
    /// </summary>
    public PasswordResetRequestResult RequestPasswordReset(string email)
    {
        string cleanEmail = NormalizeEmail(InputSanitizer.SanitizeEmail(email));
        ValidateEmail(cleanEmail);

        bool hasSmtp = SmtpSettings.TryLoad(out SmtpSettings? smtp);
        bool allowLocalDev = SmtpSettings.IsLocalDevResetAllowed();
        if (!hasSmtp && !allowLocalDev)
            throw new InvalidOperationException("Password reset email is not configured. Configure SMTP or enable Security.AllowLocalDevReset in appsettings.json.");

        string token = CreateSecureCode();
        byte[] tokenHash = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token));
        const string genericConfirmation = "If an active account matches that email address, a one-time reset code has been issued (valid for 15 minutes).";

        try
        {
            EnsureAuthSchema();
            using var connection = new SqlConnection(_connectionString);
            connection.Open();
            long accountId;
            DateTime? lockedUntil;
            using (var findAccount = new SqlCommand(
                @"SELECT account_id, reset_locked_until FROM dbo.AuthAccount AS account
                  WHERE email = @email AND is_active = 1 AND
                    ((role = 'Applicant' AND EXISTS (SELECT 1 FROM dbo.Applicant a WHERE a.applicant_id = account.applicant_id)) OR
                     (role = 'Admin' AND EXISTS (SELECT 1 FROM dbo.Admin a WHERE a.admin_id = account.staff_id AND a.is_active = 1)) OR
                     (role = 'Moderator' AND EXISTS (SELECT 1 FROM dbo.Moderator m WHERE m.moderator_id = account.staff_id AND m.is_active = 1)) OR
                     (role = 'Validator' AND EXISTS (SELECT 1 FROM dbo.Validator v WHERE v.validator_id = account.staff_id AND v.is_active = 1)));", connection))
            {
                findAccount.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = cleanEmail;
                using var rdr = findAccount.ExecuteReader();
                if (!rdr.Read())
                {
                    // Anti-enumeration: do not reveal whether the email exists
                    return new PasswordResetRequestResult(true, genericConfirmation);
                }
                accountId = rdr.GetInt64(0);
                lockedUntil = rdr.IsDBNull(1) ? null : rdr.GetDateTime(1);
            }

            if (lockedUntil.HasValue && lockedUntil.Value > DateTime.UtcNow)
            {
                throw new InvalidOperationException("Too many failed reset attempts for this account. Please wait 15 minutes before requesting another code.");
            }

            using (var saveToken = new SqlCommand(@"
                UPDATE dbo.AuthAccount
                SET reset_token_hash = @tokenHash,
                    reset_token_expires_at = DATEADD(minute, @lifetime, SYSUTCDATETIME()),
                    failed_reset_attempts = 0,
                    reset_locked_until = NULL
                WHERE account_id = @accountId AND is_active = 1;", connection))
            {
                saveToken.Parameters.Add("@tokenHash", SqlDbType.VarBinary, 32).Value = tokenHash;
                saveToken.Parameters.Add("@lifetime", SqlDbType.Int).Value = ResetTokenLifetimeMinutes;
                saveToken.Parameters.Add("@accountId", SqlDbType.BigInt).Value = accountId;
                if (saveToken.ExecuteNonQuery() != 1)
                    return new PasswordResetRequestResult(true, genericConfirmation);
            }

            if (hasSmtp && smtp is not null)
            {
                try
                {
                    smtp.SendResetCode(cleanEmail, token);
                    return new PasswordResetRequestResult(true, genericConfirmation);
                }
                catch (SmtpException ex)
                {
                    throw new InvalidOperationException("The password reset email could not be sent. Verify the configured SMTP settings and try again.", ex);
                }
            }

            string devPath = SmtpSettings.WriteLocalDevCode("password-reset", cleanEmail, token);
            return new PasswordResetRequestResult(
                true,
                $"Local dev reset code generated (valid 15 min) and saved to:\n{devPath}",
                devPath);
        }
        catch (SqlException ex)
        {
            throw DatabaseError(ex);
        }
    }

    /// <summary>
    /// Validates the reset code against the registered email, enforces brute-force attempt limits,
    /// prevents password reuse, and atomically updates the PBKDF2 password hash.
    /// </summary>
    public void ResetPassword(string email, string token, string newPassword)
    {
        string cleanEmail = NormalizeEmail(InputSanitizer.SanitizeEmail(email));
        ValidateEmail(cleanEmail);

        string cleanToken = InputSanitizer.SanitizePlainText(token, 128);
        if (string.IsNullOrWhiteSpace(cleanToken))
            throw new InvalidOperationException("Enter the reset code sent to your email.");
        ValidatePassword(newPassword);

        byte[] submittedHash = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(cleanToken));

        try
        {
            EnsureAuthSchema();
            using var connection = new SqlConnection(_connectionString);
            connection.Open();
            using var transaction = connection.BeginTransaction();

            long accountId;
            byte[]? storedTokenHash;
            DateTime? tokenExpiresAt;
            int failedAttempts;
            DateTime? lockedUntil;
            byte[] currentSalt;
            byte[] currentHash;
            int currentIterations;

            using (var selectCmd = new SqlCommand(@"
                SELECT account_id, reset_token_hash, reset_token_expires_at,
                       ISNULL(failed_reset_attempts, 0), reset_locked_until,
                       password_salt, password_hash, password_iterations
                FROM dbo.AuthAccount WITH (UPDLOCK, ROWLOCK)
                WHERE email = @email AND is_active = 1;", connection, transaction))
            {
                selectCmd.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = cleanEmail;
                using var rdr = selectCmd.ExecuteReader();
                if (!rdr.Read())
                {
                    transaction.Commit();
                    throw new InvalidOperationException("The email address or reset code is invalid or expired.");
                }
                accountId = rdr.GetInt64(0);
                storedTokenHash = rdr.IsDBNull(1) ? null : (byte[])rdr[1];
                tokenExpiresAt = rdr.IsDBNull(2) ? null : rdr.GetDateTime(2);
                failedAttempts = rdr.GetInt32(3);
                lockedUntil = rdr.IsDBNull(4) ? null : rdr.GetDateTime(4);
                currentSalt = (byte[])rdr[5];
                currentHash = (byte[])rdr[6];
                currentIterations = rdr.GetInt32(7);
            }

            if (lockedUntil.HasValue && lockedUntil.Value > DateTime.UtcNow)
            {
                transaction.Commit();
                throw new InvalidOperationException("Password reset is temporarily locked due to too many failed attempts. Try again in 15 minutes.");
            }

            bool tokenValid = storedTokenHash is not null &&
                              storedTokenHash.Length == 32 &&
                              tokenExpiresAt.HasValue &&
                              tokenExpiresAt.Value > DateTime.UtcNow &&
                              CryptographicOperations.FixedTimeEquals(submittedHash, storedTokenHash);

            if (!tokenValid)
            {
                int nextFailed = failedAttempts + 1;
                bool shouldLock = nextFailed >= MaxResetFailedAttempts;
                using var failCmd = new SqlCommand(@"
                    UPDATE dbo.AuthAccount
                    SET failed_reset_attempts = @failed,
                        reset_locked_until = CASE WHEN @lock = 1 THEN DATEADD(minute, @lockMins, SYSUTCDATETIME()) ELSE reset_locked_until END,
                        reset_token_hash = CASE WHEN @lock = 1 THEN NULL ELSE reset_token_hash END,
                        reset_token_expires_at = CASE WHEN @lock = 1 THEN NULL ELSE reset_token_expires_at END
                    WHERE account_id = @accountId;", connection, transaction);
                failCmd.Parameters.Add("@failed", SqlDbType.Int).Value = nextFailed;
                failCmd.Parameters.Add("@lock", SqlDbType.Bit).Value = shouldLock ? 1 : 0;
                failCmd.Parameters.Add("@lockMins", SqlDbType.Int).Value = ResetLockoutMinutes;
                failCmd.Parameters.Add("@accountId", SqlDbType.BigInt).Value = accountId;
                failCmd.ExecuteNonQuery();
                transaction.Commit();

                if (shouldLock)
                    throw new InvalidOperationException("Too many invalid reset codes. This reset token has been revoked and locked for 15 minutes.");
                throw new InvalidOperationException($"Invalid or expired reset code. ({MaxResetFailedAttempts - nextFailed} attempt(s) remaining before lockout.)");
            }

            // Prevent reusing the existing password
            if (currentSalt.Length == PasswordSaltLength && currentHash.Length == PasswordHashLength && currentIterations >= 100_000)
            {
                byte[] candidateAgainstOld = Rfc2898DeriveBytes.Pbkdf2(newPassword, currentSalt, currentIterations, HashAlgorithmName.SHA256, PasswordHashLength);
                if (CryptographicOperations.FixedTimeEquals(candidateAgainstOld, currentHash))
                {
                    transaction.Commit();
                    throw new InvalidOperationException("Your new password must be different from your current password.");
                }
            }

            byte[] newSalt = RandomNumberGenerator.GetBytes(PasswordSaltLength);
            byte[] newHash = Rfc2898DeriveBytes.Pbkdf2(newPassword, newSalt, PasswordIterations, HashAlgorithmName.SHA256, PasswordHashLength);

            using var update = new SqlCommand(@"
                UPDATE dbo.AuthAccount
                SET password_salt = @salt,
                    password_hash = @hash,
                    password_iterations = @iterations,
                    reset_token_hash = NULL,
                    reset_token_expires_at = NULL,
                    failed_reset_attempts = 0,
                    reset_locked_until = NULL
                WHERE account_id = @accountId AND is_active = 1;", connection, transaction);
            update.Parameters.Add("@salt", SqlDbType.VarBinary, PasswordSaltLength).Value = newSalt;
            update.Parameters.Add("@hash", SqlDbType.VarBinary, PasswordHashLength).Value = newHash;
            update.Parameters.Add("@iterations", SqlDbType.Int).Value = PasswordIterations;
            update.Parameters.Add("@accountId", SqlDbType.BigInt).Value = accountId;
            if (update.ExecuteNonQuery() != 1)
                throw new InvalidOperationException("Unable to update password. Please request a new reset code.");
            transaction.Commit();
        }
        catch (SqlException ex)
        {
            throw DatabaseError(ex);
        }
    }

    public static bool IsValidPassword(string password)
    {
        return password.Length is >= 10 and <= 128 &&
               password.Any(char.IsUpper) &&
               password.Any(char.IsLower) &&
               password.Any(char.IsDigit) &&
               password.Any(ch => !char.IsLetterOrDigit(ch));
    }

    private static void ValidatePassword(string password)
    {
        if (!IsValidPassword(password))
            throw new InvalidOperationException("Use 10–128 characters with at least one uppercase letter, lowercase letter, number, and special symbol (e.g., !@#$%).");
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

    /// <summary>
    /// Auto-provisions core tables and security columns on an empty or partially initialized SQL Server database
    /// so registration and login work out-of-the-box without manual script crashes.
    /// </summary>
    public void EnsureAuthSchema()
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();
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
            IF COL_LENGTH(N'dbo.Applicant', N'applicant_email') IS NULL
                ALTER TABLE dbo.Applicant ADD applicant_email varchar(254) NULL;

            IF OBJECT_ID(N'dbo.Admin', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Admin (
                    admin_id     int IDENTITY(1, 1) PRIMARY KEY,
                    username     varchar(100) NOT NULL UNIQUE,
                    admin_email  varchar(150) NOT NULL UNIQUE,
                    is_active    bit NOT NULL DEFAULT 1
                );
            END;

            IF OBJECT_ID(N'dbo.Moderator', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Moderator (
                    moderator_id     int IDENTITY(1, 1) PRIMARY KEY,
                    username         varchar(100) NOT NULL UNIQUE,
                    moderator_email  varchar(150) NOT NULL UNIQUE,
                    is_active        bit NOT NULL DEFAULT 1
                );
            END;

            IF OBJECT_ID(N'dbo.Validator', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Validator (
                    validator_id     int IDENTITY(1, 1) PRIMARY KEY,
                    username         varchar(100) NOT NULL UNIQUE,
                    validator_email  varchar(150) NOT NULL UNIQUE,
                    is_active        bit NOT NULL DEFAULT 1
                );
            END;

            IF OBJECT_ID(N'dbo.AuthAccount', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.AuthAccount (
                    account_id               bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                    email                    varchar(254) NOT NULL,
                    display_name             nvarchar(100) NOT NULL,
                    role                     varchar(20) NOT NULL,
                    password_salt            varbinary(16) NOT NULL,
                    password_hash            varbinary(32) NOT NULL,
                    password_iterations      int NOT NULL,
                    applicant_id             int NULL,
                    staff_id                 int NULL,
                    is_active                bit NOT NULL CONSTRAINT DF_AuthAccount_IsActive DEFAULT 1,
                    reset_token_hash         varbinary(32) NULL,
                    reset_token_expires_at   datetime2(0) NULL,
                    failed_reset_attempts    int NOT NULL CONSTRAINT DF_AuthAccount_FailedReset DEFAULT 0,
                    reset_locked_until       datetime2(0) NULL,
                    CONSTRAINT CK_AuthAccount_Role CHECK (role IN ('Applicant', 'Validator', 'Moderator', 'Admin')),
                    CONSTRAINT FK_AuthAccount_Applicant FOREIGN KEY (applicant_id) REFERENCES dbo.Applicant(applicant_id)
                );
                CREATE UNIQUE INDEX UX_AuthAccount_Email ON dbo.AuthAccount(email);
                CREATE UNIQUE INDEX UX_AuthAccount_ApplicantId ON dbo.AuthAccount(applicant_id) WHERE applicant_id IS NOT NULL;
                CREATE UNIQUE INDEX UX_AuthAccount_StaffId ON dbo.AuthAccount(role, staff_id) WHERE staff_id IS NOT NULL;
            END;

            IF COL_LENGTH(N'dbo.AuthAccount', N'staff_id') IS NULL
                ALTER TABLE dbo.AuthAccount ADD staff_id int NULL;
            IF COL_LENGTH(N'dbo.AuthAccount', N'failed_reset_attempts') IS NULL
                ALTER TABLE dbo.AuthAccount ADD failed_reset_attempts int NOT NULL CONSTRAINT DF_AuthAccount_FailedReset2 DEFAULT 0;
            IF COL_LENGTH(N'dbo.AuthAccount', N'reset_locked_until') IS NULL
                ALTER TABLE dbo.AuthAccount ADD reset_locked_until datetime2(0) NULL;
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.AuthAccount') AND name = N'UX_AuthAccount_StaffId')
                CREATE UNIQUE INDEX UX_AuthAccount_StaffId ON dbo.AuthAccount(role, staff_id) WHERE staff_id IS NOT NULL;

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
                    description         varchar(1000) NULL,
                    scholarship_status  varchar(20) NULL,
                    requirements        varchar(1000) NULL
                );
            END;
            IF COL_LENGTH(N'dbo.Scholarship', N'category') IS NULL
                ALTER TABLE dbo.Scholarship ADD category varchar(100) NULL;
            IF COL_LENGTH(N'dbo.Scholarship', N'amount') IS NULL
                ALTER TABLE dbo.Scholarship ADD amount decimal(12, 2) NULL;
            IF COL_LENGTH(N'dbo.Scholarship', N'description') IS NULL
                ALTER TABLE dbo.Scholarship ADD description varchar(1000) NULL;
            IF COL_LENGTH(N'dbo.Scholarship', N'scholarship_status') IS NULL
                ALTER TABLE dbo.Scholarship ADD scholarship_status varchar(20) NULL;
            IF COL_LENGTH(N'dbo.Scholarship', N'requirements') IS NULL
                ALTER TABLE dbo.Scholarship ADD requirements varchar(1000) NULL;

            EXEC(N'
                IF NOT EXISTS (SELECT 1 FROM dbo.Scholarship)
                BEGIN
                    INSERT INTO dbo.Scholarship (scholarship_name, sponsor, category, amount, eligibility, deadline, description)
                    VALUES
                        (''Academic Excellence Merit Grant'', ''CHED / National Merit Board'', ''Merit-Based'', 35000.00, ''Minimum GPA of 1.75 (lower is better), full-time undergraduate enrollment.'', DATEADD(day, 45, CAST(GETDATE() AS date)), ''Supports high-achieving undergraduate students demonstrating consistent academic excellence.''),
                        (''STEM & Information Technology Innovation Scholarship'', ''DOST-SEI Partner Foundation'', ''STEM & IT'', 45000.00, ''Minimum GPA of 2.00 (lower is better), enrolled in IT, CS, or Engineering.'', DATEADD(day, 60, CAST(GETDATE() AS date)), ''Provides tuition and research stipend for students pursuing technology and computing degrees.''),
                        (''Community Leadership & Need-Based Assistance'', ''Valenzuela Civic Education Trust'', ''Need-Based'', 25000.00, ''Minimum GPA of 2.50 (lower is better), demonstrated financial need and community service.'', DATEADD(day, 30, CAST(GETDATE() AS date)), ''Financial grant helping dedicated students complete their college degree.'');
                END;
            ');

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
                  AND t.name IN (N'varchar', N'char') AND c.max_length < 64
            )
                EXEC(N'ALTER TABLE dbo.Application ALTER COLUMN application_code varchar(64) NULL;');
            IF EXISTS (
                SELECT 1 FROM sys.columns c
                INNER JOIN sys.types t ON t.user_type_id = c.user_type_id
                WHERE c.object_id = OBJECT_ID(N'dbo.Application')
                  AND c.name = N'application_code'
                  AND t.name IN (N'nvarchar', N'nchar') AND c.max_length < 128
            )
                EXEC(N'ALTER TABLE dbo.Application ALTER COLUMN application_code nvarchar(64) NULL;');
            IF COL_LENGTH(N'dbo.Application', N'submission_date') IS NULL
                ALTER TABLE dbo.Application ADD submission_date date NULL CONSTRAINT DF_Application_SubmissionDateAuth DEFAULT (CAST(GETDATE() AS date));
            IF COL_LENGTH(N'dbo.Application', N'application_status') IS NULL
                ALTER TABLE dbo.Application ADD application_status varchar(50) NULL CONSTRAINT DF_Application_StatusAuth DEFAULT ('Pending');
            IF COL_LENGTH(N'dbo.Application', N'remarks') IS NULL
                ALTER TABLE dbo.Application ADD remarks varchar(500) NULL;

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
            END;", connection);
        command.ExecuteNonQuery();
        EnsureDefaultQaAccounts(connection);
    }

    private static void EnsureDefaultQaAccounts(SqlConnection connection)
    {
        var qaUsers = new (string Name, string Email, string Password, PortalRole Role)[]
        {
            ("Test Applicant", "applicant.test@example.com", "Test2026!", PortalRole.Applicant),
            ("Chantelle Marie", "validator.test@example.com", "Validator2026!", PortalRole.Validator),
            ("Marie Chantelle", "moderator.test@example.com", "Moderator2026!", PortalRole.Moderator),
            ("Admin Marie", "admin.test@example.com", "Admin2026!", PortalRole.Admin)
        };

        foreach (var (name, email, password, role) in qaUsers)
        {
            string normalizedEmail = email.Trim().ToLowerInvariant();
            byte[] salt = RandomNumberGenerator.GetBytes(PasswordSaltLength);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, PasswordIterations, HashAlgorithmName.SHA256, PasswordHashLength);

            if (role == PortalRole.Applicant)
            {
                using var cmd = new SqlCommand(@"
                    DECLARE @appId int;
                    SELECT TOP 1 @appId = applicant_id FROM dbo.Applicant WHERE LOWER(applicant_email) = @email;
                    IF @appId IS NULL
                    BEGIN
                        INSERT INTO dbo.Applicant
                            (applicant_name, applicant_age, applicant_contact_info, applicant_email, applicant_program, applicant_gpa, current_school, family_background)
                        VALUES (@name, 20, '09170000001', @email, 'BS Information Technology', 1.50, 'Pamantasan ng Lungsod ng Valenzuela', 'QA Test Account');
                        SET @appId = SCOPE_IDENTITY();
                    END
                    ELSE
                    BEGIN
                        UPDATE dbo.Applicant
                        SET applicant_gpa = ISNULL(applicant_gpa, 1.50),
                            applicant_program = ISNULL(applicant_program, 'BS Information Technology'),
                            current_school = ISNULL(current_school, 'Pamantasan ng Lungsod ng Valenzuela')
                        WHERE applicant_id = @appId;
                    END

                    IF NOT EXISTS (SELECT 1 FROM dbo.AuthAccount WHERE email = @email)
                    BEGIN
                        INSERT INTO dbo.AuthAccount
                            (email, display_name, role, password_salt, password_hash, password_iterations, applicant_id, is_active)
                        VALUES (@email, @name, 'Applicant', @salt, @hash, @iterations, @appId, 1);
                    END
                    ELSE
                    BEGIN
                        UPDATE dbo.AuthAccount
                        SET display_name = @name, role = 'Applicant', applicant_id = @appId, is_active = 1
                        WHERE email = @email;
                    END;", connection);
                cmd.Parameters.Add("@name", SqlDbType.NVarChar, 100).Value = name;
                cmd.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = normalizedEmail;
                cmd.Parameters.Add("@salt", SqlDbType.VarBinary, PasswordSaltLength).Value = salt;
                cmd.Parameters.Add("@hash", SqlDbType.VarBinary, PasswordHashLength).Value = hash;
                cmd.Parameters.Add("@iterations", SqlDbType.Int).Value = PasswordIterations;
                cmd.ExecuteNonQuery();
            }
            else
            {
                (string table, string idCol, string emailCol) = role switch
                {
                    PortalRole.Validator => ("dbo.Validator", "validator_id", "validator_email"),
                    PortalRole.Moderator => ("dbo.Moderator", "moderator_id", "moderator_email"),
                    _ => ("dbo.Admin", "admin_id", "admin_email")
                };

                using var cmd = new SqlCommand($@"
                    DECLARE @staffId int;
                    SELECT TOP 1 @staffId = {idCol} FROM {table} WHERE LOWER({emailCol}) = @email OR LOWER(username) = LOWER(@name);
                    IF @staffId IS NULL
                    BEGIN
                        INSERT INTO {table} (username, {emailCol}, is_active) VALUES (@name, @email, 1);
                        SET @staffId = SCOPE_IDENTITY();
                    END
                    ELSE
                    BEGIN
                        UPDATE {table} SET username = @name, {emailCol} = @email, is_active = 1 WHERE {idCol} = @staffId;
                    END

                    IF NOT EXISTS (SELECT 1 FROM dbo.AuthAccount WHERE email = @email)
                    BEGIN
                        INSERT INTO dbo.AuthAccount
                            (email, display_name, role, password_salt, password_hash, password_iterations, staff_id, is_active)
                        VALUES (@email, @name, @role, @salt, @hash, @iterations, @staffId, 1);
                    END
                    ELSE
                    BEGIN
                        UPDATE dbo.AuthAccount
                        SET display_name = @name, role = @role, staff_id = @staffId, is_active = 1
                        WHERE email = @email;
                    END;", connection);
                cmd.Parameters.Add("@name", SqlDbType.NVarChar, 100).Value = name;
                cmd.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = normalizedEmail;
                cmd.Parameters.Add("@role", SqlDbType.VarChar, 20).Value = role.ToString();
                cmd.Parameters.Add("@salt", SqlDbType.VarBinary, PasswordSaltLength).Value = salt;
                cmd.Parameters.Add("@hash", SqlDbType.VarBinary, PasswordHashLength).Value = hash;
                cmd.Parameters.Add("@iterations", SqlDbType.Int).Value = PasswordIterations;
                cmd.ExecuteNonQuery();
            }
        }
    }


    private static InvalidOperationException DatabaseError(SqlException ex)
    {
        if (ex.Number is 2601 or 2627)
            return new InvalidOperationException("An account with this email address already exists.", ex);
        return new InvalidOperationException("Could not connect to SQL Server. Click 'Configure DB' on the portal screen to verify your server instance.", ex);
    }

    private sealed record SmtpSettings(string Host, int Port, bool EnableSsl, string? UserName, string? Password, string FromAddress)
    {
        public static bool IsLocalDevResetAllowed()
        {
            string? envVal = Environment.GetEnvironmentVariable("SCHOLARSHIP_ALLOW_LOCAL_DEV_RESET");
            if (!string.IsNullOrWhiteSpace(envVal))
                return string.Equals(envVal, "true", StringComparison.OrdinalIgnoreCase);

            try
            {
                string configPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
                if (File.Exists(configPath))
                {
                    using var document = JsonDocument.Parse(File.ReadAllText(configPath));
                    if (document.RootElement.TryGetProperty("Security", out JsonElement sec) &&
                        sec.TryGetProperty("AllowLocalDevReset", out JsonElement allow) &&
                        (allow.ValueKind is JsonValueKind.True or JsonValueKind.False))
                    {
                        return allow.GetBoolean();
                    }
                }
            }
            catch { }
            return true;
        }

        public static string WriteLocalDevCode(string purpose, string email, string token)
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ScholarshipTracker");
            Directory.CreateDirectory(dir);
            string filePath = Path.Combine(dir, $"dev_{purpose}_code.txt");
            string content =
                $"Purpose: {purpose}{Environment.NewLine}" +
                $"Email: {email}{Environment.NewLine}" +
                $"Generated (UTC): {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}{Environment.NewLine}" +
                $"Expires in: {ResetTokenLifetimeMinutes} minutes{Environment.NewLine}" +
                $"One-Time Code: {token}{Environment.NewLine}";
            File.WriteAllText(filePath, content);
            return filePath;
        }

        public static bool TryLoad(out SmtpSettings? settings)
        {
            settings = null;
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
                catch
                {
                    return false;
                }
            }

            if (string.IsNullOrWhiteSpace(host) || port is < 1 or > 65535 || string.IsNullOrWhiteSpace(from))
                return false;

            try
            {
                _ = new MailAddress(from);
            }
            catch (FormatException)
            {
                return false;
            }

            settings = new SmtpSettings(host, port, enableSsl, userName, password, from);
            return true;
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
