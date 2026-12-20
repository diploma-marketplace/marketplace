using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FutureShopBackend.Api.Controllers;

/// <summary>
/// Manages user notifications (including wishlist price-drop alerts), read receipts, and unread counters.
/// </summary>
[ApiController]
[Route("api/notifications")]
[Authorize(Roles = "User, Company, Admin")]
[Produces("application/json")]
[ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
public class NotificationsController(INotificationService notificationService) : ControllerBase
{
    /// <summary>
    /// Retrieves paginated notifications for the authenticated user (optionally filtered to unread only).
    /// </summary>
    /// <param name="query">Pagination and unread filter parameters.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<NotificationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResponse<NotificationDto>>> GetMyNotifications(
        [FromQuery] NotificationFilterQuery query,
        CancellationToken cancellationToken)
    {
        var notifications = await notificationService.GetMyNotificationsAsync(query, cancellationToken);
        return Ok(notifications);
    }

    /// <summary>
    /// Returns the total count of unread notifications for the authenticated user.
    /// </summary>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpGet("unread-count")]
    [ProducesResponseType(typeof(NotificationUnreadCountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<NotificationUnreadCountResponse>> GetUnreadCount(
        CancellationToken cancellationToken)
    {
        var count = await notificationService.GetUnreadCountAsync(cancellationToken);
        return Ok(count);
    }

    /// <summary>
    /// Marks a single notification owned by the authenticated user as read.
    /// </summary>
    /// <param name="notificationId">Notification identifier.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpPatch("{notificationId:int}/read")]
    [ProducesResponseType(typeof(NotificationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NotificationDto>> MarkAsRead(
        int notificationId,
        CancellationToken cancellationToken)
    {
        var updated = await notificationService.MarkAsReadAsync(notificationId, cancellationToken);
        return Ok(updated);
    }

    /// <summary>
    /// Marks all unread notifications for the authenticated user as read.
    /// </summary>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpPatch("read-all")]
    [ProducesResponseType(typeof(MarkAllNotificationsReadResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<MarkAllNotificationsReadResponse>> MarkAllAsRead(
        CancellationToken cancellationToken)
    {
        var result = await notificationService.MarkAllAsReadAsync(cancellationToken);
        return Ok(result);
    }
}
