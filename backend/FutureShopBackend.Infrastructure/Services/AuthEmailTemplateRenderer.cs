using FutureShopBackend.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using System.Net;

namespace FutureShopBackend.Infrastructure.Services;

/// <summary>
/// Renders HTML-encoded and plain-text emails for email verification and password reset flows.
/// </summary>
public sealed class AuthEmailTemplateRenderer(IConfiguration? configuration = null) : IAuthEmailTemplateRenderer
{
    private const string DefaultFrontendBaseUrl = "https://futuremarket.ua";

    private string FrontendBaseUrl => ResolveValidatedFrontendBaseUrl(configuration?["App:FrontendBaseUrl"]);

    private static string ResolveValidatedFrontendBaseUrl(string? configuredUrl)
    {
        if (string.IsNullOrWhiteSpace(configuredUrl))
        {
            return DefaultFrontendBaseUrl;
        }

        var trimmed = configuredUrl.Trim().TrimEnd('/');
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed)
            || (parsed.Scheme != Uri.UriSchemeHttps && parsed.Scheme != Uri.UriSchemeHttp)
            || !string.IsNullOrEmpty(parsed.UserInfo)
            || !string.IsNullOrEmpty(parsed.Query)
            || !string.IsNullOrEmpty(parsed.Fragment))
        {
            throw new InvalidOperationException("App:FrontendBaseUrl must be an absolute HTTP or HTTPS URL without credentials, query, or fragment.");
        }

        return trimmed;
    }

    public RenderedAuthEmail RenderEmailVerification(
        string recipientName,
        string recipientEmail,
        string rawToken,
        TimeSpan ttl)
    {
        var safeName = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(recipientName) ? "Customer" : recipientName.Trim());
        var verifyUrl = $"{FrontendBaseUrl}/verify-email?email={Uri.EscapeDataString(recipientEmail)}&token={Uri.EscapeDataString(rawToken)}";
        var safeUrl = WebUtility.HtmlEncode(verifyUrl);
        var safeToken = WebUtility.HtmlEncode(rawToken);
        var ttlHours = Math.Max(1, (int)Math.Round(ttl.TotalHours));

        var subject = "Confirm your Future Market email address";

        var html = $"""
            <!DOCTYPE html>
            <html lang="en">
            <body style="font-family: Arial, sans-serif; color: #1f2937; line-height: 1.5;">
              <h2>Confirm your email address</h2>
              <p>Hello, {safeName}!</p>
              <p>Please confirm your email address to unlock full account functionality on Future Market.</p>
              <p>
                <a href="{safeUrl}" style="display:inline-block;padding:10px 18px;background:#2563eb;color:#ffffff;text-decoration:none;border-radius:6px;">
                  Confirm Email
                </a>
              </p>
              <p>Or use this one-time verification token: <code>{safeToken}</code></p>
              <p style="color:#6b7280;font-size:13px;">
                This link and token are single-use and expire in {ttlHours} hour(s). If you did not create an account, you can safely ignore this message.
              </p>
            </body>
            </html>
            """;

        var plainText =
            $"Hello, {(string.IsNullOrWhiteSpace(recipientName) ? "Customer" : recipientName.Trim())}!\n\n" +
            $"Confirm your Future Market email address using the link below:\n{verifyUrl}\n\n" +
            $"One-time verification token: {rawToken}\n" +
            $"This token is single-use and expires in {ttlHours} hour(s).";

        return new RenderedAuthEmail(subject, html, plainText);
    }

    public RenderedAuthEmail RenderPasswordReset(
        string recipientName,
        string recipientEmail,
        string rawToken,
        TimeSpan ttl)
    {
        var safeName = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(recipientName) ? "Customer" : recipientName.Trim());
        var resetUrl = $"{FrontendBaseUrl}/reset-password?email={Uri.EscapeDataString(recipientEmail)}&token={Uri.EscapeDataString(rawToken)}";
        var safeUrl = WebUtility.HtmlEncode(resetUrl);
        var safeToken = WebUtility.HtmlEncode(rawToken);
        var ttlMinutes = Math.Max(1, (int)Math.Round(ttl.TotalMinutes));

        var subject = "Reset your Future Market password";

        var html = $"""
            <!DOCTYPE html>
            <html lang="en">
            <body style="font-family: Arial, sans-serif; color: #1f2937; line-height: 1.5;">
              <h2>Password reset request</h2>
              <p>Hello, {safeName}!</p>
              <p>We received a request to reset your Future Market password. All active sessions will be signed out once your password is changed.</p>
              <p>
                <a href="{safeUrl}" style="display:inline-block;padding:10px 18px;background:#2563eb;color:#ffffff;text-decoration:none;border-radius:6px;">
                  Reset Password
                </a>
              </p>
              <p>Or use this one-time reset token: <code>{safeToken}</code></p>
              <p style="color:#6b7280;font-size:13px;">
                This token is single-use and expires in {ttlMinutes} minute(s). Previous reset tokens have been invalidated. If you did not request a password reset, please ignore this email.
              </p>
            </body>
            </html>
            """;

        var plainText =
            $"Hello, {(string.IsNullOrWhiteSpace(recipientName) ? "Customer" : recipientName.Trim())}!\n\n" +
            $"Reset your Future Market password using the link below:\n{resetUrl}\n\n" +
            $"One-time reset token: {rawToken}\n" +
            $"This token is single-use and expires in {ttlMinutes} minute(s). All active sessions will be invalidated after reset.";

        return new RenderedAuthEmail(subject, html, plainText);
    }
}
