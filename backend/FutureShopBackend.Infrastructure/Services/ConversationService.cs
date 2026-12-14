using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FutureShopBackend.Infrastructure.Services;

/// <summary>
/// Implements buyer-seller direct messaging conversations, strict two-participant access control,
/// unread message tracking, explicit read receipts, incremental polling, message rate limiting,
/// and optional real-time SignalR notifications.
/// </summary>
public sealed class ConversationService(
    AppDbContext db,
    ICurrentUserService currentUser,
    IChatRealtimeNotifier? realtimeNotifier = null) : IConversationService
{
    public const int MinMessageLength = 1;
    public const int MaxMessageLength = 2000;
    public const int MaxMessagesPerShortWindow = 5;
    public const int ShortWindowSeconds = 10;
    public const int MaxMessagesPerMinute = 20;

    /// <summary>
    /// Retrieves paginated conversations for the authenticated participant ordered by most recent activity.
    /// </summary>
    public async Task<PagedResponse<ConversationSummaryDto>> GetMyConversationsAsync(
        PaginationQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = ServiceHelpers.RequireAuthenticatedUserId(currentUser);

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var baseQuery = db.Conversations
            .AsNoTracking()
            .Where(c => c.BuyerId == userId || c.SellerId == userId);

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .OrderByDescending(c => c.LastMessageAt)
            .ThenByDescending(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new ConversationSummaryDto
            {
                Id = c.Id,
                BuyerId = c.BuyerId,
                BuyerName = !string.IsNullOrWhiteSpace(c.Buyer.FullName)
                    ? c.Buyer.FullName
                    : (c.Buyer.Email ?? string.Empty),
                SellerId = c.SellerId,
                SellerName = !string.IsNullOrWhiteSpace(c.Seller.FullName)
                    ? c.Seller.FullName
                    : (c.Seller.Email ?? string.Empty),
                ProductId = c.ProductId,
                ProductTitle = c.Product != null ? c.Product.Title : null,
                OrderId = null,
                LastMessagePreview = c.Messages
                    .OrderByDescending(m => m.CreatedAt)
                    .ThenByDescending(m => m.Id)
                    .Select(m => m.Content)
                    .FirstOrDefault(),
                UnreadCount = c.Messages.Count(m => !m.IsRead && m.SenderId != userId),
                UpdatedAt = new DateTimeOffset(DateTime.SpecifyKind(c.LastMessageAt, DateTimeKind.Utc))
            })
            .ToListAsync(cancellationToken);

        return new PagedResponse<ConversationSummaryDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    /// <summary>
    /// Retrieves a single conversation summary if the authenticated user is one of its two participants.
    /// </summary>
    public async Task<ConversationSummaryDto> GetConversationByIdAsync(
        int conversationId,
        CancellationToken cancellationToken = default)
    {
        var userId = ServiceHelpers.RequireAuthenticatedUserId(currentUser);

        var summary = await db.Conversations
            .AsNoTracking()
            .Where(c => c.Id == conversationId)
            .Select(c => new ConversationSummaryDto
            {
                Id = c.Id,
                BuyerId = c.BuyerId,
                BuyerName = !string.IsNullOrWhiteSpace(c.Buyer.FullName)
                    ? c.Buyer.FullName
                    : (c.Buyer.Email ?? string.Empty),
                SellerId = c.SellerId,
                SellerName = !string.IsNullOrWhiteSpace(c.Seller.FullName)
                    ? c.Seller.FullName
                    : (c.Seller.Email ?? string.Empty),
                ProductId = c.ProductId,
                ProductTitle = c.Product != null ? c.Product.Title : null,
                OrderId = null,
                LastMessagePreview = c.Messages
                    .OrderByDescending(m => m.CreatedAt)
                    .ThenByDescending(m => m.Id)
                    .Select(m => m.Content)
                    .FirstOrDefault(),
                UnreadCount = c.Messages.Count(m => !m.IsRead && m.SenderId != userId),
                UpdatedAt = new DateTimeOffset(DateTime.SpecifyKind(c.LastMessageAt, DateTimeKind.Utc))
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Conversation with ID {conversationId} was not found.");

        EnsureParticipant(summary.BuyerId, summary.SellerId, userId);
        return summary;
    }

    /// <summary>
    /// Starts (or reuses) a buyer-seller conversation about a product and posts the initial message.
    /// Blocks self-conversations, validates product ownership, and enforces message length and rate limits.
    /// </summary>
    public async Task<ConversationSummaryDto> StartConversationAsync(
        StartConversationRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = ServiceHelpers.RequireAuthenticatedUserId(currentUser);
        var initialMessage = ValidateAndTrimMessage(request.InitialMessage, "Initial message");

        if (request.SellerId == userId)
        {
            throw new BadRequestException(
                "You cannot start a conversation with yourself.",
                "SELF_CONVERSATION_FORBIDDEN");
        }

        if (!request.ProductId.HasValue)
        {
            throw new BadRequestException(
                "ProductId is required to start a conversation.",
                "PRODUCT_ID_REQUIRED");
        }

        var sellerExists = await db.Users
            .AsNoTracking()
            .AnyAsync(u => u.Id == request.SellerId, cancellationToken);

        if (!sellerExists)
        {
            throw new NotFoundException($"Seller with ID {request.SellerId} was not found.");
        }

        var productId = request.ProductId.Value;
        var product = await db.Products
            .AsNoTracking()
            .Where(p => p.Id == productId && !p.IsDeleted)
            .Select(p => new { p.Id, p.SellerId })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Product with ID {productId} was not found.");

        if (product.SellerId != request.SellerId)
        {
            throw new BadRequestException(
                "The specified seller does not own this product.",
                "INVALID_PRODUCT_SELLER");
        }

        var now = DateTime.UtcNow;
        await EnforceMessageRateLimitAsync(userId, now, cancellationToken);

        var conversation = await db.Conversations
            .FirstOrDefaultAsync(c =>
                c.BuyerId == userId &&
                c.SellerId == request.SellerId &&
                c.ProductId == productId,
                cancellationToken);

        if (conversation is null)
        {
            conversation = new Conversation
            {
                BuyerId = userId,
                SellerId = request.SellerId,
                ProductId = productId,
                CreatedAt = now,
                LastMessageAt = now
            };
            db.Conversations.Add(conversation);
            await db.SaveChangesAsync(cancellationToken);
        }
        else
        {
            conversation.LastMessageAt = now;
        }

        var message = new Message
        {
            ConversationId = conversation.Id,
            SenderId = userId,
            Content = initialMessage,
            IsRead = false,
            CreatedAt = now
        };

        db.Messages.Add(message);
        await db.SaveChangesAsync(cancellationToken);

        if (realtimeNotifier is not null)
        {
            var senderName = await GetUserDisplayNameAsync(userId, cancellationToken);
            var recipientUnread = await CalculateUnreadCountAsync(request.SellerId, cancellationToken);
            await realtimeNotifier.NotifyMessageSentAsync(
                conversation.Id,
                request.SellerId,
                MapMessageDto(message, senderName),
                recipientUnread,
                cancellationToken);
        }

        return await GetConversationByIdAsync(conversation.Id, cancellationToken);
    }

    /// <summary>
    /// Retrieves paginated messages (or incremental polling updates via AfterMessageId / Since)
    /// strictly for the two conversation participants.
    /// </summary>
    public async Task<PagedResponse<ChatMessageDto>> GetMessagesAsync(
        int conversationId,
        ConversationMessagesQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = ServiceHelpers.RequireAuthenticatedUserId(currentUser);

        var conversation = await db.Conversations
            .AsNoTracking()
            .Where(c => c.Id == conversationId)
            .Select(c => new { c.Id, c.BuyerId, c.SellerId })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Conversation with ID {conversationId} was not found.");

        EnsureParticipant(conversation.BuyerId, conversation.SellerId, userId);

        if (query.MarkAsRead)
        {
            await MarkIncomingMessagesReadInternalAsync(conversationId, userId, cancellationToken);
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var baseQuery = db.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId);

        if (query.AfterMessageId.HasValue)
        {
            var afterId = query.AfterMessageId.Value;
            baseQuery = baseQuery.Where(m => m.Id > afterId);
        }

        if (query.Since.HasValue)
        {
            var sinceUtc = query.Since.Value.UtcDateTime;
            baseQuery = baseQuery.Where(m => m.CreatedAt > sinceUtc);
        }

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .OrderBy(m => m.CreatedAt)
            .ThenBy(m => m.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(m => new ChatMessageDto
            {
                Id = m.Id,
                ConversationId = m.ConversationId,
                SenderId = m.SenderId,
                SenderName = !string.IsNullOrWhiteSpace(m.Sender.FullName)
                    ? m.Sender.FullName
                    : (m.Sender.Email ?? string.Empty),
                Content = m.Content,
                IsRead = m.IsRead,
                ReadAt = m.ReadAt.HasValue
                    ? new DateTimeOffset(DateTime.SpecifyKind(m.ReadAt.Value, DateTimeKind.Utc))
                    : null,
                SentAt = new DateTimeOffset(DateTime.SpecifyKind(m.CreatedAt, DateTimeKind.Utc))
            })
            .ToListAsync(cancellationToken);

        return new PagedResponse<ChatMessageDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    /// <summary>
    /// Sends a new message inside an existing conversation thread after enforcing
    /// two-participant access, message length limits, and per-user frequency rate limits.
    /// </summary>
    public async Task<ChatMessageDto> SendMessageAsync(
        int conversationId,
        SendMessageRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = ServiceHelpers.RequireAuthenticatedUserId(currentUser);
        var content = ValidateAndTrimMessage(request.Content, "Message content");

        var conversation = await db.Conversations
            .FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken)
            ?? throw new NotFoundException($"Conversation with ID {conversationId} was not found.");

        EnsureParticipant(conversation.BuyerId, conversation.SellerId, userId);

        var now = DateTime.UtcNow;
        await EnforceMessageRateLimitAsync(userId, now, cancellationToken);

        var message = new Message
        {
            ConversationId = conversationId,
            SenderId = userId,
            Content = content,
            IsRead = false,
            CreatedAt = now
        };

        conversation.LastMessageAt = now;
        db.Messages.Add(message);
        await db.SaveChangesAsync(cancellationToken);

        var senderName = await GetUserDisplayNameAsync(userId, cancellationToken);
        var dto = MapMessageDto(message, senderName);

        if (realtimeNotifier is not null)
        {
            var recipientUserId = conversation.BuyerId == userId ? conversation.SellerId : conversation.BuyerId;
            var recipientUnread = await CalculateUnreadCountAsync(recipientUserId, cancellationToken);
            await realtimeNotifier.NotifyMessageSentAsync(
                conversationId,
                recipientUserId,
                dto,
                recipientUnread,
                cancellationToken);
        }

        return dto;
    }

    /// <summary>
    /// Explicitly marks all incoming unread messages in a conversation as read for the authenticated participant.
    /// </summary>
    public async Task<MarkMessagesReadResponse> MarkConversationAsReadAsync(
        int conversationId,
        CancellationToken cancellationToken = default)
    {
        var userId = ServiceHelpers.RequireAuthenticatedUserId(currentUser);

        var conversation = await db.Conversations
            .AsNoTracking()
            .Where(c => c.Id == conversationId)
            .Select(c => new { c.Id, c.BuyerId, c.SellerId })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Conversation with ID {conversationId} was not found.");

        EnsureParticipant(conversation.BuyerId, conversation.SellerId, userId);

        var (markedCount, readAtUtc) = await MarkIncomingMessagesReadInternalAsync(conversationId, userId, cancellationToken);
        var unreadSummary = await CalculateUnreadCountAsync(userId, cancellationToken);

        return new MarkMessagesReadResponse
        {
            ConversationId = conversationId,
            MarkedAsReadCount = markedCount,
            TotalUnreadMessages = unreadSummary.TotalUnreadMessages,
            ReadAt = new DateTimeOffset(DateTime.SpecifyKind(readAtUtc, DateTimeKind.Utc))
        };
    }

    /// <summary>
    /// Returns total unread direct messages and unread conversation count for the authenticated user.
    /// </summary>
    public async Task<UnreadMessagesCountResponse> GetUnreadCountAsync(CancellationToken cancellationToken = default)
    {
        var userId = ServiceHelpers.RequireAuthenticatedUserId(currentUser);
        return await CalculateUnreadCountAsync(userId, cancellationToken);
    }

    // ─────────────────────── Helpers ───────────────────────

    private static void EnsureParticipant(int buyerId, int sellerId, int userId)
    {
        if (buyerId != userId && sellerId != userId)
        {
            throw new ForbiddenException(
                "You do not have access to this conversation.",
                "CONVERSATION_ACCESS_DENIED");
        }
    }

    private static string ValidateAndTrimMessage(string? rawContent, string fieldLabel)
    {
        var trimmed = rawContent?.Trim() ?? string.Empty;
        if (trimmed.Length < MinMessageLength || trimmed.Length > MaxMessageLength)
        {
            throw new BadRequestException(
                $"{fieldLabel} must be between {MinMessageLength} and {MaxMessageLength} characters.",
                "MESSAGE_LENGTH_INVALID");
        }

        return trimmed;
    }

    private async Task EnforceMessageRateLimitAsync(int senderId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var shortWindowCutoff = nowUtc.AddSeconds(-ShortWindowSeconds);
        var recentBurstCount = await db.Messages
            .AsNoTracking()
            .CountAsync(m => m.SenderId == senderId && m.CreatedAt >= shortWindowCutoff, cancellationToken);

        if (recentBurstCount >= MaxMessagesPerShortWindow)
        {
            throw new TooManyRequestsException(
                $"Message rate limit exceeded (maximum {MaxMessagesPerShortWindow} messages per {ShortWindowSeconds} seconds). Please slow down.",
                "MESSAGE_RATE_LIMIT_EXCEEDED");
        }

        var minuteCutoff = nowUtc.AddMinutes(-1);
        var recentMinuteCount = await db.Messages
            .AsNoTracking()
            .CountAsync(m => m.SenderId == senderId && m.CreatedAt >= minuteCutoff, cancellationToken);

        if (recentMinuteCount >= MaxMessagesPerMinute)
        {
            throw new TooManyRequestsException(
                $"Message rate limit exceeded (maximum {MaxMessagesPerMinute} messages per minute). Please try again shortly.",
                "MESSAGE_RATE_LIMIT_EXCEEDED");
        }
    }

    private async Task<(int MarkedCount, DateTime ReadAtUtc)> MarkIncomingMessagesReadInternalAsync(
        int conversationId,
        int readerUserId,
        CancellationToken cancellationToken)
    {
        var readAtUtc = DateTime.UtcNow;
        var unreadMessages = await db.Messages
            .Where(m => m.ConversationId == conversationId && m.SenderId != readerUserId && !m.IsRead)
            .ToListAsync(cancellationToken);

        if (unreadMessages.Count == 0)
        {
            return (0, readAtUtc);
        }

        foreach (var msg in unreadMessages)
        {
            msg.IsRead = true;
            msg.ReadAt = readAtUtc;
        }

        await db.SaveChangesAsync(cancellationToken);

        if (realtimeNotifier is not null)
        {
            var readerUnread = await CalculateUnreadCountAsync(readerUserId, cancellationToken);
            await realtimeNotifier.NotifyMessagesReadAsync(
                conversationId,
                readerUserId,
                new MessagesReadEventDto
                {
                    ConversationId = conversationId,
                    ReaderUserId = readerUserId,
                    MarkedAsReadCount = unreadMessages.Count,
                    ReadAt = new DateTimeOffset(DateTime.SpecifyKind(readAtUtc, DateTimeKind.Utc))
                },
                readerUnread,
                cancellationToken);
        }

        return (unreadMessages.Count, readAtUtc);
    }

    private async Task<UnreadMessagesCountResponse> CalculateUnreadCountAsync(
        int userId,
        CancellationToken cancellationToken)
    {
        var unreadByConversation = await db.Messages
            .AsNoTracking()
            .Where(m =>
                !m.IsRead &&
                m.SenderId != userId &&
                (m.Conversation.BuyerId == userId || m.Conversation.SellerId == userId))
            .GroupBy(m => m.ConversationId)
            .Select(g => g.Count())
            .ToListAsync(cancellationToken);

        return new UnreadMessagesCountResponse
        {
            TotalUnreadMessages = unreadByConversation.Sum(),
            UnreadConversationsCount = unreadByConversation.Count
        };
    }

    private async Task<string> GetUserDisplayNameAsync(int userId, CancellationToken cancellationToken)
    {
        return await db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => !string.IsNullOrWhiteSpace(u.FullName) ? u.FullName : (u.Email ?? string.Empty))
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;
    }

    private static ChatMessageDto MapMessageDto(Message message, string senderName) => new()
    {
        Id = message.Id,
        ConversationId = message.ConversationId,
        SenderId = message.SenderId,
        SenderName = senderName,
        Content = message.Content,
        IsRead = message.IsRead,
        ReadAt = message.ReadAt.HasValue
            ? new DateTimeOffset(DateTime.SpecifyKind(message.ReadAt.Value, DateTimeKind.Utc))
            : null,
        SentAt = new DateTimeOffset(DateTime.SpecifyKind(message.CreatedAt, DateTimeKind.Utc))
    };
}
