using System.Text.Json;
using System.Text.RegularExpressions;
using FutureShopBackend.Application.DTO.Behavior;
using FutureShopBackend.Domain.Enums;

namespace FutureShopBackend.Application.Validation;

/// <summary>
/// Validated and sanitized representation of an incoming behavioral event payload.
/// </summary>
public sealed record SanitizedBehaviorEvent(
    BehaviorEventType EventType,
    int? ProductId,
    int? CategoryId,
    string? SearchQuery,
    string? FiltersJson,
    string? Source);

/// <summary>
/// Strictly validates and sanitizes behavioral event payloads before persistence.
/// </summary>
public static partial class BehaviorEventSanitizer
{
    public const int MaxSearchQueryLength = 200;
    public const int MaxSourceLength = 50;
    public const int MaxFilterEntries = 15;
    public const int MaxFilterValueLength = 100;
    public const int MaxFiltersJsonLength = 2000;

    private static readonly HashSet<string> AllowedFilterKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "categoryId",
        "brandId",
        "minPrice",
        "maxPrice",
        "sellerType",
        "condition",
        "sort",
        "inStock",
        "hasDiscount",
        "city",
        "rating"
    };

    [GeneratedRegex("<[^>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex HtmlTagPattern();

    [GeneratedRegex(@"[\u0000-\u001F\u007F]+", RegexOptions.CultureInvariant)]
    private static partial Regex ControlCharsPattern();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespacePattern();

    [GeneratedRegex("[^a-zA-Z0-9_-]", RegexOptions.CultureInvariant)]
    private static partial Regex SourceDisallowedPattern();

    public static bool TryValidateAndSanitize(
        TrackBehaviorEventRequest? request,
        out SanitizedBehaviorEvent? sanitized,
        out string? error)
    {
        sanitized = null;
        error = null;

        if (request is null)
        {
            error = "Request body is required.";
            return false;
        }

        if (!TryParseEventType(request.EventType, out var eventType))
        {
            error = "Unsupported eventType. Allowed values: product_view, quick_view, add_to_compare, add_to_wishlist, add_to_cart, search, filter.";
            return false;
        }

        if (request.ProductId.HasValue && request.ProductId.Value <= 0)
        {
            error = "productId must be a positive integer.";
            return false;
        }

        if (request.CategoryId.HasValue && request.CategoryId.Value <= 0)
        {
            error = "categoryId must be a positive integer.";
            return false;
        }

        var searchQuery = SanitizeText(request.SearchQuery, MaxSearchQueryLength);
        var source = SanitizeSource(request.Source);
        var filtersJson = SanitizeFilters(request.Filters, out var filterCount);

        switch (eventType)
        {
            case BehaviorEventType.ProductView:
            case BehaviorEventType.QuickView:
            case BehaviorEventType.AddToCompare:
            case BehaviorEventType.AddToWishlist:
            case BehaviorEventType.AddToCart:
                if (!request.ProductId.HasValue)
                {
                    error = $"productId is required for '{eventType}' events.";
                    return false;
                }
                break;

            case BehaviorEventType.Search:
                if (string.IsNullOrEmpty(searchQuery))
                {
                    error = "A non-empty searchQuery is required for 'search' events.";
                    return false;
                }
                break;

            case BehaviorEventType.Filter:
                if (filterCount == 0 && !request.CategoryId.HasValue)
                {
                    error = "At least one allowed filter or categoryId is required for 'filter' events.";
                    return false;
                }
                break;
        }

        sanitized = new SanitizedBehaviorEvent(
            eventType,
            request.ProductId,
            request.CategoryId,
            searchQuery,
            filtersJson,
            source);

        return true;
    }

    public static bool TryParseEventType(string? raw, out BehaviorEventType eventType)
    {
        eventType = default;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var normalized = raw.Trim().ToLowerInvariant().Replace("-", "_");
        return normalized switch
        {
            "product_view" or "productview" => Assign(BehaviorEventType.ProductView, out eventType),
            "quick_view" or "quickview" => Assign(BehaviorEventType.QuickView, out eventType),
            "add_to_compare" or "addtocompare" => Assign(BehaviorEventType.AddToCompare, out eventType),
            "add_to_wishlist" or "addtowishlist" => Assign(BehaviorEventType.AddToWishlist, out eventType),
            "add_to_cart" or "addtocart" => Assign(BehaviorEventType.AddToCart, out eventType),
            "search" => Assign(BehaviorEventType.Search, out eventType),
            "filter" => Assign(BehaviorEventType.Filter, out eventType),
            _ => false
        };
    }

    public static string? SanitizeText(string? raw, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var cleaned = ControlCharsPattern().Replace(raw, " ");
        cleaned = HtmlTagPattern().Replace(cleaned, string.Empty);
        cleaned = cleaned.Replace("<", string.Empty).Replace(">", string.Empty);
        cleaned = WhitespacePattern().Replace(cleaned, " ").Trim();

        if (cleaned.Length == 0)
        {
            return null;
        }

        return cleaned.Length > maxLength ? cleaned[..maxLength] : cleaned;
    }

    public static string? SanitizeSource(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var cleaned = SourceDisallowedPattern().Replace(raw.Trim(), string.Empty).ToLowerInvariant();
        if (cleaned.Length == 0)
        {
            return null;
        }

        return cleaned.Length > MaxSourceLength ? cleaned[..MaxSourceLength] : cleaned;
    }

    public static string? SanitizeFilters(Dictionary<string, string?>? rawFilters, out int count)
    {
        count = 0;
        if (rawFilters is null || rawFilters.Count == 0)
        {
            return null;
        }

        var sanitized = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in rawFilters)
        {
            if (sanitized.Count >= MaxFilterEntries)
            {
                break;
            }

            if (string.IsNullOrWhiteSpace(key) || !AllowedFilterKeys.Contains(key.Trim()))
            {
                continue;
            }

            var cleanValue = SanitizeText(value, MaxFilterValueLength);
            if (cleanValue is null)
            {
                continue;
            }

            sanitized[key.Trim()] = cleanValue;
        }

        count = sanitized.Count;
        if (count == 0)
        {
            return null;
        }

        var json = JsonSerializer.Serialize(sanitized);
        return json.Length <= MaxFiltersJsonLength ? json : null;
    }

    private static bool Assign(BehaviorEventType value, out BehaviorEventType target)
    {
        target = value;
        return true;
    }
}
