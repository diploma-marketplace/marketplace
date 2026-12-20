using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Globalization;

namespace FutureShopBackend.Infrastructure.Services;

/// <summary>
/// Manages user notifications (listing, unread count, read receipts) and triggers deduplicated
/// price-drop alerts + transactional emails for users tracking a product in their wishlist.
/// </summary>
public sealed class NotificationService(
    AppDbContext db,
    ICurrentUserService currentUser,
    IPriceDropEmailTemplateRenderer emailTemplateRenderer,
    IEmailSender emailSender,
    IConfiguration? configuration = null,
    ILogger<NotificationService>? logger = null) : INotificationService, IPriceDropNotificationService
{
    public const string PriceDropNotificationType = "PriceDrop";

    /// <summary>
    /// Retrieves paginated notifications belonging to the authenticated user (optionally filtered to unread only).
    /// </summary>
    public async Task<PagedResponse<NotificationDto>> GetMyNotificationsAsync(
        NotificationFilterQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = ServiceHelpers.RequireAuthenticatedUserId(currentUser);
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var baseQuery = db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId);

        if (query.UnreadOnly)
        {
            baseQuery = baseQuery.Where(n => !n.IsRead);
        }

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(n => new NotificationDto
            {
                Id = n.Id,
                Title = n.Title,
                Message = n.Message,
                Type = n.Type,
                RelatedEntityType = n.RelatedEntityType,
                RelatedEntityId = n.RelatedEntityId,
                IsRead = n.IsRead,
                CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(n.CreatedAt, DateTimeKind.Utc)),
                ReadAt = n.ReadAt.HasValue
                    ? new DateTimeOffset(DateTime.SpecifyKind(n.ReadAt.Value, DateTimeKind.Utc))
                    : null
            })
            .ToListAsync(cancellationToken);

        return new PagedResponse<NotificationDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    /// <summary>
    /// Returns the total unread notification count for the authenticated user.
    /// </summary>
    public async Task<NotificationUnreadCountResponse> GetUnreadCountAsync(CancellationToken cancellationToken = default)
    {
        var userId = ServiceHelpers.RequireAuthenticatedUserId(currentUser);
        var unreadCount = await db.Notifications
            .AsNoTracking()
            .CountAsync(n => n.UserId == userId && !n.IsRead, cancellationToken);

        return new NotificationUnreadCountResponse { UnreadCount = unreadCount };
    }

    /// <summary>
    /// Marks a single notification owned by the authenticated user as read.
    /// </summary>
    public async Task<NotificationDto> MarkAsReadAsync(
        int notificationId,
        CancellationToken cancellationToken = default)
    {
        var userId = ServiceHelpers.RequireAuthenticatedUserId(currentUser);

        var notification = await db.Notifications
            .FirstOrDefaultAsync(n => n.Id == notificationId, cancellationToken)
            ?? throw new NotFoundException($"Notification with ID {notificationId} was not found.");

        if (notification.UserId != userId)
        {
            throw new ForbiddenException(
                "You can only modify notifications belonging to your account.",
                "NOTIFICATION_ACCESS_DENIED");
        }

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }

        return new NotificationDto
        {
            Id = notification.Id,
            Title = notification.Title,
            Message = notification.Message,
            Type = notification.Type,
            RelatedEntityType = notification.RelatedEntityType,
            RelatedEntityId = notification.RelatedEntityId,
            IsRead = notification.IsRead,
            CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(notification.CreatedAt, DateTimeKind.Utc)),
            ReadAt = notification.ReadAt.HasValue
                ? new DateTimeOffset(DateTime.SpecifyKind(notification.ReadAt.Value, DateTimeKind.Utc))
                : null
        };
    }

    /// <summary>
    /// Marks all unread notifications belonging to the authenticated user as read.
    /// </summary>
    public async Task<MarkAllNotificationsReadResponse> MarkAllAsReadAsync(CancellationToken cancellationToken = default)
    {
        var userId = ServiceHelpers.RequireAuthenticatedUserId(currentUser);
        var readAtUtc = DateTime.UtcNow;

        var unread = await db.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ToListAsync(cancellationToken);

        if (unread.Count > 0)
        {
            foreach (var notification in unread)
            {
                notification.IsRead = true;
                notification.ReadAt = readAtUtc;
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        return new MarkAllNotificationsReadResponse
        {
            MarkedAsReadCount = unread.Count,
            UnreadCount = 0,
            ReadAt = new DateTimeOffset(DateTime.SpecifyKind(readAtUtc, DateTimeKind.Utc))
        };
    }

    /// <summary>
    /// Detects a genuine price decrease and creates a single deduplicated in-app notification plus email alert
    /// for every active user tracking the product in their wishlist.
    /// </summary>
    public async Task<int> NotifyPriceDropAsync(
        int productId,
        string productTitle,
        int sellerId,
        decimal oldPriceUah,
        decimal newPriceUah,
        int priceHistoryId,
        CancellationToken cancellationToken = default)
    {
        // Only trigger notifications when the price strictly decreases.
        if (newPriceUah >= oldPriceUah)
        {
            return 0;
        }

        var eventKey = BuildPriceDropEventKey(productId, priceHistoryId);

        // Fetch all active users who saved this product in their wishlist with price-drop tracking enabled.
        var subscribers = await db.Wishlists
            .AsNoTracking()
            .Where(w =>
                w.ProductId == productId &&
                w.TrackPriceDrop &&
                w.UserId != sellerId &&
                w.User.AccountStatus == AccountStatus.Active)
            .Select(w => new
            {
                w.UserId,
                w.User.Email,
                w.User.FullName
            })
            .Distinct()
            .ToListAsync(cancellationToken);

        if (subscribers.Count == 0)
        {
            return 0;
        }

        // Prevent duplicate notifications for the same price-change event.
        var subscriberIds = subscribers.Select(s => s.UserId).ToList();
        var alreadyNotifiedUserIds = (await db.Notifications
            .AsNoTracking()
            .Where(n => n.EventKey == eventKey && subscriberIds.Contains(n.UserId))
            .Select(n => n.UserId)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        var targets = subscribers
            .Where(s => !alreadyNotifiedUserIds.Contains(s.UserId))
            .ToList();

        if (targets.Count == 0)
        {
            return 0;
        }

        var oldPriceStr = oldPriceUah.ToString("N2", CultureInfo.InvariantCulture);
        var newPriceStr = newPriceUah.ToString("N2", CultureInfo.InvariantCulture);
        var discountPct = oldPriceUah > 0
            ? Math.Round((oldPriceUah - newPriceUah) / oldPriceUah * 100m, 1)
            : 0m;
        var discountStr = discountPct.ToString("0.#", CultureInfo.InvariantCulture);

        var title = $"Price dropped on {productTitle}";
        if (title.Length > 200)
        {
            title = title[..197] + "...";
        }

        var message = $"Price for '{productTitle}' dropped from {oldPriceStr} UAH to {newPriceStr} UAH (-{discountStr}%).";
        if (message.Length > 1000)
        {
            message = message[..997] + "...";
        }

        var nowUtc = DateTime.UtcNow;
        foreach (var target in targets)
        {
            db.Notifications.Add(new Notification
            {
                UserId = target.UserId,
                Title = title,
                Message = message,
                Type = PriceDropNotificationType,
                RelatedEntityType = nameof(Product),
                RelatedEntityId = productId,
                EventKey = eventKey,
                IsRead = false,
                CreatedAt = nowUtc
            });
        }

        await db.SaveChangesAsync(cancellationToken);

        // Render and send price-drop emails; isolate SMTP errors so notifications remain persisted.
        var baseUrl = (configuration?["App:FrontendBaseUrl"] ?? "https://futuremarket.local").TrimEnd('/');
        var productUrl = $"{baseUrl}/products/{productId}";

        foreach (var target in targets)
        {
            if (string.IsNullOrWhiteSpace(target.Email))
            {
                continue;
            }

            try
            {
                var emailMessage = emailTemplateRenderer.RenderPriceDropEmail(new PriceDropEmailModel
                {
                    RecipientEmail = target.Email,
                    RecipientName = string.IsNullOrWhiteSpace(target.FullName) ? target.Email : target.FullName,
                    ProductId = productId,
                    ProductTitle = productTitle,
                    OldPriceUah = oldPriceUah,
                    NewPriceUah = newPriceUah,
                    ProductUrl = productUrl
                });

                await emailSender.SendEmailAsync(emailMessage, cancellationToken);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(
                    ex,
                    "Failed to send price-drop email to user {UserId} for product {ProductId}.",
                    target.UserId,
                    productId);
            }
        }

        return targets.Count;
    }

    public static string BuildPriceDropEventKey(int productId, int priceHistoryId)
        => $"price-drop:{productId}:{priceHistoryId}";
}
