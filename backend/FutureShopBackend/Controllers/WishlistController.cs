using FutureShopBackend.Application.DTO.Commerce;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FutureShopBackend.Api.Controllers;

/// <summary>
/// Manages the buyer's wishlist with price-change tracking since addition.
/// </summary>
[ApiController]
[Route("api/wishlist")]
[Authorize(Roles = "User")]
[Produces("application/json")]
[ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
public class WishlistController(IWishlistService wishlistService) : ControllerBase
{
    /// <summary>
    /// Retrieves the authenticated user's wishlist items including price-drop indicators.
    /// </summary>
    /// <param name="query">Pagination parameters.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<WishlistItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResponse<WishlistItemDto>>> GetMyWishlist(
        [FromQuery] PaginationQuery query,
        CancellationToken cancellationToken)
    {
        var wishlist = await wishlistService.GetMyWishlistAsync(query, cancellationToken);
        return Ok(wishlist);
    }

    /// <summary>
    /// Adds a product to the authenticated user's wishlist and records its current price for future price-drop tracking.
    /// </summary>
    /// <param name="productId">Product identifier.</param>
    /// <param name="trackPriceDrop">Whether to subscribe to price-drop notifications for this product (default true).</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpPost("{productId:int}")]
    [ProducesResponseType(typeof(WishlistItemDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WishlistItemDto>> AddToWishlist(
        int productId,
        [FromQuery] bool trackPriceDrop = true,
        CancellationToken cancellationToken = default)
    {
        var item = await wishlistService.AddToWishlistAsync(productId, trackPriceDrop, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, item);
    }

    /// <summary>
    /// Enables or disables price-drop notifications for a product saved in the authenticated user's wishlist.
    /// </summary>
    /// <param name="productId">Product identifier.</param>
    /// <param name="request">Tracking preference update.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpPatch("{productId:int}/tracking")]
    [ProducesResponseType(typeof(WishlistItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WishlistItemDto>> UpdateWishlistTracking(
        int productId,
        [FromBody] UpdateWishlistTrackingRequest request,
        CancellationToken cancellationToken)
    {
        var item = await wishlistService.UpdateWishlistTrackingAsync(productId, request.TrackPriceDrop, cancellationToken);
        return Ok(item);
    }

    /// <summary>
    /// Removes a product from the authenticated user's wishlist.
    /// </summary>
    /// <param name="productId">Product identifier.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpDelete("{productId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveFromWishlist(
        int productId,
        CancellationToken cancellationToken)
    {
        await wishlistService.RemoveFromWishlistAsync(productId, cancellationToken);
        return NoContent();
    }
}
