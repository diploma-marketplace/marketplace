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
    public async Task SendEmailAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var smtpHost = configuration["Email:SmtpHost"];
        if (string.IsNullOrWhiteSpace(smtpHost))
        {
            logger.LogInformation(
                "SMTP host is not configured; logged outbound email to {Recipient} with subject '{Subject}'.",
                message.ToEmail,
                message.Subject);
            return;
        }

        var smtpPort = int.TryParse(configuration["Email:SmtpPort"], out var parsedPort) ? parsedPort : 587;
        var useSsl = !bool.TryParse(configuration["Email:UseSsl"], out var parsedSsl) || parsedSsl;
        var username = configuration["Email:SmtpUsername"];
        var password = configuration["Email:SmtpPassword"];
        var fromAddress = configuration["Email:FromAddress"] ?? "no-reply@futuremarket.local";
        var fromName = configuration["Email:FromName"] ?? "Future Market";

        using var mail = new MailMessage
        {
            From = new MailAddress(fromAddress, fromName, Encoding.UTF8),
            Subject = message.Subject,
            SubjectEncoding = Encoding.UTF8,
            Body = message.TextBody,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = false
        };

        mail.To.Add(string.IsNullOrWhiteSpace(message.ToName)
            ? new MailAddress(message.ToEmail)
            : new MailAddress(message.ToEmail, message.ToName, Encoding.UTF8));

        var htmlView = AlternateView.CreateAlternateViewFromString(
            message.HtmlBody,
            Encoding.UTF8,
            MediaTypeNames.Text.Html);
        mail.AlternateViews.Add(htmlView);

        using var client = new SmtpClient(smtpHost, smtpPort)
        {
            EnableSsl = useSsl
        };

        if (!string.IsNullOrWhiteSpace(username))
        {
            client.Credentials = new NetworkCredential(username, password ?? string.Empty);
        }

        await client.SendMailAsync(mail, cancellationToken);
        logger.LogInformation("Sent email to {Recipient} with subject '{Subject}'.", message.ToEmail, message.Subject);
    }
}
