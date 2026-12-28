using FutureShopBackend.Api.Behavior;
using FutureShopBackend.Application.DTO.Behavior;
using FutureShopBackend.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FutureShopBackend.Api.Controllers;

[ApiController]
[Route("api/behavior/events")]
public sealed class BehaviorEventsController : ControllerBase
{
    private readonly IBehaviorEventService _behaviorEventService;
    private readonly ICurrentUserService _currentUser;

    public BehaviorEventsController(
        IBehaviorEventService behaviorEventService,
        ICurrentUserService currentUser)
    {
        _behaviorEventService = behaviorEventService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Ingests a validated and sanitized behavioral signal (product view, quick view, compare, wishlist, cart, search, filter).
    /// Requires either an authenticated user or a consented anonymous behavioral cookie.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting("behavior-ingest")]
    [HttpPost]
    [ProducesResponseType(typeof(TrackBehaviorEventResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Track(
        [FromBody] TrackBehaviorEventRequest request,
        CancellationToken ct)
    {
        var anonymousId = BehaviorCookieHelper.GetAnonymousId(HttpContext);
        var userId = _currentUser.UserId;

        var result = await _behaviorEventService.TrackAsync(anonymousId, userId, request, ct);
        return Accepted(result);
    }
}
