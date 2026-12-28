using FutureShopBackend.Application.DTO.Behavior;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Application.Validation;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FutureShopBackend.Infrastructure.Services;

public sealed class BehaviorEventService : IBehaviorEventService
{
    private readonly AppDbContext _db;

    public BehaviorEventService(AppDbContext db)
    {
        _db = db;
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
            CreatedAt = DateTime.UtcNow
        };

        _db.BehaviorEvents.Add(entity);
        await _db.SaveChangesAsync(ct);

        return new TrackBehaviorEventResponse(Accepted: true, EventId: entity.Id);
    }
}
