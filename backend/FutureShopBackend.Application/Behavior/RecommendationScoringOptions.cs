namespace FutureShopBackend.Application.Behavior;

/// <summary>
/// Configurable weights and thresholds for behavioral recommendation scoring.
/// </summary>
public sealed class RecommendationScoringOptions
{
    public const string SectionName = "RecommendationScoring";

    public double ProductViewWeight { get; set; } = 1.0;
    public double QuickViewWeight { get; set; } = 1.5;
    public double AddToCompareWeight { get; set; } = 2.5;
    public double AddToWishlistWeight { get; set; } = 3.5;
    public double AddToCartWeight { get; set; } = 5.0;
    public double SearchWeight { get; set; } = 1.5;
    public double FilterWeight { get; set; } = 1.0;

    public double CategoryMatchWeight { get; set; } = 4.0;
    public double PriceRangeMatchWeight { get; set; } = 2.5;
    public decimal PriceRangeToleranceRatio { get; set; } = 0.25m;
    public double SellerTypeMatchWeight { get; set; } = 1.5;

    public double MarketplaceSellerBoost { get; set; } = 0.75;
    public double CompanySellerBoost { get; set; } = 0.4;
    public double FopSellerBoost { get; set; } = 0.25;

    public double PopularityBoostWeight { get; set; } = 1.0;
    public double RatingBoostWeight { get; set; } = 0.5;
    public double RecencyHalfLifeDays { get; set; } = 14.0;
    public double AlreadyInteractedMultiplier { get; set; } = 0.35;

    public int MaxHistoryEvents { get; set; } = 200;
    public int MaxCandidates { get; set; } = 500;

    public int CacheTtlSeconds { get; set; } = 120;
    public int FallbackCacheTtlSeconds { get; set; } = 300;
}
