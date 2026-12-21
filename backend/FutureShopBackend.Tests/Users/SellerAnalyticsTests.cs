using FluentAssertions;
using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Services;
using FutureShopBackend.Tests.TestHelpers;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace FutureShopBackend.Tests.Users;

/// <summary>
/// Unit tests for real product view counting, wishlist counts, sales/revenue-by-period aggregation,
/// conversion rate calculation, popular product rankings, and Company vs User/FOP analytics role gating.
/// </summary>
public class SellerAnalyticsTests
{
    private static Mock<IPhotoUploadService> CreatePhotoMock() => new();

    private static UserManager<ApplicationUser> CreateMockUserManager()
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        return new UserManager<ApplicationUser>(
            store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
    }

    private static Mock<ICurrentUserService> CreateUserMock(int? userId, bool isAdmin = false)
    {
        var mock = new Mock<ICurrentUserService>();
        mock.Setup(c => c.IsAuthenticated).Returns(userId.HasValue);
        mock.Setup(c => c.UserId).Returns(userId);
        mock.Setup(c => c.IsAdmin).Returns(isAdmin);
        return mock;
    }

    [Fact]
    public async Task ProductViews_IncrementOnlyForExternalPublicViews_NotForOwnerAdminOrMutations()
    {
        using var db = TestDbContextFactory.Create(nameof(ProductViews_IncrementOnlyForExternalPublicViews_NotForOwnerAdminOrMutations));
        await TestDbContextFactory.SeedTestDataAsync(db);

        // Company (30) creates a product
        var companyCatalog = new CatalogService(db, CreateUserMock(30).Object, CreatePhotoMock().Object);
        var created = await companyCatalog.CreateProductAsync(new UpsertProductRequest
        {
            Title = "Analytics Phone",
            Description = "Flagship smartphone for view tracking tests.",
            CategoryId = 1,
            PriceUah = 15000m,
            Condition = ProductCondition.New,
            StockQuantity = 10,
            ImageUrls = ["https://example.com/phone.png"]
        });

        // Create itself does not inflate views
        (await db.Products.AsNoTracking().FirstAsync(p => p.Id == created.Id)).ViewsCount.Should().Be(0);

        // Seller viewing own listing or updating it does not inflate views
        await companyCatalog.GetProductByIdAsync(created.Id);
        await companyCatalog.UpdateProductAsync(created.Id, new UpsertProductRequest
        {
            Title = "Analytics Phone Pro",
            Description = "Updated description.",
            CategoryId = 1,
            PriceUah = 14900m,
            Condition = ProductCondition.New,
            StockQuantity = 10,
            ImageUrls = ["https://example.com/phone.png"]
        });
        (await db.Products.AsNoTracking().FirstAsync(p => p.Id == created.Id)).ViewsCount.Should().Be(0);

        // Admin viewing for moderation does not inflate views
        var adminCatalog = new CatalogService(db, CreateUserMock(1, isAdmin: true).Object, CreatePhotoMock().Object);
        await adminCatalog.GetProductByIdAsync(created.Id);
        (await db.Products.AsNoTracking().FirstAsync(p => p.Id == created.Id)).ViewsCount.Should().Be(0);

        // Guest PDP view (+1), Buyer PDP view (+1), Buyer QuickView (+1) -> total 3 real views
        var guestCatalog = new CatalogService(db, CreateUserMock(null).Object, CreatePhotoMock().Object);
        var buyerCatalog = new CatalogService(db, CreateUserMock(10).Object, CreatePhotoMock().Object);

        await guestCatalog.GetProductByIdAsync(created.Id);
        await buyerCatalog.GetProductByIdAsync(created.Id);
        await buyerCatalog.GetProductQuickViewAsync(created.Id);

        (await db.Products.AsNoTracking().FirstAsync(p => p.Id == created.Id)).ViewsCount.Should().Be(3);

        var stats = await companyCatalog.GetProductStatisticsAsync(created.Id);
        stats.ViewsCount.Should().Be(3);
        stats.WishlistAdditionsCount.Should().Be(0);
        stats.ConversionRatePercent.Should().Be(0m);
    }

    [Fact]
    public async Task CompanyAnalytics_ComputesRealSalesExcludingCancelledReturned_RevenueByPeriod_Conversion_AndTopProducts()
    {
        using var db = TestDbContextFactory.Create(nameof(CompanyAnalytics_ComputesRealSalesExcludingCancelledReturned_RevenueByPeriod_Conversion_AndTopProducts));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var nowUtc = DateTime.UtcNow;

        // Company (30) has 3 products:
        // P1: high sales (5 units across 2 orders), moderate views (20)
        // P2: highest views (100), low sales (1 unit across 1 order)
        // P3: medium views (50), 0 valid sales (only cancelled/returned orders)
        db.Products.AddRange(
            new Product { Id = 901, SellerId = 30, CategoryId = 1, Title = "Best Seller Laptop", Price = 10000m, StockQuantity = 20, ViewsCount = 20, CreatedAt = nowUtc.AddDays(-60) },
            new Product { Id = 902, SellerId = 30, CategoryId = 1, Title = "Viral Monitor", Price = 5000m, StockQuantity = 20, ViewsCount = 100, CreatedAt = nowUtc.AddDays(-60) },
            new Product { Id = 903, SellerId = 30, CategoryId = 1, Title = "Window Shopped Mouse", Price = 1000m, StockQuantity = 20, ViewsCount = 50, CreatedAt = nowUtc.AddDays(-60) });

        // Real wishlist additions: P1=2, P2=1, P3=0 -> total 3
        db.Wishlists.AddRange(
            new WishlistItem { UserId = 10, ProductId = 901, CreatedAt = nowUtc },
            new WishlistItem { UserId = 20, ProductId = 901, CreatedAt = nowUtc },
            new WishlistItem { UserId = 10, ProductId = 902, CreatedAt = nowUtc });

        // Orders across periods:
        // O1 (2 hours ago, Paid): P1 x 2 @ 10000 = 20,000 (Day + Week + Month + Total)
        // O2 (4 days ago, Completed): P1 x 3 @ 10000 = 30,000 (Week + Month + Total)
        // O3 (15 days ago, Delivered): P2 x 1 @ 5000 = 5,000 (Month + Total)
        // O4 (45 days ago, Completed): P2 x 2 @ 5000 = 10,000 (Total only — outside 30-day Month window)
        // O5 (1 hour ago, Cancelled): P3 x 10 @ 1000 = 10,000 (MUST BE EXCLUDED!)
        // O6 (2 days ago, Returned): P3 x 4 @ 1000 = 4,000 (MUST BE EXCLUDED!)
        db.Orders.AddRange(
            new Order
            {
                Id = 501, UserId = 10, TotalPrice = 20000m, ShippingAddress = "Kyiv",
                OrderStatus = OrderStatus.Paid, PaymentStatus = PaymentStatus.Succeeded, CreatedAt = nowUtc.AddHours(-2),
                Items = [new OrderItem { ProductId = 901, SellerId = 30, Quantity = 2, PriceAtPurchase = 10000m, OrderStatus = OrderStatus.Paid }]
            },
            new Order
            {
                Id = 502, UserId = 10, TotalPrice = 30000m, ShippingAddress = "Kyiv",
                OrderStatus = OrderStatus.Completed, PaymentStatus = PaymentStatus.Succeeded, CreatedAt = nowUtc.AddDays(-4),
                Items = [new OrderItem { ProductId = 901, SellerId = 30, Quantity = 3, PriceAtPurchase = 10000m, OrderStatus = OrderStatus.Completed }]
            },
            new Order
            {
                Id = 503, UserId = 20, TotalPrice = 5000m, ShippingAddress = "Lviv",
                OrderStatus = OrderStatus.Delivered, PaymentStatus = PaymentStatus.Succeeded, CreatedAt = nowUtc.AddDays(-15),
                Items = [new OrderItem { ProductId = 902, SellerId = 30, Quantity = 1, PriceAtPurchase = 5000m, OrderStatus = OrderStatus.Delivered }]
            },
            new Order
            {
                Id = 504, UserId = 20, TotalPrice = 10000m, ShippingAddress = "Lviv",
                OrderStatus = OrderStatus.Completed, PaymentStatus = PaymentStatus.Succeeded, CreatedAt = nowUtc.AddDays(-45),
                Items = [new OrderItem { ProductId = 902, SellerId = 30, Quantity = 2, PriceAtPurchase = 5000m, OrderStatus = OrderStatus.Completed }]
            },
            new Order
            {
                Id = 505, UserId = 10, TotalPrice = 10000m, ShippingAddress = "Kyiv",
                OrderStatus = OrderStatus.Cancelled, PaymentStatus = PaymentStatus.Pending, CreatedAt = nowUtc.AddHours(-1),
                Items = [new OrderItem { ProductId = 903, SellerId = 30, Quantity = 10, PriceAtPurchase = 1000m, OrderStatus = OrderStatus.Cancelled }]
            },
            new Order
            {
                Id = 506, UserId = 10, TotalPrice = 4000m, ShippingAddress = "Kyiv",
                OrderStatus = OrderStatus.Returned, PaymentStatus = PaymentStatus.Refunded, CreatedAt = nowUtc.AddDays(-2),
                Items = [new OrderItem { ProductId = 903, SellerId = 30, Quantity = 4, PriceAtPurchase = 1000m, OrderStatus = OrderStatus.Returned }]
            });
        await db.SaveChangesAsync();

        var companyUserService = new UserService(db, CreateMockUserManager(), CreateUserMock(30).Object);

        // Act: Week period requested
        var analytics = await companyUserService.GetMySellerAnalyticsAsync(AnalyticsPeriod.Week, topLimit: 2);

        // Assert tier & basic metrics
        analytics.AnalyticsTier.Should().Be(SellerAnalyticsTier.Extended);
        analytics.IsExtendedAnalytics.Should().BeTrue();
        analytics.ActiveListingsCount.Should().Be(3);
        analytics.TotalProductViews.Should().Be(170); // 20 + 100 + 50
        analytics.TotalWishlistAdditions.Should().Be(3); // 2 + 1 + 0

        // Assert sales excluding cancelled (O5) and returned (O6)
        analytics.CompletedOrdersCount.Should().Be(4); // O1, O2, O3, O4
        analytics.TotalUnitsSold.Should().Be(8);       // 2 + 3 + 1 + 2
        analytics.TotalRevenueUah.Should().Be(65000m); // 20k + 30k + 5k + 10k

        // Conversion = 4 orders / 170 views * 100 = 2.35%
        analytics.ConversionRatePercent.Should().Be(2.35m);

        // Revenue by period: Day=20k, Week=50k, Month=55k
        analytics.RevenueByPeriod.Should().NotBeNull();
        analytics.RevenueByPeriod!.SelectedPeriod.Should().Be(AnalyticsPeriod.Week);
        analytics.RevenueByPeriod.DayUah.Should().Be(20000m);
        analytics.RevenueByPeriod.WeekUah.Should().Be(50000m);
        analytics.RevenueByPeriod.MonthUah.Should().Be(55000m);
        analytics.RevenueByPeriod.SelectedPeriodRevenueUah.Should().Be(50000m);
        analytics.RevenueByPeriod.SelectedPeriodOrdersCount.Should().Be(2);
        analytics.RevenueByPeriod.SelectedPeriodUnitsSold.Should().Be(5);
        analytics.RevenueByPeriod.Timeline.Should().HaveCount(2);

        // Top products by sales: P1 (5 units) -> P2 (3 units)
        analytics.TopProductsBySales.Should().HaveCount(2);
        analytics.TopProductsBySales![0].ProductId.Should().Be(901);
        analytics.TopProductsBySales[0].UnitsSold.Should().Be(5);
        analytics.TopProductsBySales[0].OrdersCount.Should().Be(2);
        analytics.TopProductsBySales[0].ConversionRatePercent.Should().Be(10.00m); // 2 / 20 * 100
        analytics.TopProductsBySales[1].ProductId.Should().Be(902);
        analytics.TopProductsBySales[1].UnitsSold.Should().Be(3);

        // Top products by views: P2 (100 views) -> P3 (50 views)
        analytics.TopProductsByViews.Should().HaveCount(2);
        analytics.TopProductsByViews![0].ProductId.Should().Be(902);
        analytics.TopProductsByViews[0].ViewsCount.Should().Be(100);
        analytics.TopProductsByViews[1].ProductId.Should().Be(903);
        analytics.TopProductsByViews[1].ViewsCount.Should().Be(50);
        analytics.TopProductsByViews[1].UnitsSold.Should().Be(0);

        // Per-product stats for Company includes extended metrics
        var companyCatalog = new CatalogService(db, CreateUserMock(30).Object, CreatePhotoMock().Object);
        var p1Stats = await companyCatalog.GetProductStatisticsAsync(901);
        p1Stats.IsExtendedAnalytics.Should().BeTrue();
        p1Stats.ViewsCount.Should().Be(20);
        p1Stats.WishlistAdditionsCount.Should().Be(2);
        p1Stats.OrdersCount.Should().Be(2);
        p1Stats.CompletedSalesCount.Should().Be(5);
        p1Stats.RevenueUah.Should().Be(50000m);
        p1Stats.ConversionRatePercent.Should().Be(10.00m);
    }

    [Theory]
    [InlineData(10)] // Regular User
    [InlineData(20)] // Verified FOP (RoleId 3)
    public async Task UserAndFopAnalytics_ReceiveBasicTierOnly_AndAreBlockedFromExtendedEndpoint(int sellerId)
    {
        using var db = TestDbContextFactory.Create($"{nameof(UserAndFopAnalytics_ReceiveBasicTierOnly_AndAreBlockedFromExtendedEndpoint)}_{sellerId}");
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Products.Add(new Product
        {
            Id = 950,
            SellerId = sellerId,
            CategoryId = 1,
            Title = "Used Camera",
            Price = 4000m,
            StockQuantity = 1,
            ViewsCount = 42,
            CreatedAt = DateTime.UtcNow.AddDays(-5)
        });
        db.Wishlists.Add(new WishlistItem { UserId = 30, ProductId = 950, CreatedAt = DateTime.UtcNow });
        db.Orders.Add(new Order
        {
            Id = 601,
            UserId = sellerId == 10 ? 20 : 10,
            TotalPrice = 4000m,
            ShippingAddress = "Kyiv",
            OrderStatus = OrderStatus.Completed,
            PaymentStatus = PaymentStatus.Succeeded,
            CreatedAt = DateTime.UtcNow,
            Items = [new OrderItem { ProductId = 950, SellerId = sellerId, Quantity = 1, PriceAtPurchase = 4000m, OrderStatus = OrderStatus.Completed }]
        });
        await db.SaveChangesAsync();

        var userService = new UserService(db, CreateMockUserManager(), CreateUserMock(sellerId).Object);
        var catalogService = new CatalogService(db, CreateUserMock(sellerId).Object, CreatePhotoMock().Object);

        // Basic analytics: real views & real wishlist additions only, NO extended sales/revenue/conversion/top products
        var basic = await userService.GetMySellerAnalyticsAsync(AnalyticsPeriod.Day);
        basic.AnalyticsTier.Should().Be(SellerAnalyticsTier.Basic);
        basic.IsExtendedAnalytics.Should().BeFalse();
        basic.ActiveListingsCount.Should().Be(1);
        basic.TotalProductViews.Should().Be(42);
        basic.TotalWishlistAdditions.Should().Be(1);
        basic.ListingStats.Should().ContainSingle(l => l.ProductId == 950 && l.ViewsCount == 42 && l.WishlistAdditionsCount == 1);

        basic.CompletedOrdersCount.Should().BeNull();
        basic.TotalUnitsSold.Should().BeNull();
        basic.ConversionRatePercent.Should().BeNull();
        basic.TotalRevenueUah.Should().BeNull();
        basic.RevenueByPeriod.Should().BeNull();
        basic.TopProductsBySales.Should().BeNull();
        basic.TopProductsByViews.Should().BeNull();

        // Product stats endpoint also restricts extended fields for User/FOP
        var productStats = await catalogService.GetProductStatisticsAsync(950);
        productStats.IsExtendedAnalytics.Should().BeFalse();
        productStats.ViewsCount.Should().Be(42);
        productStats.WishlistAdditionsCount.Should().Be(1);
        productStats.OrdersCount.Should().BeNull();
        productStats.CompletedSalesCount.Should().BeNull();
        productStats.RevenueUah.Should().BeNull();
        productStats.ConversionRatePercent.Should().BeNull();

        // Dedicated extended endpoint strictly throws 403 Forbidden
        await FluentActions.Invoking(() => userService.GetMyExtendedSellerAnalyticsAsync())
            .Should().ThrowAsync<ForbiddenException>()
            .Where(ex => ex.Code == "EXTENDED_ANALYTICS_COMPANY_ONLY");
    }
}
