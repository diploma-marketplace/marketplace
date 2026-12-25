using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FutureShopBackend.Api.Controllers;

/// <summary>
/// Manages direct messaging conversations between buyers and sellers with strict two-participant access,
/// unread counters, explicit read receipts, incremental polling cursors, and message rate limiting.
/// Real-time push events are also available via SignalR at <c>/hubs/chat</c>.
/// </summary>
[ApiController]
[Route("api/conversations")]
[Authorize(Roles = "User, Company, Admin")]
[Produces("application/json")]
[ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
public class ConversationsController(IConversationService conversationService) : ControllerBase
{
    /// <summary>
    /// Retrieves paginated chat conversations for the authenticated buyer or seller, including per-conversation unread counts.
    /// </summary>
    /// <param name="query">Pagination parameters.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<ConversationSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResponse<ConversationSummaryDto>>> GetMyConversations(
        [FromQuery] PaginationQuery query,
        CancellationToken cancellationToken)
    {
        var conversations = await conversationService.GetMyConversationsAsync(query, cancellationToken);
        return Ok(conversations);
    }

    /// <summary>
    /// Returns the total count of unread messages and unread conversations for the authenticated user (ideal for polling badges).
    /// </summary>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpGet("unread-count")]
    [ProducesResponseType(typeof(UnreadMessagesCountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UnreadMessagesCountResponse>> GetUnreadCount(CancellationToken cancellationToken)
    {
        var unreadCount = await conversationService.GetUnreadCountAsync(cancellationToken);
        return Ok(unreadCount);
    }

    /// <summary>
    /// Retrieves a single conversation summary (strictly accessible only to its two participants; returns 403 otherwise).
    /// </summary>
    /// <param name="conversationId">Conversation identifier.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpGet("{conversationId:int}")]
    [ProducesResponseType(typeof(ConversationSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConversationSummaryDto>> GetConversationById(
        int conversationId,
        CancellationToken cancellationToken)
    {
        var conversation = await conversationService.GetConversationByIdAsync(conversationId, cancellationToken);
        return Ok(conversation);
    }

    /// <summary>
    /// Starts a new conversation with a seller regarding a product (blocks self-conversations and enforces rate/length limits).
    /// </summary>
    /// <param name="request">Target seller ID, product ID, and initial message.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpPost]
    [ProducesResponseType(typeof(ConversationSummaryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<ConversationSummaryDto>> StartConversation(
        [FromBody] StartConversationRequest request,
        CancellationToken cancellationToken)
    {
        var conversation = await conversationService.StartConversationAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, conversation);
    }

    /// <summary>
    /// Retrieves paginated messages or incremental polling updates (via <c>afterMessageId</c> or <c>since</c>)
    /// within a conversation thread (strictly restricted to its two participants; returns 403 otherwise).
    /// </summary>
    /// <param name="conversationId">Conversation identifier.</param>
    /// <param name="query">Pagination, incremental polling cursor, and markAsRead parameters.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpGet("{conversationId:int}/messages")]
    [ProducesResponseType(typeof(PagedResponse<ChatMessageDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResponse<ChatMessageDto>>> GetMessages(
        int conversationId,
        [FromQuery] ConversationMessagesQuery query,
        CancellationToken cancellationToken)
    {
        var messages = await conversationService.GetMessagesAsync(conversationId, query, cancellationToken);
        return Ok(messages);
    }

    /// <summary>
    /// Sends a new message inside an existing buyer-seller conversation thread (enforces participant access, length, and rate limits).
    /// </summary>
    /// <param name="conversationId">Conversation identifier.</param>
    /// <param name="request">Message text content (1 to 2000 characters).</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpPost("{conversationId:int}/messages")]
    [ProducesResponseType(typeof(ChatMessageDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<ChatMessageDto>> SendMessage(
        int conversationId,
        [FromBody] SendMessageRequest request,
        CancellationToken cancellationToken)
    {
        var message = await conversationService.SendMessageAsync(conversationId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, message);
    }

    /// <summary>
    /// Explicitly marks all incoming unread messages in a conversation as read and returns the updated unread count.
    /// </summary>
    /// <param name="conversationId">Conversation identifier.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpPatch("{conversationId:int}/read")]
    [ProducesResponseType(typeof(MarkMessagesReadResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MarkMessagesReadResponse>> MarkConversationAsRead(
        int conversationId,
        CancellationToken cancellationToken)
    {
        var result = await conversationService.MarkConversationAsReadAsync(conversationId, cancellationToken);
        return Ok(result);
    }
}
