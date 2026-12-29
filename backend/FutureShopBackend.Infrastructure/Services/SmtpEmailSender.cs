using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;

namespace FutureShopBackend.Infrastructure.Services;

/// <summary>
/// Sends transactional emails over SMTP configured via <c>Email:*</c> settings.
/// Falls back to structured logging when SMTP is not configured (e.g. local dev or CI).
/// </summary>
public sealed class SmtpEmailSender(
    IConfiguration configuration,
    ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private const int DefaultSmtpTimeoutMs = 10_000;

    public async Task SendEmailAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        ValidateEmailAddressHeader(message.ToEmail, nameof(message.ToEmail));

        var sanitizedSubject = SanitizeHeaderValue(message.Subject);
        var sanitizedToName = string.IsNullOrWhiteSpace(message.ToName)
            ? null
            : SanitizeHeaderValue(message.ToName);

        var smtpHost = configuration["Email:SmtpHost"];
        if (string.IsNullOrWhiteSpace(smtpHost))
        {
            logger.LogInformation("SMTP host is not configured; skipped outbound email delivery.");
            return;
        }

        var smtpPort = int.TryParse(configuration["Email:SmtpPort"], out var parsedPort) && parsedPort is >= 1 and <= 65535
            ? parsedPort
            : 587;
        var useSsl = !bool.TryParse(configuration["Email:UseSsl"], out var parsedSsl) || parsedSsl;
        var username = configuration["Email:SmtpUsername"];
        var password = configuration["Email:SmtpPassword"];
        var fromAddress = configuration["Email:FromAddress"] ?? "no-reply@futuremarket.local";
        var fromName = SanitizeHeaderValue(configuration["Email:FromName"] ?? "Future Market");
        ValidateEmailAddressHeader(fromAddress, "Email:FromAddress");

        using var mail = new MailMessage
        {
            From = new MailAddress(fromAddress.Trim(), fromName, Encoding.UTF8),
            Subject = sanitizedSubject,
            SubjectEncoding = Encoding.UTF8,
            Body = message.TextBody,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = false
        };

        mail.To.Add(string.IsNullOrWhiteSpace(sanitizedToName)
            ? new MailAddress(message.ToEmail.Trim())
            : new MailAddress(message.ToEmail.Trim(), sanitizedToName, Encoding.UTF8));

        var htmlView = AlternateView.CreateAlternateViewFromString(
            message.HtmlBody,
            Encoding.UTF8,
            MediaTypeNames.Text.Html);
        mail.AlternateViews.Add(htmlView);

        using var client = new SmtpClient(smtpHost, smtpPort)
        {
            EnableSsl = useSsl,
            Timeout = DefaultSmtpTimeoutMs
        };

        if (!string.IsNullOrWhiteSpace(username))
        {
            client.Credentials = new NetworkCredential(username, password ?? string.Empty);
        }

        await client.SendMailAsync(mail, cancellationToken);
        logger.LogInformation("Sent outbound transactional email.");
    }

    private static void ValidateEmailAddressHeader(string emailAddress, string paramName)
    {
        if (string.IsNullOrWhiteSpace(emailAddress) || ContainsHeaderInjectionChars(emailAddress))
        {
            throw new ArgumentException("Email address contains invalid characters.", paramName);
        }
    }

    private static string SanitizeHeaderValue(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value
            .Replace("\r", string.Empty, StringComparison.Ordinal)
            .Replace("\n", string.Empty, StringComparison.Ordinal)
            .Replace("\0", string.Empty, StringComparison.Ordinal)
            .Trim();
    }

    private static bool ContainsHeaderInjectionChars(string value)
        => value.Contains('\r') || value.Contains('\n') || value.Contains('\0');
}
