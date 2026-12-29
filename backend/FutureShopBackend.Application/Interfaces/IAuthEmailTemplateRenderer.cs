namespace FutureShopBackend.Application.Interfaces;

/// <summary>
/// Renders HTML and plain-text transactional emails for account verification and password recovery.
/// </summary>
public interface IAuthEmailTemplateRenderer
{
    RenderedAuthEmail RenderEmailVerification(string recipientName, string recipientEmail, string rawToken, TimeSpan ttl);
    RenderedAuthEmail RenderPasswordReset(string recipientName, string recipientEmail, string rawToken, TimeSpan ttl);
}

/// <summary>
/// Rendered authentication email subject, HTML body, and plain-text body.
/// </summary>
public sealed record RenderedAuthEmail(
    string Subject,
    string HtmlBody,
    string PlainTextBody);
