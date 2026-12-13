using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FutureShopBackend.Infrastructure.Services;

/// <summary>
/// Implements buyer-seller direct messaging conversations and message history.
/// </summary>
public sealed class ConversationService(
    AppDbContext db,
    ICurrentUserService currentUser) : IConversationService
{
    public async Task<PagedResponse<ConversationSummaryDto>> GetMyConversationsAsync(
        PaginationQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId
            ?? throw new UnauthorizedException("Authentication is required to view conversations.");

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

    public async Task<ConversationSummaryDto> StartConversationAsync(
        StartConversationRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId
            ?? throw new UnauthorizedException("Authentication is required to start a conversation.");

        var initialMessage = request.InitialMessage?.Trim() ?? string.Empty;
        if (initialMessage.Length == 0 || initialMessage.Length > 2000)
        {
            throw new BadRequestException("Initial message must be between 1 and 2000 characters.");
        }

        if (request.SellerId == userId)
        {
            throw new BadRequestException("You cannot start a conversation with yourself.");
        }

        var sellerExists = await db.Users
            .AsNoTracking()
            .AnyAsync(u => u.Id == request.SellerId, cancellationToken);

        if (!sellerExists)
        {
            throw new NotFoundException($"Seller with ID {request.SellerId} was not found.");
        }

        if (!request.ProductId.HasValue)
        {
            throw new BadRequestException("ProductId is required to start a conversation.");
        }

        var productId = request.ProductId.Value;

        var productExists = await db.Products
            .AsNoTracking()
            .AnyAsync(p => p.Id == productId && !p.IsDeleted, cancellationToken);

        if (!productExists)
        {
            throw new NotFoundException($"Product with ID {productId} was not found.");
        }

        var now = DateTime.UtcNow;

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

        return await db.Conversations
            .AsNoTracking()
            .Where(c => c.Id == conversation.Id)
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
                LastMessagePreview = initialMessage,
                UnreadCount = c.Messages.Count(m => !m.IsRead && m.SenderId != userId),
                UpdatedAt = new DateTimeOffset(DateTime.SpecifyKind(c.LastMessageAt, DateTimeKind.Utc))
            })
            .FirstAsync(cancellationToken);
    }

    public async Task<PagedResponse<ChatMessageDto>> GetMessagesAsync(
        int conversationId,
        PaginationQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId
            ?? throw new UnauthorizedException("Authentication is required to view messages.");

        var conversation = await db.Conversations
            .AsNoTracking()
            .Where(c => c.Id == conversationId)
            .Select(c => new { c.Id, c.BuyerId, c.SellerId })
            .FirstOrDefaultAsync(cancellationToken);

        if (conversation is null)
        {
            throw new NotFoundException($"Conversation with ID {conversationId} was not found.");
        }

        if (conversation.BuyerId != userId && conversation.SellerId != userId)
        {
            throw new ForbiddenException("You do not have access to this conversation.");
        }

        var unreadMessages = await db.Messages
            .Where(m => m.ConversationId == conversationId && m.SenderId != userId && !m.IsRead)
            .ToListAsync(cancellationToken);

        if (unreadMessages.Count > 0)
        {
            var readAt = DateTime.UtcNow;
            foreach (var msg in unreadMessages)
            {
                msg.IsRead = true;
                msg.ReadAt = readAt;
            }
            await db.SaveChangesAsync(cancellationToken);
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var baseQuery = db.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId);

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

    public async Task<ChatMessageDto> SendMessageAsync(
        int conversationId,
        SendMessageRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId
            ?? throw new UnauthorizedException("Authentication is required to send a message.");

        var content = request.Content?.Trim() ?? string.Empty;
        if (content.Length == 0 || content.Length > 2000)
        {
            throw new BadRequestException("Message content must be between 1 and 2000 characters.");
        }

        var conversation = await db.Conversations
            .FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken);

        if (conversation is null)
        {
            throw new NotFoundException($"Conversation with ID {conversationId} was not found.");
        }

        if (conversation.BuyerId != userId && conversation.SellerId != userId)
        {
            throw new ForbiddenException("You do not have access to this conversation.");
        }

        var now = DateTime.UtcNow;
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

        var senderName = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => !string.IsNullOrWhiteSpace(u.FullName) ? u.FullName : (u.Email ?? string.Empty))
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        return new ChatMessageDto
        {
            Id = message.Id,
            ConversationId = message.ConversationId,
            SenderId = message.SenderId,
            SenderName = senderName,
            Content = message.Content,
            IsRead = message.IsRead,
            SentAt = new DateTimeOffset(DateTime.SpecifyKind(message.CreatedAt, DateTimeKind.Utc))
        };
    }
}
