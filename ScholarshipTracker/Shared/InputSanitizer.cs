using System;
using System.Net;
using System.Text.RegularExpressions;

namespace ScholarshipTracker.WinForms.Shared;

/// <summary>
/// Provides centralized input sanitization and encoding to prevent Cross-Site Scripting (XSS),
/// HTML/script injection, and unsafe control characters across UI, exports, and database persistence.
/// </summary>
public static partial class InputSanitizer
{
    [GeneratedRegex(@"<\s*/?\s*(script|iframe|object|embed|form|style|link|meta|base|svg|math)\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex DangerousTagRegex();

    [GeneratedRegex(@"\bon\w+\s*=", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex InlineEventHandlerRegex();

    [GeneratedRegex(@"(javascript|vbscript|data\s*:\s*text/html)\s*:", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex DangerousUriSchemeRegex();

    [GeneratedRegex(@"[\x00-\x08\x0B\x0C\x0E-\x1F\x7F]", RegexOptions.Compiled)]
    private static partial Regex ControlCharRegex();

    /// <summary>
    /// Strips dangerous HTML/script payloads, inline event handlers, dangerous URI schemes,
    /// and ASCII control characters while preserving normal punctuation and Unicode characters.
    /// </summary>
    public static string SanitizePlainText(string? input, int maxLength = 1000)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        string cleaned = ControlCharRegex().Replace(input.Trim(), string.Empty);
        cleaned = DangerousTagRegex().Replace(cleaned, string.Empty);
        cleaned = InlineEventHandlerRegex().Replace(cleaned, string.Empty);
        cleaned = DangerousUriSchemeRegex().Replace(cleaned, string.Empty);

        // Strip any remaining angle-bracket HTML tags to prevent markup injection
        cleaned = Regex.Replace(cleaned, @"<[^>]+>", string.Empty);

        if (maxLength > 0 && cleaned.Length > maxLength)
            cleaned = cleaned[..maxLength];

        return cleaned.Trim();
    }

    /// <summary>
    /// Sanitizes plain text and HTML-encodes it for safe rendering in HTML reports or WebView contexts.
    /// </summary>
    public static string EncodeForHtml(string? input, int maxLength = 2000)
    {
        string sanitized = SanitizePlainText(input, maxLength);
        return WebUtility.HtmlEncode(sanitized);
    }

    /// <summary>
    /// Validates and sanitizes an email address.
    /// </summary>
    public static string SanitizeEmail(string? email)
    {
        string cleaned = SanitizePlainText(email, 254).ToLowerInvariant();
        return cleaned;
    }

    /// <summary>
    /// Validates that a file name contains no path traversal or script payloads.
    /// </summary>
    public static string SanitizeFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return "document.bin";

        string nameOnly = System.IO.Path.GetFileName(fileName);
        string cleaned = SanitizePlainText(nameOnly, 255);
        foreach (char invalid in System.IO.Path.GetInvalidFileNameChars())
            cleaned = cleaned.Replace(invalid, '_');

        return string.IsNullOrWhiteSpace(cleaned) ? "document.bin" : cleaned;
    }
}
