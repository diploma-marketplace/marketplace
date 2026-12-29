using FutureShopBackend.Application.DTO.Behavior;

namespace FutureShopBackend.Application.Interfaces;

public interface IRecommendationScoringService
{
    Task<RecommendationResult> GetRecommendationsAsync(
        RecommendationQuery query,
        CancellationToken ct = default);
}
