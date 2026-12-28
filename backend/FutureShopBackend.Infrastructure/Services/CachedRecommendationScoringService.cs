using System.Text.Json;
using FutureShopBackend.Application.Behavior;
using FutureShopBackend.Application.DTO.Behavior;
using FutureShopBackend.Application.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FutureShopBackend.Infrastructure.Services;

/// <summary>
/// Caches recommendation results in IDistributedCache (Redis) with separate TTLs
/// for personalized results and cold-start fallback results.
/// Falls back to direct computation if the cache is temporarily unavailable.
/// </summary>
public sealed class CachedRecommendationScoringService : IRecommendationScoringService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly RecommendationScoringService _inner;
    private readonly IDistributedCache _cache;
    private readonly RecommendationScoringOptions _options;
    private readonly ILogger<CachedRecommendationScoringService> _logger;

    public CachedRecommendationScoringService(
        RecommendationScoringService inner,
        IDistributedCache cache,
        IOptions<RecommendationScoringOptions> options,
        ILogger<CachedRecommendationScoringService> logger)
    {
        _inner = inner;
        _cache = cache;
        _options = options.Value;
        _logger = logger;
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

        var cacheKey = BuildCacheKey(query.UserId, normalizedAnonId, query.CategoryId, query.ExcludeProductId, limit, offset);

        var cached = await TryGetFromCacheAsync(cacheKey, ct);
        if (cached is not null)
        {
            return cached;
        }

        var result = await _inner.GetRecommendationsAsync(
            query with { AnonymousId = normalizedAnonId, Limit = limit, Offset = offset },
            ct);

        var ttlSeconds = result.IsPersonalized
            ? _options.CacheTtlSeconds
            : _options.FallbackCacheTtlSeconds;

        if (ttlSeconds > 0)
        {
            await TrySetCacheAsync(cacheKey, result, TimeSpan.FromSeconds(ttlSeconds), ct);
        }

        return result;
    }

    private static string BuildCacheKey(
        int? userId,
        string? anonymousId,
        int? categoryId,
        int? excludeProductId,
        int limit,
        int offset)
    {
        var identity = userId.HasValue
            ? $"u:{userId.Value}"
            : !string.IsNullOrEmpty(anonymousId)
                ? $"a:{anonymousId}"
                : "anon:none";

        var cat = categoryId?.ToString() ?? "all";
        var excl = excludeProductId?.ToString() ?? "none";

        return $"recs:v1:{identity}:cat:{cat}:excl:{excl}:lim:{limit}:off:{offset}";
    }

    private async Task<RecommendationResult?> TryGetFromCacheAsync(string key, CancellationToken ct)
    {
        try
        {
            var payload = await _cache.GetStringAsync(key, ct);
            if (string.IsNullOrEmpty(payload))
            {
                return null;
            }

            return JsonSerializer.Deserialize<RecommendationResult>(payload, JsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read recommendations from distributed cache for key {CacheKey}.", key);
            return null;
        }
    }

    private async Task TrySetCacheAsync(
        string key,
        RecommendationResult result,
        TimeSpan ttl,
        CancellationToken ct)
    {
        try
        {
            var payload = JsonSerializer.Serialize(result, JsonOptions);
            await _cache.SetStringAsync(
                key,
                payload,
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = ttl },
                ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to write recommendations to distributed cache for key {CacheKey}.", key);
        }
    }
}
