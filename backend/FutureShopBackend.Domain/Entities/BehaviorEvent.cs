using FutureShopBackend.Domain.Enums;

namespace FutureShopBackend.Domain.Entities;

/// <summary>
/// Stores a single anonymized or user-attributed behavioral signal used for recommendations.
/// Kept strictly separate from security audit logs.
/// </summary>
public class BehaviorEvent
{
    public long Id { get; set; }

    /// <summary>
    /// 32-char hex anonymous cookie identifier (null if unavailable or not consented).
    /// </summary>
    public string? AnonymousId { get; set; }

    /// <summary>
    /// Authenticated user identifier, if the event occurred while signed in or after merge.
    /// </summary>
    public int? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    public BehaviorEventType EventType { get; set; }

    public int? ProductId { get; set; }
    public Product? Product { get; set; }

    public int? CategoryId { get; set; }
    public Category? Category { get; set; }

    public string? SearchQuery { get; set; }

    /// <summary>
    /// Sanitized JSON object containing only allowlisted filter keys and values.
    /// </summary>
    public string? FiltersJson { get; set; }

    /// <summary>
    /// Sanitized UI source label (e.g. "home", "catalog", "search", "product_page").
    /// </summary>
    public string? Source { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
