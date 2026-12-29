using FutureShopBackend.Application.Behavior;
using FutureShopBackend.Domain.Enums;

namespace FutureShopBackend.Tests.Behavior;

public sealed class BehaviorTrackingOptionsTests
{
    [Fact]
    public void GetDedupWindow_ReturnsExpectedDefaults()
    {
        var options = new BehaviorTrackingOptions();

        Assert.Equal(TimeSpan.FromMinutes(30), options.GetDedupWindow(BehaviorEventType.ProductView));
        Assert.Equal(TimeSpan.FromMinutes(10), options.GetDedupWindow(BehaviorEventType.QuickView));
        Assert.Equal(TimeSpan.FromMinutes(5), options.GetDedupWindow(BehaviorEventType.Search));
        Assert.Equal(TimeSpan.FromMinutes(5), options.GetDedupWindow(BehaviorEventType.Filter));
        Assert.Equal(TimeSpan.FromMinutes(2), options.GetDedupWindow(BehaviorEventType.AddToCompare));
        Assert.Equal(TimeSpan.FromMinutes(2), options.GetDedupWindow(BehaviorEventType.AddToWishlist));
        Assert.Equal(TimeSpan.FromMinutes(2), options.GetDedupWindow(BehaviorEventType.AddToCart));
    }

    [Fact]
    public void GetDedupWindow_NegativeValuesClampToZero()
    {
        var options = new BehaviorTrackingOptions
        {
            ProductViewDedupMinutes = -10,
            ActionDedupMinutes = -5
        };

        Assert.Equal(TimeSpan.Zero, options.GetDedupWindow(BehaviorEventType.ProductView));
        Assert.Equal(TimeSpan.Zero, options.GetDedupWindow(BehaviorEventType.AddToCart));
    }

    [Fact]
    public void GetExpirationCutoff_UsesEventTtlDays()
    {
        var options = new BehaviorTrackingOptions { EventTtlDays = 30 };
        var now = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);

        var cutoff = options.GetExpirationCutoff(now);

        Assert.Equal(now.AddDays(-30), cutoff);
    }

    [Fact]
    public void GetExpirationCutoff_NonPositiveTtlClampsToOneDay()
    {
        var options = new BehaviorTrackingOptions { EventTtlDays = 0 };
        var now = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);

        var cutoff = options.GetExpirationCutoff(now);

        Assert.Equal(now.AddDays(-1), cutoff);
    }
}
