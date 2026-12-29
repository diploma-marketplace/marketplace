using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace FutureShopBackend.Application.DTO.Interaction;

/// <summary>
/// Product and seller review item with verified-purchase indicator and optional seller reply.
/// </summary>
public sealed record ReviewDto
{
    public int Id { get; init; }
    public int? ProductId { get; init; }
    public string? ProductTitle { get; init; }
    public int? SellerId { get; init; }
    public int AuthorId { get; init; }
    public string AuthorName { get; init; } = string.Empty;
    public string? AuthorAvatarUrl { get; init; }

    /// <summary>Star rating from 1 to 5.</summary>
    public int Rating { get; init; }

    public string Comment { get; init; } = string.Empty;
    public string? Pros { get; init; }
    public string? Cons { get; init; }

    /// <summary>Indicates whether the author actually purchased the product via Future Market.</summary>
    public bool IsVerifiedPurchase { get; init; }

    /// <summary>Optional response from the seller.</summary>
    public string? SellerReply { get; init; }

    public DateTimeOffset? SellerRepliedAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>
/// Request payload for submitting a product/seller review (User role only; requires verified purchase).
/// </summary>
public sealed record CreateReviewRequest
{
    /// <summary>Target product identifier (optional if SellerId is provided directly, though verified purchase is always checked).</summary>
    public int? ProductId { get; init; }

    /// <summary>Target seller identifier (optional; automatically resolved from ProductId when ProductId is provided).</summary>
    public int? SellerId { get; init; }

    /// <summary>Optional order identifier referencing the purchase.</summary>
    public int? OrderId { get; init; }

    [Required]
    [Range(1, 5)]
    public int Rating { get; init; }

    [StringLength(3000)]
    public string? Comment { get; init; }

    [StringLength(500)]
    public string? Pros { get; init; }

    [StringLength(500)]
    public string? Cons { get; init; }
}

/// <summary>
/// Request payload for a seller replying to a buyer's review.
/// </summary>
public sealed record ReplyToReviewRequest
{
    [Required]
    [StringLength(2000, MinimumLength = 2)]
    public required string ReplyText { get; init; }
}

/// <summary>
/// Summary of a buyer-seller chat conversation thread.
/// </summary>
public sealed record ConversationSummaryDto
{
    public int Id { get; init; }
    public int BuyerId { get; init; }
    public string BuyerName { get; init; } = string.Empty;
    public int SellerId { get; init; }
    public string SellerName { get; init; } = string.Empty;
    public int? ProductId { get; init; }
    public string? ProductTitle { get; init; }
    public int? OrderId { get; init; }
    public string? LastMessagePreview { get; init; }
    public int UnreadCount { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}

/// <summary>
/// Single message inside a buyer-seller conversation thread.
/// </summary>
public sealed record ChatMessageDto
{
    public int Id { get; init; }
    public int ConversationId { get; init; }
    public int SenderId { get; init; }
    public string SenderName { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public bool IsRead { get; init; }
    public DateTimeOffset? ReadAt { get; init; }
    public DateTimeOffset SentAt { get; init; }
}

/// <summary>
/// Query parameters for retrieving or incrementally polling messages within a conversation.
/// </summary>
public sealed record ConversationMessagesQuery : PaginationQuery
{
    /// <summary>Optional cursor returning only messages with ID strictly greater than this value (near-real-time polling).</summary>
    public int? AfterMessageId { get; init; }

    /// <summary>Optional UTC timestamp cursor returning only messages created strictly after this instant.</summary>
    public DateTimeOffset? Since { get; init; }

    /// <summary>Whether fetching messages should automatically mark incoming unread messages as read.</summary>
    public bool MarkAsRead { get; init; } = true;
}

/// <summary>
/// Summary of unread direct messages across all conversations for the authenticated user.
/// </summary>
public sealed record UnreadMessagesCountResponse
{
    public int TotalUnreadMessages { get; init; }
    public int UnreadConversationsCount { get; init; }
}

/// <summary>
/// Result returned after explicitly marking incoming messages in a conversation as read.
/// </summary>
public sealed record MarkMessagesReadResponse
{
    public int ConversationId { get; init; }
    public int MarkedAsReadCount { get; init; }
    public int TotalUnreadMessages { get; init; }
    public DateTimeOffset ReadAt { get; init; }
}

/// <summary>
/// Real-time SignalR event payload broadcast when a participant marks messages as read.
/// </summary>
public sealed record MessagesReadEventDto
{
    public int ConversationId { get; init; }
    public int ReaderUserId { get; init; }
    public int MarkedAsReadCount { get; init; }
    public DateTimeOffset ReadAt { get; init; }
}

/// <summary>
/// Request payload for starting a new conversation with a seller regarding a product or order.
/// </summary>
public sealed record StartConversationRequest
{
    [Required]
    public int SellerId { get; init; }

    public int? ProductId { get; init; }

    public int? OrderId { get; init; }

    [Required]
    [StringLength(2000, MinimumLength = 1)]
    public required string InitialMessage { get; init; }
}

/// <summary>
/// Request payload for sending a message inside an existing conversation thread.
/// </summary>
public sealed record SendMessageRequest
{
    [Required]
    [StringLength(2000, MinimumLength = 1)]
    public required string Content { get; init; }
}

/// <summary>
/// Request payload for submitting a complaint/report against a listing, review, or user.
/// </summary>
public sealed record CreateReportRequest
{
    [Required]
    public ReportTargetType TargetType { get; init; }

    [Required]
    public int TargetId { get; init; }

    [Required]
    [StringLength(150, MinimumLength = 3)]
    public required string Reason { get; init; }

    [StringLength(2000)]
    public string? Description { get; init; }

    /// <summary>Optional evidence screenshot URLs (up to 5 uploaded or external image URLs).</summary>
    [MaxLength(5)]
    public IReadOnlyList<string>? ScreenshotUrls { get; init; }
}

/// <summary>
/// Detailed representation of a submitted complaint/report.
/// </summary>
public sealed record ReportDetailsDto
{
    public int Id { get; init; }
    public int ReporterId { get; init; }
    public string ReporterEmail { get; init; } = string.Empty;
    public ReportTargetType TargetType { get; init; }
    public int TargetId { get; init; }
    public string Reason { get; init; } = string.Empty;
    public string? Description { get; init; }
    public IReadOnlyList<string> ScreenshotUrls { get; init; } = [];
    public ReportStatus Status { get; init; }
    public string? ModeratorNote { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? ResolvedAt { get; init; }
}
