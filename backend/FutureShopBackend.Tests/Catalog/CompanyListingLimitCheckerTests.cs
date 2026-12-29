using FluentAssertions;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Persistence;
using FutureShopBackend.Infrastructure.Services;
using FutureShopBackend.Infrastructure.Services.Import;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FutureShopBackend.Tests.Catalog;

public sealed class CompanyListingLimitCheckerTests
{
    private static AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new AppDbContext(options);
    }

    [Fact]
    public async Task CheckAsync_WithinLimit_ReturnsAllowed()
    {
        await using var db = CreateDbContext();
        db.Products.Add(new Product
        {
            SellerId = 10,
            CategoryId = 1,
            Title = "Existing",
            Sku = "SKU-1",
            Price = 100m,
            Condition = ProductCondition.New,
            Status = ProductStatus.Active,
            IsDeleted = false
        });
        await db.SaveChangesAsync();

        var checker = new CompanyListingLimitChecker(db);

        var result = await checker.CheckAsync(sellerId: 10, newProductsToCreate: 5);

        result.IsAllowed.Should().BeTrue();
        result.ActiveCount.Should().Be(1);
        result.NewProductsCount.Should().Be(5);
        result.MaxLimit.Should().Be(CatalogService.CompanyListingLimit);
        result.RemainingSlots.Should().Be(CatalogService.CompanyListingLimit - 1);
        result.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public async Task CheckAsync_ExactLimit_ReturnsAllowed()
    {
        await using var db = CreateDbContext();
        db.Products.Add(new Product
        {
            SellerId = 10,
            CategoryId = 1,
            Title = "Existing",
            Sku = "SKU-1",
            Price = 100m,
            Condition = ProductCondition.New,
            Status = ProductStatus.Active,
            IsDeleted = false
        });
        await db.SaveChangesAsync();

        var checker = new CompanyListingLimitChecker(db);

        var result = await checker.CheckAsync(
            sellerId: 10,
            newProductsToCreate: CatalogService.CompanyListingLimit - 1);

        result.IsAllowed.Should().BeTrue();
        result.RemainingSlots.Should().Be(CatalogService.CompanyListingLimit - 1);
        result.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public async Task CheckAsync_ExceedsLimit_ReturnsDisallowedWithErrorMessage()
    {
        await using var db = CreateDbContext();
        db.Products.Add(new Product
        {
            SellerId = 10,
            CategoryId = 1,
            Title = "Existing",
            Sku = "SKU-1",
            Price = 100m,
            Condition = ProductCondition.New,
            Status = ProductStatus.Active,
            IsDeleted = false
        });
        await db.SaveChangesAsync();

        var checker = new CompanyListingLimitChecker(db);

        var result = await checker.CheckAsync(
            sellerId: 10,
            newProductsToCreate: CatalogService.CompanyListingLimit);

        result.IsAllowed.Should().BeFalse();
        result.ActiveCount.Should().Be(1);
        result.NewProductsCount.Should().Be(CatalogService.CompanyListingLimit);
        result.ErrorMessage.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task CheckAsync_IgnoresDeletedAndOtherSellerProducts()
    {
        await using var db = CreateDbContext();
        db.Products.AddRange(
            new Product
            {
                SellerId = 10,
                CategoryId = 1,
                Title = "Active",
                Sku = "SKU-1",
                Price = 100m,
                Condition = ProductCondition.New,
                Status = ProductStatus.Active,
                IsDeleted = false
            },
            new Product
            {
                SellerId = 10,
                CategoryId = 1,
                Title = "Deleted",
                Sku = "SKU-2",
                Price = 100m,
                Condition = ProductCondition.New,
                Status = ProductStatus.Active,
                IsDeleted = true
            },
            new Product
            {
                SellerId = 99,
                CategoryId = 1,
                Title = "Other Seller",
                Sku = "SKU-3",
                Price = 100m,
                Condition = ProductCondition.New,
                Status = ProductStatus.Active,
                IsDeleted = false
            });
        await db.SaveChangesAsync();

        var checker = new CompanyListingLimitChecker(db);

        var result = await checker.CheckAsync(sellerId: 10, newProductsToCreate: 0);

        result.IsAllowed.Should().BeTrue();
        result.ActiveCount.Should().Be(1);
        result.RemainingSlots.Should().Be(CatalogService.CompanyListingLimit - 1);
    }
}
