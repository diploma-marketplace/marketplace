using FutureShopBackend.Application.DTO.Common;

namespace FutureShopBackend.Application.DTO.Interaction;

/// <summary>
/// User notification returned by the notifications API.
/// </summary>
public sealed record NotificationDto
{
    public int Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public string? RelatedEntityType { get; init; }
    public int? RelatedEntityId { get; init; }
    public bool IsRead { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? ReadAt { get; init; }
}

/// <summary>
/// Query parameters for retrieving paginated notifications for the authenticated user.
/// </summary>
public sealed record NotificationFilterQuery : PaginationQuery
{
    /// <summary>When true, returns only unread notifications.</summary>
    public bool UnreadOnly { get; init; }
}

/// <summary>
/// Unread notification count response for badge display and polling.
/// </summary>
public sealed record NotificationUnreadCountResponse
{
    public int UnreadCount { get; init; }
}

/// <summary>
/// Result returned after marking all unread notifications for the authenticated user as read.
/// </summary>
public sealed record MarkAllNotificationsReadResponse
{
    public int MarkedAsReadCount { get; init; }
    public int UnreadCount { get; init; }
    public DateTimeOffset ReadAt { get; init; }
}

/// <summary>
/// Rendered outbound email message containing both HTML and plain-text bodies.
/// </summary>
public sealed record EmailMessage
{
    public required string ToEmail { get; init; }
    public string? ToName { get; init; }
    public required string Subject { get; init; }
    public required string HtmlBody { get; init; }
    public required string TextBody { get; init; }
}

/// <summary>
/// Template input model for rendering a product price-drop notification email.
/// </summary>
public sealed record PriceDropEmailModel
{
    public required string RecipientEmail { get; init; }
    public required string RecipientName { get; init; }
    public int ProductId { get; init; }
    public required string ProductTitle { get; init; }
    public decimal OldPriceUah { get; init; }
    public decimal NewPriceUah { get; init; }
    public required string ProductUrl { get; init; }
}
