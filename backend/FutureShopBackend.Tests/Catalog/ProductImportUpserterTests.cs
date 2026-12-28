using FluentAssertions;
using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Services.Import;
using FutureShopBackend.Tests.TestHelpers;
using Microsoft.EntityFrameworkCore;

namespace FutureShopBackend.Tests.Catalog;

public class ProductImportUpserterTests
{
    private static ValidatedImportRow CreateRow(
        string sku = "SKU-001",
        string title = "Wireless Mouse",
        decimal price = 999.50m,
        int stock = 10,
        int categoryId = 1,
        IReadOnlyList<string>? images = null,
        int rowNumber = 1) =>
        new()
        {
            RowNumber = rowNumber,
            Sku = sku,
            Title = title,
            Description = "Ergonomic wireless mouse with USB receiver.",
            CategoryId = categoryId,
            BrandId = null,
            PriceUah = price,
            Condition = ProductCondition.New,
            StockQuantity = stock,
            ImageUrls = images ?? ["https://cdn.example.com/mouse-1.jpg"]
        };

    [Fact]
    public async Task UpsertBySkuAsync_CreatesNewProduct_WhenSkuDoesNotExist()
    {
        using var db = TestDbContextFactory.Create(nameof(UpsertBySkuAsync_CreatesNewProduct_WhenSkuDoesNotExist));
        await TestDbContextFactory.SeedTestDataAsync(db);
        var upserter = new ProductImportUpserter(db);

        var result = await upserter.UpsertBySkuAsync(
            sellerId: 10,
            isMarketplace: false,
            row: CreateRow(images: ["https://cdn.example.com/1.jpg", "https://cdn.example.com/2.jpg"]));

        result.Outcome.Should().Be(ImportUpsertOutcome.Created);
        result.ProductId.Should().BeGreaterThan(0);

        var saved = await db.Products.Include(p => p.Images).SingleAsync(p => p.Id == result.ProductId);
        saved.SellerId.Should().Be(10);
        saved.Sku.Should().Be("SKU-001");
        saved.Title.Should().Be("Wireless Mouse");
        saved.Price.Should().Be(999.50m);
        saved.StockQuantity.Should().Be(10);
        saved.Status.Should().Be(ProductStatus.Active);
        saved.Images.OrderBy(i => i.SortOrder).Select(i => i.FilePath)
            .Should().Equal("https://cdn.example.com/1.jpg", "https://cdn.example.com/2.jpg");
    }

    [Fact]
    public async Task UpsertBySkuAsync_UpdatesExistingProduct_AndRecordsPriceHistory_WhenCaseInsensitiveSkuMatches()
    {
        using var db = TestDbContextFactory.Create(nameof(UpsertBySkuAsync_UpdatesExistingProduct_AndRecordsPriceHistory_WhenCaseInsensitiveSkuMatches));
        await TestDbContextFactory.SeedTestDataAsync(db);
        var upserter = new ProductImportUpserter(db);

        var created = await upserter.UpsertBySkuAsync(10, false, CreateRow(sku: "SKU-001", price: 1000m, stock: 5));

        var updated = await upserter.UpsertBySkuAsync(
            10,
            false,
            CreateRow(sku: "sku-001", title: "Wireless Mouse Pro", price: 1200m, stock: 25,
                images: ["https://cdn.example.com/new.jpg"]));

        updated.Outcome.Should().Be(ImportUpsertOutcome.Updated);
        updated.ProductId.Should().Be(created.ProductId);

        var saved = await db.Products.Include(p => p.Images).SingleAsync(p => p.Id == created.ProductId);
        saved.Title.Should().Be("Wireless Mouse Pro");
        saved.Price.Should().Be(1200m);
        saved.StockQuantity.Should().Be(25);
        saved.Images.Select(i => i.FilePath).Should().Equal("https://cdn.example.com/new.jpg");

        var history = await db.ProductPriceHistories.SingleAsync(h => h.ProductId == created.ProductId);
        history.OldPrice.Should().Be(1000m);
        history.NewPrice.Should().Be(1200m);
    }

    [Fact]
    public async Task UpsertBySkuAsync_SkipsExistingProduct_WhenOverwriteExistingIsFalse()
    {
        using var db = TestDbContextFactory.Create(nameof(UpsertBySkuAsync_SkipsExistingProduct_WhenOverwriteExistingIsFalse));
        await TestDbContextFactory.SeedTestDataAsync(db);
        var upserter = new ProductImportUpserter(db);

        var created = await upserter.UpsertBySkuAsync(10, false, CreateRow(sku: "SKU-SKIP", price: 500m, stock: 2));

        var skipped = await upserter.UpsertBySkuAsync(
            10,
            false,
            CreateRow(sku: "SKU-SKIP", title: "Changed Title", price: 900m, stock: 99),
            overwriteExisting: false);

        skipped.Outcome.Should().Be(ImportUpsertOutcome.Skipped);
        skipped.ProductId.Should().Be(created.ProductId);

        var saved = await db.Products.SingleAsync(p => p.Id == created.ProductId);
        saved.Title.Should().Be("Wireless Mouse");
        saved.Price.Should().Be(500m);
        saved.StockQuantity.Should().Be(2);
    }

    [Fact]
    public async Task UpsertBySkuAsync_DoesNotMatchOtherSellersProduct_OrSoftDeletedProduct()
    {
        using var db = TestDbContextFactory.Create(nameof(UpsertBySkuAsync_DoesNotMatchOtherSellersProduct_OrSoftDeletedProduct));
        await TestDbContextFactory.SeedTestDataAsync(db);
        var upserter = new ProductImportUpserter(db);

        db.Products.Add(new Product
        {
            SellerId = 10,
            CategoryId = 1,
            Title = "Deleted Product",
            Sku = "SKU-SHARED",
            Price = 100m,
            IsDeleted = true
        });
        db.Products.Add(new Product
        {
            SellerId = 20,
            CategoryId = 1,
            Title = "Other Seller Product",
            Sku = "SKU-SHARED",
            Price = 200m,
            IsDeleted = false
        });
        await db.SaveChangesAsync();

        var result = await upserter.UpsertBySkuAsync(10, false, CreateRow(sku: "SKU-SHARED", price: 300m));

        result.Outcome.Should().Be(ImportUpsertOutcome.Created);
        (await db.Products.CountAsync(p => p.Sku == "SKU-SHARED")).Should().Be(3);
    }
}
