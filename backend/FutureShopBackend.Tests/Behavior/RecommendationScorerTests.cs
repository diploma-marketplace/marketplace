using FutureShopBackend.Application.Behavior;
using FutureShopBackend.Domain.Enums;
using Xunit;

namespace FutureShopBackend.Tests.Behavior;

public class RecommendationScorerTests
{
    private readonly RecommendationScoringOptions _options = new();
    private readonly DateTime _now = new(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void IsEligible_ExcludesDeletedInactiveAndOutOfStockProducts()
    {
        var active = CreateCandidate(1, isDeleted: false, status: ProductStatus.Active, stock: 5);
        var deleted = CreateCandidate(2, isDeleted: true, status: ProductStatus.Active, stock: 5);
        var hidden = CreateCandidate(3, isDeleted: false, status: ProductStatus.Hidden, stock: 5);
        var outOfStock = CreateCandidate(4, isDeleted: false, status: ProductStatus.Active, stock: 0);

        Assert.True(RecommendationScorer.IsEligible(active));
        Assert.False(RecommendationScorer.IsEligible(active, excludeProductId: 1));
        Assert.False(RecommendationScorer.IsEligible(deleted));
        Assert.False(RecommendationScorer.IsEligible(hidden));
        Assert.False(RecommendationScorer.IsEligible(outOfStock));
    }

    [Fact]
    public void ScoreCandidate_PrioritizesMatchingCategoryPriceAndSellerType()
    {
        var signals = new[]
        {
            new BehaviorSignalSnapshot(
                BehaviorEventType.AddToCart,
                ProductId: 100,
                CategoryId: 10,
                ProductPrice: 1000m,
                SellerType: SellerType.Marketplace,
                IsMarketplace: true,
                CreatedAt: _now.AddHours(-1))
        };

        var profile = RecommendationScorer.BuildProfile(signals, _now, _options);

        var matching = CreateCandidate(1, categoryId: 10, price: 1100m, sellerType: SellerType.Marketplace, isMarketplace: true);
        var unrelated = CreateCandidate(2, categoryId: 20, price: 5000m, sellerType: SellerType.FOP, isMarketplace: false);

        var matchingScore = RecommendationScorer.ScoreCandidate(matching, profile, _options);
        var unrelatedScore = RecommendationScorer.ScoreCandidate(unrelated, profile, _options);

        Assert.True(matchingScore.Score > unrelatedScore.Score);
        Assert.Contains("category_match", matchingScore.Reasons);
        Assert.Contains("price_range_match", matchingScore.Reasons);
        Assert.Contains("seller_type:marketplace", matchingScore.Reasons);
    }

    [Fact]
    public void ScoreCandidate_ColdStartUsesPopularFallback()
    {
        var emptyProfile = RecommendationScorer.BuildProfile([], _now, _options);
        var popular = CreateCandidate(1, views: 1000, rating: 4.8m);
        var unpopular = CreateCandidate(2, views: 5, rating: 2.0m);

        var popularScore = RecommendationScorer.ScoreCandidate(popular, emptyProfile, _options);
        var unpopularScore = RecommendationScorer.ScoreCandidate(unpopular, emptyProfile, _options);

        Assert.True(popularScore.Score > unpopularScore.Score);
        Assert.Contains("popular_fallback", popularScore.Reasons);
    }

    [Fact]
    public void ScoreCandidate_DownranksAlreadyInteractedProduct()
    {
        var signals = new[]
        {
            new BehaviorSignalSnapshot(
                BehaviorEventType.ProductView,
                ProductId: 1,
                CategoryId: 10,
                ProductPrice: 1000m,
                SellerType: SellerType.Company,
                IsMarketplace: false,
                CreatedAt: _now.AddMinutes(-30))
        };

        var profile = RecommendationScorer.BuildProfile(signals, _now, _options);
        var viewed = CreateCandidate(1, categoryId: 10, price: 1000m, sellerType: SellerType.Company, isMarketplace: false);
        var fresh = CreateCandidate(2, categoryId: 10, price: 1000m, sellerType: SellerType.Company, isMarketplace: false);

        var viewedScore = RecommendationScorer.ScoreCandidate(viewed, profile, _options);
        var freshScore = RecommendationScorer.ScoreCandidate(fresh, profile, _options);

        Assert.True(freshScore.Score > viewedScore.Score);
        Assert.Contains("already_interacted", viewedScore.Reasons);
    }

    private static RecommendationCandidate CreateCandidate(
        int id,
        int categoryId = 10,
        decimal price = 1000m,
        SellerType? sellerType = SellerType.Marketplace,
        bool isMarketplace = true,
        long views = 100,
        decimal rating = 4.5m,
        int stock = 10,
        ProductStatus status = ProductStatus.Active,
        bool isDeleted = false)
        => new(
            Id: id,
            Title: $"Product {id}",
            Price: price,
            CategoryId: categoryId,
            CategoryName: $"Category {categoryId}",
            SellerId: 1,
            SellerType: sellerType,
            IsMarketplace: isMarketplace,
            MainImageUrl: null,
            Rating: rating,
            ReviewsCount: 5,
            ViewsCount: views,
            StockQuantity: stock,
            Status: status,
            IsDeleted: isDeleted);
}
