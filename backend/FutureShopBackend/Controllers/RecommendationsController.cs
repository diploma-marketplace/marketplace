using FutureShopBackend.Api.Behavior;
using FutureShopBackend.Application.DTO.Behavior;
using FutureShopBackend.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FutureShopBackend.Api.Controllers;

[ApiController]
[Route("api/recommendations")]
public sealed class RecommendationsController : ControllerBase
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 50;

    private readonly IRecommendationScoringService _recommendationService;
    private readonly ICurrentUserService _currentUser;

    public RecommendationsController(
        IRecommendationScoringService recommendationService,
        ICurrentUserService currentUser)
    {
        _recommendationService = recommendationService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Returns paginated personalized recommendations with automatic fallback to popular products
    /// for new users without behavioral history.
    /// </summary>
    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType(typeof(RecommendationsResponse), StatusCodes.Status200OK)]
    public Task<ActionResult<RecommendationsResponse>> Get(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = DefaultPageSize,
        [FromQuery] int? categoryId = null,
        [FromQuery] int? excludeProductId = null,
        CancellationToken ct = default)
        => GetPagedRecommendationsAsync(page, pageSize, categoryId, excludeProductId, ct);

    /// <summary>
    /// Returns paginated recommendations tailored for the home page.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("home")]
    [ProducesResponseType(typeof(RecommendationsResponse), StatusCodes.Status200OK)]
    public Task<ActionResult<RecommendationsResponse>> GetForHome(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = DefaultPageSize,
        [FromQuery] int? categoryId = null,
        CancellationToken ct = default)
        => GetPagedRecommendationsAsync(page, pageSize, categoryId, excludeProductId: null, ct);

    /// <summary>
    /// Returns paginated recommendations for a product card page, automatically excluding the viewed product.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("product/{productId:int}")]
    [ProducesResponseType(typeof(RecommendationsResponse), StatusCodes.Status200OK)]
    public Task<ActionResult<RecommendationsResponse>> GetForProduct(
        int productId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = DefaultPageSize,
        [FromQuery] int? categoryId = null,
        CancellationToken ct = default)
        => GetPagedRecommendationsAsync(page, pageSize, categoryId, excludeProductId: productId, ct);

    private async Task<ActionResult<RecommendationsResponse>> GetPagedRecommendationsAsync(
        int page,
        int pageSize,
        int? categoryId,
        int? excludeProductId,
        CancellationToken ct)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var offset = (safePage - 1) * safePageSize;

        var userId = _currentUser.UserId;
        var anonymousId = userId.HasValue
            ? null
            : BehaviorCookieHelper.GetAnonymousId(HttpContext);

        var query = new RecommendationQuery(
            UserId: userId,
            AnonymousId: anonymousId,
            ExcludeProductId: excludeProductId,
            CategoryId: categoryId,
            Limit: safePageSize,
            Offset: offset);

        var result = await _recommendationService.GetRecommendationsAsync(query, ct);

        var totalPages = result.TotalCount == 0
            ? 0
            : (int)Math.Ceiling(result.TotalCount / (double)safePageSize);

        var response = new RecommendationsResponse(
            Items: result.Items,
            Page: safePage,
            PageSize: safePageSize,
            TotalCount: result.TotalCount,
            TotalPages: totalPages,
            HasNextPage: safePage < totalPages,
            IsPersonalized: result.IsPersonalized,
            Strategy: result.Strategy);

        return Ok(response);
    }
}
