using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace FutureShopBackend.Api.Hubs;

/// <summary>
/// SignalR hub delivering real-time buyer-seller chat messages, read receipts, and unread count updates.
/// Strictly restricts conversation group subscriptions to the conversation's two participants.
/// </summary>
[Authorize(Roles = "User, Company, Admin")]
public sealed class ChatHub(AppDbContext db) : Hub
{
    public static string GetConversationGroupName(int conversationId) => $"conversation:{conversationId}";

    /// <summary>
    /// Subscribes the authenticated participant to real-time events for a specific conversation.
    /// </summary>
    public async Task JoinConversation(int conversationId)
    {
        var idClaim = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(idClaim, out var userId))
        {
            throw new HubException("UNAUTHORIZED: Authentication is required.");
        }

        var isParticipant = await db.Conversations
            .AsNoTracking()
            .AnyAsync(c => c.Id == conversationId && (c.BuyerId == userId || c.SellerId == userId), Context.ConnectionAborted);

        if (!isParticipant)
        {
            throw new HubException("FORBIDDEN: You do not have access to this conversation.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GetConversationGroupName(conversationId), Context.ConnectionAborted);
    }

    /// <summary>
    /// Unsubscribes the current connection from real-time events for a conversation.
    /// </summary>
    public Task LeaveConversation(int conversationId)
        => Groups.RemoveFromGroupAsync(Context.ConnectionId, GetConversationGroupName(conversationId), Context.ConnectionAborted);
}
