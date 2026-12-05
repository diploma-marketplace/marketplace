using FluentAssertions;
using FutureShopBackend.Application.DTO.Admin;
using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.DTO.Commerce;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Services;
using FutureShopBackend.Tests.TestHelpers;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace FutureShopBackend.Tests.Commerce;

/// <summary>
/// Unit tests verifying order lifecycle guards, stock restoration, category/attribute integrity,
/// seller review counts, duplicate review prevention, report guards, and user deactivation consistency.
/// </summary>
public class BackendIntegrityTests
{
    [Fact]
    public async Task UpdateOrderStatus_EnforcesRoleTransitions_AndRestoresStockOnCancel()
    {
        using var db = TestDbContextFactory.Create(nameof(UpdateOrderStatus_EnforcesRoleTransitions_AndRestoresStockOnCancel));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var product = new Product
        {
            Id = 700,
            SellerId = 30,
            CategoryId = 1,
            Title = "Monitor 4K",
            Price = 12000m,
            StockQuantity = 5,
            IsDeleted = false,
            CreatedAt = DateTime.UtcNow
        };
        db.Products.Add(product);
        db.Carts.Add(new Cart
        {
            UserId = 10,
            Items = [new CartItem { ProductId = 700, Quantity = 2 }]
        });
        await db.SaveChangesAsync();

        var buyerMock = CreateUserMock(10, isAdmin: false);
        var sellerMock = CreateUserMock(30, isAdmin: false);
        var adminMock = CreateUserMock(1, isAdmin: true);

        var buyerCommerce = new CommerceService(db, buyerMock.Object);
        var sellerCommerce = new CommerceService(db, sellerMock.Object);
        var adminCommerce = new CommerceService(db, adminMock.Object);

        // Place order -> stock drops from 5 to 3
        var checkout = await buyerCommerce.CreateOrdersFromCartAsync(new CreateOrderRequest
        {
            PaymentMethod = PaymentMethod.TestCard,
            Shipping = new ShippingDetailsDto
            {
                RecipientFullName = "Regular User",
                RecipientPhone = "+380991112233",
                DeliveryMethod = DeliveryMethod.Courier,
                City = "Kyiv",
                AddressOrBranch = "Main 1"
            }
        });
        var orderId = checkout.Orders[0].Id;
        (await db.Products.AsNoTracking().FirstAsync(p => p.Id == 700)).StockQuantity.Should().Be(3);

        // Buyer cannot mark own order Paid or Shipped
        await FluentActions.Invoking(() => buyerCommerce.UpdateOrderStatusAsync(orderId, new UpdateOrderStatusRequest { Status = OrderStatus.Paid }))
            .Should().ThrowAsync<ForbiddenException>();
        await FluentActions.Invoking(() => buyerCommerce.UpdateOrderStatusAsync(orderId, new UpdateOrderStatusRequest { Status = OrderStatus.Shipped }))
            .Should().ThrowAsync<ForbiddenException>();

        // Seller cannot mark order Completed
        await FluentActions.Invoking(() => sellerCommerce.UpdateOrderStatusAsync(orderId, new UpdateOrderStatusRequest { Status = OrderStatus.Completed }))
            .Should().ThrowAsync<ForbiddenException>();

        // Buyer cancels order -> stock is restored back to 5
        var cancelled = await buyerCommerce.UpdateOrderStatusAsync(orderId, new UpdateOrderStatusRequest { Status = OrderStatus.Cancelled });
        cancelled.Status.Should().Be(OrderStatus.Cancelled);
        (await db.Products.AsNoTracking().FirstAsync(p => p.Id == 700)).StockQuantity.Should().Be(5);

        // Admin override writes an AuditLog entry
        await adminCommerce.UpdateOrderStatusAsync(orderId, new UpdateOrderStatusRequest { Status = OrderStatus.Returned });
        (await db.AuditLogs.AsNoTracking().AnyAsync(a => a.Action == "UpdateOrderStatus" && a.TargetEntityId == orderId.ToString()))
            .Should().BeTrue();
    }

    [Fact]
    public async Task CatalogIntegrity_BlocksCategoryCycles_SoftDeletedCategoryDelete_AndInvalidAttributes()
    {
        using var db = TestDbContextFactory.Create(nameof(CatalogIntegrity_BlocksCategoryCycles_SoftDeletedCategoryDelete_AndInvalidAttributes));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var adminMock = CreateUserMock(1, isAdmin: true);
        var catalog = new CatalogService(db, adminMock.Object, new Mock<IPhotoUploadService>().Object);

        // Create child category under Electronics (Id = 1)
        var child = await catalog.CreateCategoryAsync(new UpsertCategoryRequest
        {
            ParentId = 1,
            Name = "Laptops",
            Slug = "laptops"
        });

        // Attempting to make Electronics (1) a child of Laptops (child.Id) creates a cycle -> 400
        var cycleAct = () => catalog.UpdateCategoryAsync(1, new UpsertCategoryRequest
        {
            ParentId = child.Id,
            Name = "Electronics",
            Slug = "electronics"
        });
        (await cycleAct.Should().ThrowAsync<BadRequestException>())
            .Which.Code.Should().Be("INVALID_PARENT_CATEGORY");

        // Soft-deleted product in child category must still block category deletion -> 400
        db.Products.Add(new Product
        {
            SellerId = 1,
            CategoryId = child.Id,
            Title = "Archived Laptop",
            Price = 20000m,
            StockQuantity = 0,
            IsDeleted = true,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var deleteAct = () => catalog.DeleteCategoryAsync(child.Id);
        (await deleteAct.Should().ThrowAsync<BadRequestException>())
            .Which.Code.Should().Be("CATEGORY_NOT_EMPTY");

        // Invalid specification AttributeId throws 400 INVALID_ATTRIBUTE_ID
        var invalidSpecAct = () => catalog.CreateProductAsync(new UpsertProductRequest
        {
            Title = "Spec Validation Product",
            Description = "Has invalid attribute ID.",
            CategoryId = 1,
            PriceUah = 1000m,
            StockQuantity = 1,
            ImageUrls = ["/uploads/products/test.jpg"],
            Specifications = [new UpsertProductSpecificationRequest { AttributeId = 9999, Value = "Invalid" }]
        });
        (await invalidSpecAct.Should().ThrowAsync<BadRequestException>())
            .Which.Code.Should().Be("INVALID_ATTRIBUTE_ID");
    }

    [Fact]
    public async Task SellerReviewsCount_ReflectsSellerTotal_AndDuplicateReviewsAreBlocked()
    {
        using var db = TestDbContextFactory.Create(nameof(SellerReviewsCount_ReflectsSellerTotal_AndDuplicateReviewsAreBlocked));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Products.AddRange(
            new Product { Id = 801, SellerId = 30, CategoryId = 1, Title = "Phone A", Price = 10000m, StockQuantity = 5, ReviewsCount = 1, CreatedAt = DateTime.UtcNow },
            new Product { Id = 802, SellerId = 30, CategoryId = 1, Title = "Phone B", Price = 12000m, StockQuantity = 5, ReviewsCount = 1, CreatedAt = DateTime.UtcNow });

        var order = new Order
        {
            Id = 810,
            UserId = 10,
            TotalPrice = 22000m,
            ShippingAddress = "Kyiv",
            OrderStatus = OrderStatus.Completed,
            PaymentStatus = PaymentStatus.Succeeded,
            CreatedAt = DateTime.UtcNow,
            Items =
            [
                new OrderItem { ProductId = 801, SellerId = 30, Quantity = 1, PriceAtPurchase = 10000m, OrderStatus = OrderStatus.Completed },
                new OrderItem { ProductId = 802, SellerId = 30, Quantity = 1, PriceAtPurchase = 12000m, OrderStatus = OrderStatus.Completed }
            ]
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        var buyerMock = CreateUserMock(10, isAdmin: false);
        var reviewService = new ReviewService(db, buyerMock.Object);
        var catalogService = new CatalogService(db, buyerMock.Object, new Mock<IPhotoUploadService>().Object);

        await reviewService.CreateReviewAsync(new CreateReviewRequest { ProductId = 801, Rating = 5, Comment = "Great phone A" });
        await reviewService.CreateReviewAsync(new CreateReviewRequest { ProductId = 802, Rating = 4, Comment = "Good phone B" });

        // Duplicate review on same product is rejected with 409
        var dupAct = () => reviewService.CreateReviewAsync(new CreateReviewRequest { ProductId = 801, Rating = 1, Comment = "Duplicate" });
        (await dupAct.Should().ThrowAsync<ConflictException>())
            .Which.Code.Should().Be("REVIEW_ALREADY_EXISTS");

        // Product 801 has 1 review, while Seller 30 has 2 total reviews
        var details = await catalogService.GetProductByIdAsync(801);
        details.ReviewsCount.Should().Be(1);
        details.Seller.ReviewsCount.Should().Be(2);

        var search = await catalogService.SearchProductsAsync(new CatalogSearchQuery { SellerId = 30 });
        search.Items.Should().HaveCount(2);
        search.Items.First(i => i.Id == 801).ReviewsCount.Should().Be(1);
        search.Items.First(i => i.Id == 801).Seller.ReviewsCount.Should().Be(2);
    }

    [Fact]
    public async Task UserDeactivation_SyncsAccountStatus_AndReportServiceEnforcesAdminGuard()
    {
        using var db = TestDbContextFactory.Create(nameof(UserDeactivation_SyncsAccountStatus_AndReportServiceEnforcesAdminGuard));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var userMock = CreateUserMock(10, isAdmin: false);
        var adminMock = CreateUserMock(1, isAdmin: true);

        // UserService uses live DB settings and sets AccountStatus = Deactivated
        var userStoreMock = new Mock<IUserStore<ApplicationUser>>();
        var userManager = new UserManager<ApplicationUser>(
            userStoreMock.Object, null!, null!, null!, null!, null!, null!, null!, null!);
        var userService = new UserService(db, userManager, userMock.Object);

        await userService.DeactivateMyAccountAsync();
        var deactivatedUser = await db.Users.AsNoTracking().FirstAsync(u => u.Id == 10);
        deactivatedUser.AccountStatus.Should().Be(AccountStatus.Deactivated);

        // Non-admin calling ReportService directly is blocked
        var nonAdminReports = new ReportService(db, userMock.Object);
        await FluentActions.Invoking(() => nonAdminReports.GetReportsAsync(null, new PaginationQuery()))
            .Should().ThrowAsync<ForbiddenException>();

        // Admin calling ReportService with invalid pagination clamps cleanly
        var adminReports = new ReportService(db, adminMock.Object);
        var page = await adminReports.GetReportsAsync(null, new PaginationQuery { Page = 0, PageSize = 500 });
        page.Page.Should().Be(1);
        page.PageSize.Should().Be(100);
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
