using FutureShopBackend.Domain.Enums;

namespace FutureShopBackend.Application.Behavior;

/// <summary>
/// Configuration for behavioral event deduplication windows and retention (TTL).
/// </summary>
public sealed class BehaviorTrackingOptions
{
    public const string SectionName = "BehaviorTracking";

    /// <summary>
    /// Number of days to retain behavioral events before TTL expiration.
    /// </summary>
    public int EventTtlDays { get; set; } = 90;

    /// <summary>
    /// Deduplication window in minutes for product_view events (prevents page refresh inflation).
    /// </summary>
    public int ProductViewDedupMinutes { get; set; } = 30;

    /// <summary>
    /// Deduplication window in minutes for quick_view events.
    /// </summary>
    public int QuickViewDedupMinutes { get; set; } = 10;

    /// <summary>
    /// Deduplication window in minutes for search events with the same query.
    /// </summary>
    public int SearchDedupMinutes { get; set; } = 5;

    /// <summary>
    /// Deduplication window in minutes for filter events with the same category/filters.
    /// </summary>
    public int FilterDedupMinutes { get; set; } = 5;

    /// <summary>
    /// Deduplication window in minutes for add_to_compare, add_to_wishlist, add_to_cart (prevents double-click/retry).
    /// </summary>
    public int ActionDedupMinutes { get; set; } = 2;

    /// <summary>
    /// Interval in hours between background TTL cleanup runs.
    /// </summary>
    public int CleanupIntervalHours { get; set; } = 6;

    /// <summary>
    /// Returns the deduplication window for the specified behavioral event type.
    /// </summary>
    public TimeSpan GetDedupWindow(BehaviorEventType eventType) => eventType switch
    {
        BehaviorEventType.ProductView => TimeSpan.FromMinutes(Math.Max(0, ProductViewDedupMinutes)),
        BehaviorEventType.QuickView => TimeSpan.FromMinutes(Math.Max(0, QuickViewDedupMinutes)),
        BehaviorEventType.Search => TimeSpan.FromMinutes(Math.Max(0, SearchDedupMinutes)),
        BehaviorEventType.Filter => TimeSpan.FromMinutes(Math.Max(0, FilterDedupMinutes)),
        BehaviorEventType.AddToCompare => TimeSpan.FromMinutes(Math.Max(0, ActionDedupMinutes)),
        BehaviorEventType.AddToWishlist => TimeSpan.FromMinutes(Math.Max(0, ActionDedupMinutes)),
        BehaviorEventType.AddToCart => TimeSpan.FromMinutes(Math.Max(0, ActionDedupMinutes)),
        _ => TimeSpan.Zero
    };

    /// <summary>
    /// Returns the UTC timestamp cutoff before which events are considered expired.
    /// </summary>
    public DateTime GetExpirationCutoff(DateTime utcNow)
    {
        var days = Math.Max(1, EventTtlDays);
        return utcNow.AddDays(-days);
    }
}
