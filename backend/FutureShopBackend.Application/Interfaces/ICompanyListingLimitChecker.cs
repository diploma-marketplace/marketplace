using FutureShopBackend.Application.DTO.Catalog;

namespace FutureShopBackend.Application.Interfaces;

/// <summary>
/// Verifies that importing new products will not exceed the active listing limit for a company seller.
/// </summary>
public interface ICompanyListingLimitChecker
{
    Task<CompanyListingLimitCheckResult> CheckAsync(
        int sellerId,
        int newProductsToCreate,
        CancellationToken cancellationToken = default);
}
