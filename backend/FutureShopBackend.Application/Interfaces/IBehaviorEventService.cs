using FutureShopBackend.Application.DTO.Behavior;
using FutureShopBackend.Application.Interfaces;

namespace FutureShopBackend.Application.Interfaces;

public interface IBehaviorEventService
{
    Task<TrackBehaviorEventResponse> TrackAsync(
        string? anonymousId,
        int? userId,
        TrackBehaviorEventRequest request,
        CancellationToken ct = default);
}
