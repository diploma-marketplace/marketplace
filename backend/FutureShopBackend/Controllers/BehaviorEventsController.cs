using FutureShopBackend.Api.Behavior;
using FutureShopBackend.Application.DTO.Behavior;
using FutureShopBackend.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace FutureShopBackend.Api.Controllers;

[ApiController]
[Route("api/behavior/events")]
public sealed class BehaviorEventsController : ControllerBase
{
    private readonly IBehaviorEventService _behaviorEventService;
    private readonly ICurrentUserService _currentUser;
    private readonly BehaviorCookieOptions _cookieOptions;
    private readonly IWebHostEnvironment _env;

    public BehaviorEventsController(
        IBehaviorEventService behaviorEventService,
        ICurrentUserService currentUser,
        IOptions<BehaviorCookieOptions> cookieOptions,
        IWebHostEnvironment env)
    {
        _behaviorEventService = behaviorEventService;
        _currentUser = currentUser;
        _cookieOptions = cookieOptions.Value;
        _env = env;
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

    /// <summary>
    /// Deletes the caller's own behavioral events (separate from audit logs) and clears the anonymous behavioral cookie.
    /// Authenticated users delete their own history (and any unassigned events from their current cookie);
    /// anonymous callers delete only unassigned events matching their validated behavioral cookie.
    /// </summary>
    [AllowAnonymous]
    [HttpDelete]
    [ProducesResponseType(typeof(DeleteBehaviorDataResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteMyData(CancellationToken ct)
    {
        var anonymousId = BehaviorCookieHelper.GetAnonymousId(HttpContext);

        // Allow deleting anonymous history by a valid existing cookie even if consent was just revoked.
        var hasCookie = HttpContext.Request.Cookies.TryGetValue(_cookieOptions.CookieName, out var rawCookie);
        if (string.IsNullOrEmpty(anonymousId) &&
            hasCookie &&
            BehaviorCookieHelper.TryValidateAnonymousId(rawCookie, out var validatedCookieId))
        {
            anonymousId = validatedCookieId;
        }

        var deletedCount = await _behaviorEventService.DeleteUserEventsAsync(anonymousId, _currentUser.UserId, ct);

        if (hasCookie)
        {
            BehaviorCookieHelper.DeleteAnonymousIdCookie(HttpContext, _cookieOptions, _env.IsDevelopment());
        }

        return Ok(new DeleteBehaviorDataResponse(deletedCount, CookieCleared: hasCookie));
    }
}
