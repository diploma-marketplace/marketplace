using FutureShopBackend.Application.Behavior;
using FutureShopBackend.Application.DTO.Behavior;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Application.Validation;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FutureShopBackend.Infrastructure.Services;

public sealed class BehaviorEventService : IBehaviorEventService
{
    private readonly AppDbContext _db;
    private readonly BehaviorTrackingOptions _options;

    public BehaviorEventService(AppDbContext db, IOptions<BehaviorTrackingOptions> options)
    {
        _db = db;
        _options = options.Value;
    }

    public async Task<TrackBehaviorEventResponse> TrackAsync(
        string? anonymousId,
        int? userId,
        TrackBehaviorEventRequest request,
        CancellationToken ct = default)
    {
        if (!BehaviorEventSanitizer.TryValidateAndSanitize(request, out var sanitized, out var error) || sanitized is null)
        {
            throw new AppException(400, "invalid_behavior_event", error ?? "Invalid behavioral event payload.");
        }

        // Respect privacy/consent: if neither a consented anonymous cookie nor an authenticated user is present, skip storing.
        if (string.IsNullOrEmpty(anonymousId) && !userId.HasValue)
        {
            return new TrackBehaviorEventResponse(Accepted: false, Reason: "no_tracking_identity");
        }

        if (sanitized.ProductId.HasValue)
        {
            var productExists = await _db.Products
                .AsNoTracking()
                .AnyAsync(p => p.Id == sanitized.ProductId.Value && !p.IsDeleted, ct);

            if (!productExists)
            {
                throw new AppException(404, "product_not_found", "Referenced product was not found.");
            }
        }

        if (sanitized.CategoryId.HasValue)
        {
            var categoryExists = await _db.Categories
                .AsNoTracking()
                .AnyAsync(c => c.Id == sanitized.CategoryId.Value, ct);

            if (!categoryExists)
            {
                throw new AppException(404, "category_not_found", "Referenced category was not found.");
            }
        }

        var now = DateTime.UtcNow;
        var dedupWindow = _options.GetDedupWindow(sanitized.EventType);
        if (dedupWindow > TimeSpan.Zero)
        {
            var windowStart = now - dedupWindow;
            var normalizedAnonId = string.IsNullOrEmpty(anonymousId) ? null : anonymousId;

            var query = _db.BehaviorEvents
                .AsNoTracking()
                .Where(e =>
                    e.EventType == sanitized.EventType &&
                    e.CreatedAt >= windowStart &&
                    e.ProductId == sanitized.ProductId &&
                    e.CategoryId == sanitized.CategoryId &&
                    e.SearchQuery == sanitized.SearchQuery &&
                    e.FiltersJson == sanitized.FiltersJson);

            query = userId.HasValue
                ? query.Where(e => e.UserId == userId.Value)
                : query.Where(e => e.AnonymousId == normalizedAnonId);

            if (await query.AnyAsync(ct))
            {
                return new TrackBehaviorEventResponse(Accepted: false, Reason: "duplicate_event");
            }
        }

        var entity = new BehaviorEvent
        {
            AnonymousId = string.IsNullOrEmpty(anonymousId) ? null : anonymousId,
            UserId = userId,
            EventType = sanitized.EventType,
            ProductId = sanitized.ProductId,
            CategoryId = sanitized.CategoryId,
            SearchQuery = sanitized.SearchQuery,
            FiltersJson = sanitized.FiltersJson,
            Source = sanitized.Source,
            CreatedAt = now
        };

        _db.BehaviorEvents.Add(entity);
        await _db.SaveChangesAsync(ct);

        return new TrackBehaviorEventResponse(Accepted: true, EventId: entity.Id);
    }
}
