using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.Interfaces;
using Microsoft.AspNetCore.SignalR;

namespace FutureShopBackend.Api.Hubs;

/// <summary>
/// Broadcasts chat messages, read receipts, and unread count changes over SignalR (<see cref="ChatHub"/>).
/// </summary>
public sealed class SignalRChatRealtimeNotifier(IHubContext<ChatHub> hubContext) : IChatRealtimeNotifier
{
    public async Task NotifyMessageSentAsync(
        int conversationId,
        int recipientUserId,
        ChatMessageDto message,
        UnreadMessagesCountResponse recipientUnreadCount,
        CancellationToken cancellationToken = default)
    {
        var groupName = ChatHub.GetConversationGroupName(conversationId);
        await hubContext.Clients.Group(groupName)
            .SendAsync("ReceiveMessage", message, cancellationToken);

        await hubContext.Clients.User(recipientUserId.ToString())
            .SendAsync("UnreadCountUpdated", recipientUnreadCount, cancellationToken);
    }

    public async Task NotifyMessagesReadAsync(
        int conversationId,
        int readerUserId,
        MessagesReadEventDto readEvent,
        UnreadMessagesCountResponse readerUnreadCount,
        CancellationToken cancellationToken = default)
    {
        var groupName = ChatHub.GetConversationGroupName(conversationId);
        await hubContext.Clients.Group(groupName)
            .SendAsync("MessagesRead", readEvent, cancellationToken);

        await hubContext.Clients.User(readerUserId.ToString())
            .SendAsync("UnreadCountUpdated", readerUnreadCount, cancellationToken);
    }
}
