using FluentAssertions;
using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Services;
using FutureShopBackend.Tests.TestHelpers;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace FutureShopBackend.Tests.Catalog;

/// <summary>
/// Unit tests verifying Admin-only CRUD for brands, categories, and products,
/// Product.BrandId linking and filtering, and audit log recording.
/// </summary>
public class BrandManagementTests
{
    private readonly Mock<IPhotoUploadService> _photoUploadServiceMock = new();

    [Fact]
    public async Task BrandCrud_WhenAdmin_CreatesUpdatesAndDeletesWithAuditLogs()
    {
        // Arrange
        using var db = TestDbContextFactory.Create(nameof(BrandCrud_WhenAdmin_CreatesUpdatesAndDeletesWithAuditLogs));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var adminMock = CreateUserMock(userId: 1, isAdmin: true);
        var brandService = new BrandService(db, adminMock.Object);

        // Act - Create
        var created = await brandService.CreateBrandAsync(new UpsertBrandRequest
        {
            Name = "Lenovo",
            Slug = "lenovo",
            LogoUrl = "https://example.com/lenovo.png"
        });

        // Assert - Create
        created.Id.Should().BeGreaterThan(0);
        created.Name.Should().Be("Lenovo");
        created.Slug.Should().Be("lenovo");
        created.LogoUrl.Should().Be("https://example.com/lenovo.png");

        // Act - Read
        var allBrands = await brandService.GetBrandsAsync();
        allBrands.Should().ContainSingle(b => b.Id == created.Id && b.Name == "Lenovo");

        var fetched = await brandService.GetBrandByIdAsync(created.Id);
        fetched.Slug.Should().Be("lenovo");

        // Act - Update
        var updated = await brandService.UpdateBrandAsync(created.Id, new UpsertBrandRequest
        {
            Name = "Lenovo ThinkPad",
            Slug = "lenovo-thinkpad",
            LogoUrl = "https://example.com/thinkpad.png"
        });

        // Assert - Update
        updated.Name.Should().Be("Lenovo ThinkPad");
        updated.Slug.Should().Be("lenovo-thinkpad");

        // Act - Delete
        await brandService.DeleteBrandAsync(created.Id);

        // Assert - Delete & Audit Logs
        var remaining = await db.Brands.CountAsync();
        remaining.Should().Be(0);

        var auditActions = await db.AuditLogs
            .OrderBy(a => a.Id)
            .Select(a => a.Action)
            .ToListAsync();
        auditActions.Should().ContainInOrder("CreateBrand", "UpdateBrand", "DeleteBrand");
    }

    [Fact]
    public async Task BrandMutations_WhenNonAdminOrAnonymous_ThrowForbiddenOrUnauthorized()
    {
        // Arrange
        using var db = TestDbContextFactory.Create(nameof(BrandMutations_WhenNonAdminOrAnonymous_ThrowForbiddenOrUnauthorized));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Brands.Add(new Brand { Id = 1, Name = "Apple", Slug = "apple" });
        await db.SaveChangesAsync();

        var request = new UpsertBrandRequest { Name = "Samsung", Slug = "samsung" };

        var regularUserService = new BrandService(db, CreateUserMock(userId: 10, isAdmin: false).Object);
        var anonymousMock = new Mock<ICurrentUserService>();
        anonymousMock.Setup(c => c.IsAuthenticated).Returns(false);
        var anonymousService = new BrandService(db, anonymousMock.Object);

        // Act & Assert - Regular user gets 403 Forbidden
        (await FluentActions.Invoking(() => regularUserService.CreateBrandAsync(request))
            .Should().ThrowAsync<ForbiddenException>()).Which.Code.Should().Be("ADMIN_ROLE_REQUIRED");
        (await FluentActions.Invoking(() => regularUserService.UpdateBrandAsync(1, request))
            .Should().ThrowAsync<ForbiddenException>()).Which.Code.Should().Be("ADMIN_ROLE_REQUIRED");
        (await FluentActions.Invoking(() => regularUserService.DeleteBrandAsync(1))
            .Should().ThrowAsync<ForbiddenException>()).Which.Code.Should().Be("ADMIN_ROLE_REQUIRED");

        // Act & Assert - Unauthenticated caller gets 401 Unauthorized
        await FluentActions.Invoking(() => anonymousService.CreateBrandAsync(request))
            .Should().ThrowAsync<UnauthorizedException>();
    }

    [Fact]
    public async Task CreateBrand_WhenDuplicateSlug_ThrowsConflictException()
    {
        // Arrange
        using var db = TestDbContextFactory.Create(nameof(CreateBrand_WhenDuplicateSlug_ThrowsConflictException));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var brandService = new BrandService(db, CreateUserMock(userId: 1, isAdmin: true).Object);
        await brandService.CreateBrandAsync(new UpsertBrandRequest { Name = "Asus", Slug = "asus" });

        // Act
        var act = () => brandService.CreateBrandAsync(new UpsertBrandRequest { Name = "ASUS ROG", Slug = "ASUS" });

        // Assert
        var ex = await act.Should().ThrowAsync<ConflictException>();
        ex.Which.Code.Should().Be("BRAND_SLUG_TAKEN");
    }

    [Fact]
    public async Task Product_WithBrandId_LinksBrandFiltersByBrandAndDetachesOnBrandDelete()
    {
        // Arrange
        using var db = TestDbContextFactory.Create(nameof(Product_WithBrandId_LinksBrandFiltersByBrandAndDetachesOnBrandDelete));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var adminMock = CreateUserMock(userId: 1, isAdmin: true);
        var brandService = new BrandService(db, adminMock.Object);
        var catalogService = new CatalogService(db, adminMock.Object, _photoUploadServiceMock.Object);

        var brand1 = await brandService.CreateBrandAsync(new UpsertBrandRequest { Name = "Dell", Slug = "dell" });
        var brand2 = await brandService.CreateBrandAsync(new UpsertBrandRequest { Name = "HP", Slug = "hp" });

        // Act - Create products with brands
        var p1 = await catalogService.CreateProductAsync(new UpsertProductRequest
        {
            Title = "Dell XPS 13",
            Description = "Compact aluminum ultrabook with InfinityEdge display.",
            CategoryId = 1,
            BrandId = brand1.Id,
            PriceUah = 48000m,
            StockQuantity = 5,
            ImageUrls = ["/uploads/products/xps13.jpg"]
        });

        await catalogService.CreateProductAsync(new UpsertProductRequest
        {
            Title = "HP Spectre x360",
            Description = "Convertible 2-in-1 laptop with OLED touchscreen.",
            CategoryId = 1,
            BrandId = brand2.Id,
            PriceUah = 52000m,
            StockQuantity = 3,
            ImageUrls = ["/uploads/products/spectre.jpg"]
        });

        // Assert - Product details include BrandId and BrandName
        p1.BrandId.Should().Be(brand1.Id);
        p1.BrandName.Should().Be("Dell");
        p1.IsMarketplace.Should().BeTrue();

        // Act - Filter by BrandId
        var dellResults = await catalogService.SearchProductsAsync(new CatalogSearchQuery { BrandId = brand1.Id });
        dellResults.TotalCount.Should().Be(1);
        dellResults.Items.Should().ContainSingle(i => i.Id == p1.Id);

        // Act - Delete brand1 and verify product survives with BrandId detached
        await brandService.DeleteBrandAsync(brand1.Id);
        var afterDelete = await catalogService.GetProductByIdAsync(p1.Id);
        afterDelete.BrandId.Should().BeNull();
        afterDelete.BrandName.Should().BeNull();
    }

    [Fact]
    public async Task CreateProduct_WithNonExistentBrandId_ThrowsBadRequestException()
    {
        // Arrange
        using var db = TestDbContextFactory.Create(nameof(CreateProduct_WithNonExistentBrandId_ThrowsBadRequestException));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var catalogService = new CatalogService(db, CreateUserMock(userId: 1, isAdmin: true).Object, _photoUploadServiceMock.Object);

        // Act
        var act = () => catalogService.CreateProductAsync(new UpsertProductRequest
        {
            Title = "Unknown Brand Gadget",
            Description = "Product referencing a non-existent brand ID.",
            CategoryId = 1,
            BrandId = 9999,
            PriceUah = 1000m,
            StockQuantity = 2,
            ImageUrls = ["/uploads/products/test.jpg"]
        });

        // Assert
        var ex = await act.Should().ThrowAsync<BadRequestException>();
        ex.Which.Code.Should().Be("BRAND_NOT_FOUND");
    }

    [Fact]
    public async Task CreateCategory_WhenNonAdmin_ThrowsForbiddenException()
    {
        // Arrange
        using var db = TestDbContextFactory.Create(nameof(CreateCategory_WhenNonAdmin_ThrowsForbiddenException));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var catalogService = new CatalogService(db, CreateUserMock(userId: 10, isAdmin: false).Object, _photoUploadServiceMock.Object);

        // Act
        var act = () => catalogService.CreateCategoryAsync(new UpsertCategoryRequest
        {
            Name = "Unauthorized Category",
            Slug = "unauthorized-category"
        });

        // Assert
        var ex = await act.Should().ThrowAsync<ForbiddenException>();
        ex.Which.Code.Should().Be("ADMIN_ROLE_REQUIRED");
    }

    [Fact]
    public async Task AdminCanUpdateAndDeleteThirdPartyProduct_WithAuditLogs()
    {
        // Arrange
        using var db = TestDbContextFactory.Create(nameof(AdminCanUpdateAndDeleteThirdPartyProduct_WithAuditLogs));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Products.Add(new Product
        {
            Id = 300,
            SellerId = 10,
            CategoryId = 1,
            Title = "Third Party Item",
            Description = "Listed by a regular user seller.",
            Price = 2000m,
            StockQuantity = 3,
            IsDeleted = false,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var adminMock = CreateUserMock(userId: 1, isAdmin: true);
        var catalogService = new CatalogService(db, adminMock.Object, _photoUploadServiceMock.Object);

        // Act - Admin updates and then deletes the product
        var updated = await catalogService.UpdateProductAsync(300, new UpsertProductRequest
        {
            Title = "Moderated Item Title",
            Description = "Updated by platform administrator during catalog moderation.",
            CategoryId = 1,
            PriceUah = 1800m,
            StockQuantity = 2,
            ImageUrls = ["/uploads/products/mod.jpg"]
        });

        await catalogService.DeleteProductAsync(300);

        // Assert
        updated.Title.Should().Be("Moderated Item Title");
        var inDb = await db.Products.FirstAsync(p => p.Id == 300);
        inDb.IsDeleted.Should().BeTrue();

        var auditActions = await db.AuditLogs.Select(a => a.Action).ToListAsync();
        auditActions.Should().Contain(["UpdateProduct", "DeleteProduct"]);
    }

    private static Mock<ICurrentUserService> CreateUserMock(int userId, bool isAdmin)
    {
        var mock = new Mock<ICurrentUserService>();
        mock.Setup(c => c.IsAuthenticated).Returns(true);
        mock.Setup(c => c.UserId).Returns(userId);
        mock.Setup(c => c.IsAdmin).Returns(isAdmin);
        return mock;
    }
}
