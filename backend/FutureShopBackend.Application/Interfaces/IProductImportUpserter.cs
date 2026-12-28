using FutureShopBackend.Application.DTO.Catalog;

namespace FutureShopBackend.Application.Interfaces;

/// <summary>
/// Creates new products or updates existing products matched by SKU for a specific seller.
/// </summary>
public interface IProductImportUpserter
{
    Task<ImportUpsertItemResult> UpsertBySkuAsync(
        int sellerId,
        bool isMarketplace,
        ValidatedImportRow row,
        bool overwriteExisting = true,
        CancellationToken cancellationToken = default);
}
