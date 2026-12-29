using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FutureShopBackend.Infrastructure.Services.Import;

/// <summary>
/// Creates new products or updates existing non-deleted products matched by SKU for a specific seller.
/// </summary>
public sealed class ProductImportUpserter : IProductImportUpserter
{
    private readonly AppDbContext _db;

    public ProductImportUpserter(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ImportUpsertItemResult> UpsertBySkuAsync(
        int sellerId,
        bool isMarketplace,
        ValidatedImportRow row,
        bool overwriteExisting = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(row);

        var normalizedSku = row.Sku.Trim().ToLowerInvariant();

        var existing = await _db.Products
            .Include(p => p.Images)
            .FirstOrDefaultAsync(
                p => p.SellerId == sellerId &&
                     !p.IsDeleted &&
                     p.Sku != null &&
                     p.Sku.ToLower() == normalizedSku,
                cancellationToken);

        if (existing is not null)
        {
            if (!overwriteExisting)
            {
                return new ImportUpsertItemResult
                {
                    RowNumber = row.RowNumber,
                    Sku = row.Sku,
                    ProductId = existing.Id,
                    Outcome = ImportUpsertOutcome.Skipped
                };
            }

            if (existing.Price != row.PriceUah)
            {
                _db.ProductPriceHistories.Add(new ProductPriceHistory
                {
                    ProductId = existing.Id,
                    OldPrice = existing.Price,
                    NewPrice = row.PriceUah,
                    ChangedAt = DateTime.UtcNow
                });
            }

            existing.Title = row.Title;
            existing.Sku = row.Sku;
            existing.Description = row.Description;
            existing.CategoryId = row.CategoryId;
            existing.BrandId = row.BrandId;
            existing.Price = row.PriceUah;
            existing.Condition = row.Condition;
            existing.StockQuantity = row.StockQuantity;

            if (existing.Images.Count > 0)
            {
                _db.ProductImages.RemoveRange(existing.Images);
            }

            for (var i = 0; i < row.ImageUrls.Count; i++)
            {
                existing.Images.Add(new ProductImage
                {
                    FilePath = row.ImageUrls[i],
                    SortOrder = i
                });
            }

            await _db.SaveChangesAsync(cancellationToken);

            return new ImportUpsertItemResult
            {
                RowNumber = row.RowNumber,
                Sku = row.Sku,
                ProductId = existing.Id,
                Outcome = ImportUpsertOutcome.Updated
            };
        }

        var product = new Product
        {
            SellerId = sellerId,
            CategoryId = row.CategoryId,
            BrandId = row.BrandId,
            Title = row.Title,
            Sku = row.Sku,
            Description = row.Description,
            Price = row.PriceUah,
            Condition = row.Condition,
            StockQuantity = row.StockQuantity,
            Status = ProductStatus.Active,
            IsMarketplace = isMarketplace,
            IsDeleted = false,
            CreatedAt = DateTime.UtcNow
        };

        for (var i = 0; i < row.ImageUrls.Count; i++)
        {
            product.Images.Add(new ProductImage
            {
                FilePath = row.ImageUrls[i],
                SortOrder = i
            });
        }

        _db.Products.Add(product);
        await _db.SaveChangesAsync(cancellationToken);

        return new ImportUpsertItemResult
        {
            RowNumber = row.RowNumber,
            Sku = row.Sku,
            ProductId = product.Id,
            Outcome = ImportUpsertOutcome.Created
        };
    }
}
