using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.DTO.Interaction;

namespace FutureShopBackend.Application.Interfaces;

/// <summary>
/// Application service contract for reading and managing the authenticated user's notifications.
/// </summary>
public interface INotificationService
{
    Task<PagedResponse<NotificationDto>> GetMyNotificationsAsync(
        NotificationFilterQuery query,
        CancellationToken cancellationToken = default);

    Task<NotificationUnreadCountResponse> GetUnreadCountAsync(
        CancellationToken cancellationToken = default);

    Task<NotificationDto> MarkAsReadAsync(
        int notificationId,
        CancellationToken cancellationToken = default);

    Task<MarkAllNotificationsReadResponse> MarkAllAsReadAsync(
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Triggers deduplicated in-app notifications and emails when a tracked wishlist product drops in price.
/// </summary>
public interface IPriceDropNotificationService
{
    Task<int> NotifyPriceDropAsync(
        int productId,
        string productTitle,
        int sellerId,
        decimal oldPriceUah,
        decimal newPriceUah,
        int priceHistoryId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Renders HTML and plain-text email templates for price-drop alerts.
/// </summary>
public interface IPriceDropEmailTemplateRenderer
{
    EmailMessage RenderPriceDropEmail(PriceDropEmailModel model);
}

/// <summary>
/// Sends transactional emails (e.g. price-drop alerts) via configured SMTP or safe logging fallback.
/// </summary>
public interface IEmailSender
{
    Task SendEmailAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
