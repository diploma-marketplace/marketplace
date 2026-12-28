using FutureShopBackend.Domain.Enums;

namespace FutureShopBackend.Application.DTO.Behavior;

public sealed record RecommendationQuery(
    int? UserId = null,
    string? AnonymousId = null,
    int? ExcludeProductId = null,
    int? CategoryId = null,
    int Limit = 20,
    int Offset = 0);

public sealed record ScoredProductRecommendation(
    int ProductId,
    string Title,
    decimal Price,
    int CategoryId,
    string CategoryName,
    int SellerId,
    SellerType? SellerType,
    bool IsMarketplace,
    string? MainImageUrl,
    decimal Rating,
    int ReviewsCount,
    long ViewsCount,
    double Score,
    IReadOnlyList<string> Reasons);

public sealed record RecommendationResult(
    IReadOnlyList<ScoredProductRecommendation> Items,
    int TotalCount,
    bool IsPersonalized,
    string Strategy);
