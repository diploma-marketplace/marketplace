using FutureShopBackend.Application.DTO.Behavior;
using FutureShopBackend.Domain.Enums;

namespace FutureShopBackend.Application.Behavior;

public sealed record BehaviorSignalSnapshot(
    BehaviorEventType EventType,
    int? ProductId,
    int? CategoryId,
    decimal? ProductPrice,
    SellerType? SellerType,
    bool IsMarketplace,
    DateTime CreatedAt);

public sealed record RecommendationCandidate(
    int Id,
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
    int StockQuantity,
    ProductStatus Status,
    bool IsDeleted);

public sealed class RecommendationUserProfile
{
    public Dictionary<int, double> CategoryAffinities { get; init; } = new();
    public Dictionary<SellerType, double> SellerTypeAffinities { get; init; } = new();
    public HashSet<int> InteractedProductIds { get; init; } = new();
    public decimal? PreferredMinPrice { get; init; }
    public decimal? PreferredMaxPrice { get; init; }
    public bool HasSignals => CategoryAffinities.Count > 0 || SellerTypeAffinities.Count > 0 || PreferredMinPrice.HasValue;
}

/// <summary>
/// Pure, deterministic recommendation scorer combining category affinity, price range proximity,
/// seller tier (marketplace / company / FOP), popularity, rating, and recency decay.
/// </summary>
public static class RecommendationScorer
{
    public static bool IsEligible(RecommendationCandidate candidate, int? excludeProductId = null)
    {
        if (candidate.IsDeleted)
            return false;

        if (candidate.Status != ProductStatus.Active)
            return false;

        if (candidate.StockQuantity <= 0)
            return false;

        if (excludeProductId.HasValue && candidate.Id == excludeProductId.Value)
            return false;

        return true;
    }

    public static SellerType? ResolveEffectiveSellerType(bool isMarketplace, SellerType? sellerType)
        => isMarketplace ? SellerType.Marketplace : sellerType;

    public static RecommendationUserProfile BuildProfile(
        IEnumerable<BehaviorSignalSnapshot> signals,
        DateTime utcNow,
        RecommendationScoringOptions options)
    {
        var categoryScores = new Dictionary<int, double>();
        var sellerScores = new Dictionary<SellerType, double>();
        var interactedProductIds = new HashSet<int>();
        var weightedPrices = new List<(decimal Price, double Weight)>();

        var halfLife = options.RecencyHalfLifeDays > 0 ? options.RecencyHalfLifeDays : 14.0;

        foreach (var signal in signals)
        {
            var baseWeight = GetEventWeight(signal.EventType, options);
            if (baseWeight <= 0)
                continue;

            var ageDays = Math.Max(0.0, (utcNow - signal.CreatedAt).TotalDays);
            var recencyDecay = Math.Pow(0.5, ageDays / halfLife);
            var weight = baseWeight * recencyDecay;

            if (signal.ProductId.HasValue)
            {
                interactedProductIds.Add(signal.ProductId.Value);
            }

            if (signal.CategoryId.HasValue)
            {
                categoryScores[signal.CategoryId.Value] =
                    categoryScores.GetValueOrDefault(signal.CategoryId.Value) + weight;
            }

            var effectiveSellerType = ResolveEffectiveSellerType(signal.IsMarketplace, signal.SellerType);
            if (effectiveSellerType.HasValue)
            {
                sellerScores[effectiveSellerType.Value] =
                    sellerScores.GetValueOrDefault(effectiveSellerType.Value) + weight;
            }

            if (signal.ProductPrice.HasValue && signal.ProductPrice.Value > 0)
            {
                weightedPrices.Add((signal.ProductPrice.Value, weight));
            }
        }

        Normalize(categoryScores);
        Normalize(sellerScores);

        decimal? minPrice = null;
        decimal? maxPrice = null;
        if (weightedPrices.Count > 0)
        {
            var tolerance = Math.Max(0m, options.PriceRangeToleranceRatio);
            var rawMin = weightedPrices.Min(p => p.Price);
            var rawMax = weightedPrices.Max(p => p.Price);
            minPrice = rawMin * (1m - tolerance);
            maxPrice = rawMax * (1m + tolerance);
        }

        return new RecommendationUserProfile
        {
            CategoryAffinities = categoryScores,
            SellerTypeAffinities = sellerScores,
            InteractedProductIds = interactedProductIds,
            PreferredMinPrice = minPrice,
            PreferredMaxPrice = maxPrice
        };
    }

    public static ScoredProductRecommendation ScoreCandidate(
        RecommendationCandidate candidate,
        RecommendationUserProfile profile,
        RecommendationScoringOptions options)
    {
        var reasons = new List<string>(4);
        var score = 0.0;

        // Baseline seller tier boost (Marketplace > Company > FOP)
        var effectiveSellerType = ResolveEffectiveSellerType(candidate.IsMarketplace, candidate.SellerType);
        score += effectiveSellerType switch
        {
            SellerType.Marketplace => options.MarketplaceSellerBoost,
            SellerType.Company => options.CompanySellerBoost,
            SellerType.FOP => options.FopSellerBoost,
            _ => 0.0
        };

        // Popularity and rating signals (also power cold-start fallback)
        var popularity = Math.Log10(Math.Max(0, candidate.ViewsCount) + 1);
        score += popularity * options.PopularityBoostWeight;

        var ratingNormalized = (double)Math.Clamp(candidate.Rating, 0m, 5m) / 5.0;
        score += ratingNormalized * options.RatingBoostWeight;

        if (profile.HasSignals)
        {
            // Category affinity
            if (profile.CategoryAffinities.TryGetValue(candidate.CategoryId, out var catAffinity))
            {
                score += catAffinity * options.CategoryMatchWeight;
                reasons.Add("category_match");
            }

            // Price range proximity
            if (profile.PreferredMinPrice.HasValue && profile.PreferredMaxPrice.HasValue)
            {
                var priceScore = ComputePriceRangeScore(
                    candidate.Price,
                    profile.PreferredMinPrice.Value,
                    profile.PreferredMaxPrice.Value);

                if (priceScore > 0)
                {
                    score += priceScore * options.PriceRangeMatchWeight;
                    reasons.Add("price_range_match");
                }
            }

            // Seller type affinity (Marketplace / FOP / Company)
            if (effectiveSellerType.HasValue &&
                profile.SellerTypeAffinities.TryGetValue(effectiveSellerType.Value, out var sellerAffinity))
            {
                score += sellerAffinity * options.SellerTypeMatchWeight;
                reasons.Add($"seller_type:{effectiveSellerType.Value.ToString().ToLowerInvariant()}");
            }

            // Slightly downrank already interacted items so fresh products surface first
            if (profile.InteractedProductIds.Contains(candidate.Id))
            {
                score *= Math.Clamp(options.AlreadyInteractedMultiplier, 0.0, 1.0);
                reasons.Add("already_interacted");
            }
        }
        else
        {
            reasons.Add("popular_fallback");
        }

        return new ScoredProductRecommendation(
            ProductId: candidate.Id,
            Title: candidate.Title,
            Price: candidate.Price,
            CategoryId: candidate.CategoryId,
            CategoryName: candidate.CategoryName,
            SellerId: candidate.SellerId,
            SellerType: effectiveSellerType,
            IsMarketplace: candidate.IsMarketplace,
            MainImageUrl: candidate.MainImageUrl,
            Rating: candidate.Rating,
            ReviewsCount: candidate.ReviewsCount,
            ViewsCount: candidate.ViewsCount,
            Score: Math.Round(score, 4),
            Reasons: reasons);
    }

    private static double GetEventWeight(BehaviorEventType eventType, RecommendationScoringOptions options)
        => eventType switch
        {
            BehaviorEventType.ProductView => options.ProductViewWeight,
            BehaviorEventType.QuickView => options.QuickViewWeight,
            BehaviorEventType.AddToCompare => options.AddToCompareWeight,
            BehaviorEventType.AddToWishlist => options.AddToWishlistWeight,
            BehaviorEventType.AddToCart => options.AddToCartWeight,
            BehaviorEventType.Search => options.SearchWeight,
            BehaviorEventType.Filter => options.FilterWeight,
            _ => 0.0
        };

    private static double ComputePriceRangeScore(decimal price, decimal minPrice, decimal maxPrice)
    {
        if (price <= 0)
            return 0.0;

        if (price >= minPrice && price <= maxPrice)
            return 1.0;

        var reference = price < minPrice ? minPrice : maxPrice;
        if (reference <= 0)
            return 0.0;

        var distanceRatio = (double)(Math.Abs(price - reference) / reference);
        return Math.Clamp(1.0 - distanceRatio, 0.0, 1.0);
    }

    private static void Normalize<TKey>(Dictionary<TKey, double> scores) where TKey : notnull
    {
        if (scores.Count == 0)
            return;

        var max = scores.Values.Max();
        if (max <= 0)
            return;

        foreach (var key in scores.Keys.ToList())
        {
            scores[key] /= max;
        }
    }
}
