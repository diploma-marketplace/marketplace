namespace FutureShopBackend.Application.DTO.Behavior;

/// <summary>
/// Request payload for ingesting a single behavioral event.
/// </summary>
public sealed class TrackBehaviorEventRequest
{
    /// <summary>
    /// Event type: product_view, quick_view, add_to_compare, add_to_wishlist, add_to_cart, search, filter.
    /// </summary>
    public string EventType { get; set; } = string.Empty;

    public int? ProductId { get; set; }
    public int? CategoryId { get; set; }
    public string? SearchQuery { get; set; }
    public Dictionary<string, string?>? Filters { get; set; }
    public string? Source { get; set; }
}

/// <summary>
/// Response returned after attempting to track a behavioral event.
/// </summary>
public sealed record TrackBehaviorEventResponse(
    bool Accepted,
    long? EventId = null,
    string? Reason = null);

/// <summary>
/// Response returned after deleting behavioral events on user request.
/// </summary>
public sealed record DeleteBehaviorDataResponse(
    int DeletedCount,
    bool CookieCleared);
