using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FutureShopBackend.Infrastructure.Services.Import;

/// <summary>
/// Checks whether a company seller can create the specified number of new active listings
/// without exceeding <see cref="CatalogService.CompanyListingLimit"/>.
/// </summary>
public sealed class CompanyListingLimitChecker : ICompanyListingLimitChecker
{
    private readonly AppDbContext _db;

    public CompanyListingLimitChecker(AppDbContext db)
    {
        _db = db;
    }

    public async Task<CompanyListingLimitCheckResult> CheckAsync(
        int sellerId,
        int newProductsToCreate,
        CancellationToken cancellationToken = default)
    {
        var maxLimit = CatalogService.CompanyListingLimit;
        var activeCount = await _db.Products
            .CountAsync(p => p.SellerId == sellerId && !p.IsDeleted, cancellationToken);

        var safeNewCount = Math.Max(0, newProductsToCreate);
        var remainingSlots = Math.Max(0, maxLimit - activeCount);
        var projectedCount = activeCount + safeNewCount;
        var isAllowed = projectedCount <= maxLimit;

        return new CompanyListingLimitCheckResult
        {
            IsAllowed = isAllowed,
            ActiveCount = activeCount,
            NewProductsCount = safeNewCount,
            MaxLimit = maxLimit,
            RemainingSlots = remainingSlots,
            ErrorMessage = isAllowed
                ? null
                : $"Active listing limit ({maxLimit}) would be exceeded for company seller {sellerId}. Current active: {activeCount}, attempting to add: {safeNewCount}, remaining slots: {remainingSlots}."
        };
    }
}
