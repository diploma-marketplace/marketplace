using System.Text.Json;
using FutureShopBackend.Application.DTO.Behavior;
using FutureShopBackend.Application.Validation;
using FutureShopBackend.Domain.Enums;

namespace FutureShopBackend.Tests.Behavior;

public class BehaviorEventSanitizerTests
{
    [Theory]
    [InlineData("product_view", BehaviorEventType.ProductView)]
    [InlineData("QUICK_VIEW", BehaviorEventType.QuickView)]
    [InlineData("add-to-compare", BehaviorEventType.AddToCompare)]
    [InlineData("addToWishlist", BehaviorEventType.AddToWishlist)]
    [InlineData("add_to_cart", BehaviorEventType.AddToCart)]
    [InlineData("search", BehaviorEventType.Search)]
    [InlineData("filter", BehaviorEventType.Filter)]
    public void TryValidateAndSanitize_ParsesSupportedEventTypes(string rawType, BehaviorEventType expected)
    {
        var request = new TrackBehaviorEventRequest
        {
            EventType = rawType,
            ProductId = expected is BehaviorEventType.Search or BehaviorEventType.Filter ? null : 42,
            CategoryId = expected == BehaviorEventType.Filter ? 7 : null,
            SearchQuery = expected == BehaviorEventType.Search ? "laptop" : null
        };

        var ok = BehaviorEventSanitizer.TryValidateAndSanitize(request, out var sanitized, out var error);

        Assert.True(ok, error);
        Assert.NotNull(sanitized);
        Assert.Equal(expected, sanitized!.EventType);
    }

    [Fact]
    public void TryValidateAndSanitize_RejectsUnsupportedEventType()
    {
        var request = new TrackBehaviorEventRequest { EventType = "drop_table", ProductId = 1 };

        var ok = BehaviorEventSanitizer.TryValidateAndSanitize(request, out _, out var error);

        Assert.False(ok);
        Assert.Contains("Unsupported eventType", error);
    }

    [Fact]
    public void TryValidateAndSanitize_RequiresProductIdForProductEvents()
    {
        var request = new TrackBehaviorEventRequest { EventType = "product_view" };

        var ok = BehaviorEventSanitizer.TryValidateAndSanitize(request, out _, out var error);

        Assert.False(ok);
        Assert.Contains("productId is required", error);
    }

    [Fact]
    public void TryValidateAndSanitize_SanitizesSearchQueryAndCapsLength()
    {
        var dirty = "  <b>iphone\t15</b>\u0000  <script>alert(1)</script>  " + new string('a', 250);
        var request = new TrackBehaviorEventRequest
        {
            EventType = "search",
            SearchQuery = dirty,
            Source = "Home Page!!<>"
        };

        var ok = BehaviorEventSanitizer.TryValidateAndSanitize(request, out var sanitized, out _);

        Assert.True(ok);
        Assert.NotNull(sanitized);
        Assert.NotNull(sanitized!.SearchQuery);
        Assert.DoesNotContain("<", sanitized.SearchQuery);
        Assert.DoesNotContain(">", sanitized.SearchQuery);
        Assert.DoesNotContain("\u0000", sanitized.SearchQuery);
        Assert.Equal(BehaviorEventSanitizer.MaxSearchQueryLength, sanitized.SearchQuery!.Length);
        Assert.Equal("homepage", sanitized.Source);
    }

    [Fact]
    public void TryValidateAndSanitize_FiltersAllowlistAndStripsDangerousChars()
    {
        var request = new TrackBehaviorEventRequest
        {
            EventType = "filter",
            Filters = new Dictionary<string, string?>
            {
                ["minPrice"] = "1000",
                ["sellerType"] = "<b>fop</b>",
                ["password"] = "secret-should-be-dropped",
                ["city"] = "   "
            }
        };

        var ok = BehaviorEventSanitizer.TryValidateAndSanitize(request, out var sanitized, out _);

        Assert.True(ok);
        Assert.NotNull(sanitized?.FiltersJson);

        var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(sanitized!.FiltersJson!);
        Assert.NotNull(parsed);
        Assert.Equal(2, parsed!.Count);
        Assert.Equal("1000", parsed["minPrice"]);
        Assert.Equal("fop", parsed["sellerType"]);
        Assert.False(parsed.ContainsKey("password"));
    }

    [Fact]
    public void TryValidateAndSanitize_RejectsFilterEventWithoutValidFiltersOrCategory()
    {
        var request = new TrackBehaviorEventRequest
        {
            EventType = "filter",
            Filters = new Dictionary<string, string?> { ["unknownKey"] = "value" }
        };

        var ok = BehaviorEventSanitizer.TryValidateAndSanitize(request, out _, out var error);

        Assert.False(ok);
        Assert.Contains("allowed filter", error);
    }
}
