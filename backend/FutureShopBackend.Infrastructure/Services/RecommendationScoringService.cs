using FutureShopBackend.Application.Behavior;
using FutureShopBackend.Application.DTO.Behavior;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FutureShopBackend.Infrastructure.Services;

public sealed class RecommendationScoringService : IRecommendationScoringService
{
    private readonly AppDbContext _db;
    private readonly RecommendationScoringOptions _options;

    public RecommendationScoringService(
        AppDbContext db,
        IOptions<RecommendationScoringOptions> options)
    {
        _db = db;
        _options = options.Value;
    }

    public async Task<RecommendationResult> GetRecommendationsAsync(
        RecommendationQuery query,
        CancellationToken ct = default)
    {
        var limit = Math.Clamp(query.Limit, 1, 100);
        var offset = Math.Max(0, query.Offset);
        var normalizedAnonId = string.IsNullOrWhiteSpace(query.AnonymousId)
            ? null
            : query.AnonymousId.Trim();

        var signals = await LoadSignalsAsync(query.UserId, normalizedAnonId, ct);
        var profile = RecommendationScorer.BuildProfile(signals, DateTime.UtcNow, _options);

        var candidatesQuery = _db.Products
            .AsNoTracking()
            .Where(p =>
                !p.IsDeleted &&
                p.Status == ProductStatus.Active &&
                p.StockQuantity > 0);

        if (query.ExcludeProductId.HasValue)
        {
            candidatesQuery = candidatesQuery.Where(p => p.Id != query.ExcludeProductId.Value);
        }

        if (query.CategoryId.HasValue)
        {
            candidatesQuery = candidatesQuery.Where(p => p.CategoryId == query.CategoryId.Value);
        }

        var maxCandidates = Math.Clamp(_options.MaxCandidates, 50, 2000);

        var candidates = await candidatesQuery
            .OrderByDescending(p => p.ViewsCount)
            .ThenByDescending(p => p.Rating)
            .Take(maxCandidates)
            .Select(p => new RecommendationCandidate(
                p.Id,
                p.Title,
                p.Price,
                p.CategoryId,
                p.Category.Name,
                p.SellerId,
                p.Seller.SellerType,
                p.IsMarketplace,
                p.Images
                    .OrderBy(i => i.SortOrder)
                    .Select(i => i.FilePath)
                    .FirstOrDefault(),
                p.Rating,
                p.ReviewsCount,
                p.ViewsCount,
                p.StockQuantity,
                p.Status,
                p.IsDeleted))
            .ToListAsync(ct);

        var scored = candidates
            .Where(c => RecommendationScorer.IsEligible(c, query.ExcludeProductId))
            .Select(c => RecommendationScorer.ScoreCandidate(c, profile, _options))
            .OrderByDescending(r => r.Score)
            .ThenByDescending(r => r.ViewsCount)
            .ThenByDescending(r => r.Rating)
            .ToList();

        var page = scored
            .Skip(offset)
            .Take(limit)
            .ToList();

        return new RecommendationResult(
            Items: page,
            TotalCount: scored.Count,
            IsPersonalized: profile.HasSignals,
            Strategy: profile.HasSignals ? "behavioral_scoring" : "popular_fallback");
    }

    private async Task<List<BehaviorSignalSnapshot>> LoadSignalsAsync(
        int? userId,
        string? anonymousId,
        CancellationToken ct)
    {
        if (!userId.HasValue && string.IsNullOrEmpty(anonymousId))
        {
            return [];
        }

        var query = _db.BehaviorEvents.AsNoTracking();

        if (userId.HasValue)
        {
            query = query.Where(e => e.UserId == userId.Value);
        }
        else
        {
            query = query.Where(e => e.AnonymousId == anonymousId && e.UserId == null);
        }

        var maxEvents = Math.Clamp(_options.MaxHistoryEvents, 10, 1000);

        return await query
            .OrderByDescending(e => e.CreatedAt)
            .Take(maxEvents)
            .Select(e => new BehaviorSignalSnapshot(
                e.EventType,
                e.ProductId,
                e.CategoryId ?? (e.Product != null ? e.Product.CategoryId : null),
                e.Product != null ? e.Product.Price : null,
                e.Product != null ? e.Product.Seller.SellerType : null,
                e.Product != null && e.Product.IsMarketplace,
                e.CreatedAt))
            .ToListAsync(ct);
    }
}
