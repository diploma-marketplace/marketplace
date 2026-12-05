using FluentAssertions;
using FutureShopBackend.Application.DTO.Admin;
using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.DTO.Commerce;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Services;
using FutureShopBackend.Tests.TestHelpers;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace FutureShopBackend.Tests.Admin;

/// <summary>
/// Unit tests for private AdminService operations and role enforcement.
/// </summary>
public class AdminServiceTests
{
    [Fact]
    public async Task AdminService_WhenNonAdmin_ThrowsForbiddenException()
    {
        // Arrange
        using var db = TestDbContextFactory.Create(nameof(AdminService_WhenNonAdmin_ThrowsForbiddenException));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var nonAdminMock = new Mock<ICurrentUserService>();
        nonAdminMock.Setup(c => c.IsAuthenticated).Returns(true);
        nonAdminMock.Setup(c => c.UserId).Returns(10);
        nonAdminMock.Setup(c => c.IsAdmin).Returns(false);

        var reportService = new ReportService(db, nonAdminMock.Object);
        var adminService = new AdminService(db, nonAdminMock.Object, reportService);

        // Act & Assert
        await FluentActions.Invoking(() => adminService.GetUsersAsync(new AdminUserFilterQuery()))
            .Should().ThrowAsync<ForbiddenException>();
        await FluentActions.Invoking(() => adminService.GetPlatformAnalyticsAsync())
            .Should().ThrowAsync<ForbiddenException>();
        await FluentActions.Invoking(() => adminService.GetAuditLogsAsync(new PaginationQuery()))
            .Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task AdminService_WhenAdmin_ManagesUsersAnalyticsAndAuditLogs()
    {
        // Arrange
        using var db = TestDbContextFactory.Create(nameof(AdminService_WhenAdmin_ManagesUsersAnalyticsAndAuditLogs));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Products.Add(new Product
        {
            SellerId = 10,
            CategoryId = 1,
            Title = "Test Active Product",
            Price = 1500m,
            StockQuantity = 3,
            IsDeleted = false,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var adminMock = new Mock<ICurrentUserService>();
        adminMock.Setup(c => c.IsAuthenticated).Returns(true);
        adminMock.Setup(c => c.UserId).Returns(1);
        adminMock.Setup(c => c.IsAdmin).Returns(true);

        var reportService = new ReportService(db, adminMock.Object);
        var adminService = new AdminService(db, adminMock.Object, reportService);

        // Act - List users
        var usersPage = await adminService.GetUsersAsync(new AdminUserFilterQuery { Page = 1, PageSize = 20 });
        usersPage.TotalCount.Should().Be(4);

        // Act - Block user and record audit log
        var blocked = await adminService.UpdateUserStatusAsync(10, new UpdateUserStatusRequest
        {
            Status = AccountStatus.TemporarilyBlocked,
            Reason = "Policy violation during moderation review"
        });
        blocked.AccountStatus.Should().Be(AccountStatus.TemporarilyBlocked);

        // Act - Analytics & Audit logs
        var analytics = await adminService.GetPlatformAnalyticsAsync();
        analytics.TotalUsersCount.Should().Be(4);
        analytics.TotalActiveProductsCount.Should().Be(1);

        var logs = await adminService.GetAuditLogsAsync(new PaginationQuery { Page = 1, PageSize = 10 });
        logs.Items.Should().Contain(l => l.Action == "UpdateUserStatus" && l.TargetEntityId == "10");
    }

    [Fact]
    public async Task AdminService_PersistsPlatformSettings_EnforcesDynamicLimits_AndDistinguishesBlockStatuses()
    {
        // Arrange
        using var db = TestDbContextFactory.Create(nameof(AdminService_PersistsPlatformSettings_EnforcesDynamicLimits_AndDistinguishesBlockStatuses));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var adminMock = new Mock<ICurrentUserService>();
        adminMock.Setup(c => c.IsAuthenticated).Returns(true);
        adminMock.Setup(c => c.UserId).Returns(1);
        adminMock.Setup(c => c.IsAdmin).Returns(true);

        var adminService = new AdminService(db, adminMock.Object, new ReportService(db, adminMock.Object));

        // Act - Update persistent settings with a tighter user listing limit of 1
        var updatedSettings = await adminService.UpdatePlatformSettingsAsync(new PlatformSettingsDto
        {
            DefaultUserActiveListingsLimit = 1,
            VerifiedFopActiveListingsLimit = 50,
            CommissionPercentage = 7.5m,
            EnabledDeliveryMethods = [DeliveryMethod.Courier],
            EnabledPaymentMethods = [PaymentMethod.TestCard]
        });

        updatedSettings.DefaultUserActiveListingsLimit.Should().Be(1);
        updatedSettings.CommissionPercentage.Should().Be(7.5m);

        var reloaded = await adminService.GetPlatformSettingsAsync();
        reloaded.DefaultUserActiveListingsLimit.Should().Be(1);
        reloaded.EnabledDeliveryMethods.Should().ContainSingle().Which.Should().Be(DeliveryMethod.Courier);

        // Verify CatalogService enforces the live persisted limit (1) for regular user 10
        var userMock = new Mock<ICurrentUserService>();
        userMock.Setup(c => c.IsAuthenticated).Returns(true);
        userMock.Setup(c => c.UserId).Returns(10);
        userMock.Setup(c => c.IsAdmin).Returns(false);
        var catalogService = new CatalogService(db, userMock.Object, new Mock<IPhotoUploadService>().Object);

        await catalogService.CreateProductAsync(new UpsertProductRequest
        {
            Title = "Allowed First Listing",
            Description = "First listing within dynamic limit.",
            CategoryId = 1,
            PriceUah = 500m,
            StockQuantity = 1,
            ImageUrls = ["/uploads/products/p1.jpg"]
        });

        var secondAct = () => catalogService.CreateProductAsync(new UpsertProductRequest
        {
            Title = "Rejected Second Listing",
            Description = "Exceeds dynamic limit of 1.",
            CategoryId = 1,
            PriceUah = 600m,
            StockQuantity = 1,
            ImageUrls = ["/uploads/products/p2.jpg"]
        });
        (await secondAct.Should().ThrowAsync<BadRequestException>())
            .Which.Code.Should().Be("LISTING_LIMIT_EXCEEDED");

        // Verify PermanentlyBlocked is distinct from Deactivated
        var permBlocked = await adminService.UpdateUserStatusAsync(10, new UpdateUserStatusRequest
        {
            Status = AccountStatus.PermanentlyBlocked,
            Reason = "Repeated fraud violations"
        });
        permBlocked.AccountStatus.Should().Be(AccountStatus.PermanentlyBlocked);

        var filteredBlocked = await adminService.GetUsersAsync(new AdminUserFilterQuery { Status = AccountStatus.PermanentlyBlocked });
        filteredBlocked.Items.Should().ContainSingle(u => u.Id == 10 && u.AccountStatus == AccountStatus.PermanentlyBlocked);

        var filteredDeactivated = await adminService.GetUsersAsync(new AdminUserFilterQuery { Status = AccountStatus.Deactivated });
        filteredDeactivated.Items.Should().NotContain(u => u.Id == 10);
    }

    [Fact]
    public async Task AdminCatalogAndReviewActions_WriteAuditLogs()
    {
        // Arrange
        using var db = TestDbContextFactory.Create(nameof(AdminCatalogAndReviewActions_WriteAuditLogs));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var product = new Product
        {
            Id = 501,
            SellerId = 10,
            CategoryId = 1,
            Title = "Moderated Listing",
            Price = 1200m,
            StockQuantity = 2,
            IsDeleted = false,
            CreatedAt = DateTime.UtcNow
        };
        var review = new Review
        {
            Id = 601,
            UserId = 10,
            ProductId = 501,
            SellerId = 30,
            Rating = 4,
            Comment = "Test review",
            CreatedAt = DateTime.UtcNow
        };
        db.Products.Add(product);
        db.Reviews.Add(review);
        await db.SaveChangesAsync();

        var adminMock = new Mock<ICurrentUserService>();
        adminMock.Setup(c => c.IsAuthenticated).Returns(true);
        adminMock.Setup(c => c.UserId).Returns(1);
        adminMock.Setup(c => c.IsAdmin).Returns(true);

        var catalogService = new CatalogService(db, adminMock.Object, new Mock<IPhotoUploadService>().Object);
        var reviewService = new ReviewService(db, adminMock.Object);

        // Act
        await catalogService.UpdateProductStatusAsync(501, new UpdateProductStatusRequest { Status = ProductStatus.Hidden });
        var attr = await catalogService.AddCategoryAttributeAsync(1, new UpsertCategoryAttributeRequest { Name = "Weight" });
        await catalogService.UpdateCategoryAttributeAsync(1, attr.Id, new UpsertCategoryAttributeRequest { Name = "Net Weight" });
        await catalogService.DeleteCategoryAttributeAsync(1, attr.Id);
        await reviewService.DeleteReviewAsync(601);

        // Assert
        var actions = await db.AuditLogs.AsNoTracking().Select(a => a.Action).ToListAsync();
        actions.Should().Contain("UpdateProductStatus");
        actions.Should().Contain("AddCategoryAttribute");
        actions.Should().Contain("UpdateCategoryAttribute");
        actions.Should().Contain("DeleteCategoryAttribute");
        actions.Should().Contain("DeleteReview");
    }

    [Fact]
    public async Task CreateOrdersFromCart_WhenCompanyOrAdmin_ThrowsForbiddenException()
    {
        // Arrange
        using var db = TestDbContextFactory.Create(nameof(CreateOrdersFromCart_WhenCompanyOrAdmin_ThrowsForbiddenException));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var companyMock = new Mock<ICurrentUserService>();
        companyMock.Setup(c => c.IsAuthenticated).Returns(true);
        companyMock.Setup(c => c.UserId).Returns(30); // Company role 2
        companyMock.Setup(c => c.IsAdmin).Returns(false);

        var commerceService = new CommerceService(db, companyMock.Object);

        var request = new CreateOrderRequest
        {
            PaymentMethod = PaymentMethod.TestCard,
            Shipping = new ShippingDetailsDto
            {
                RecipientFullName = "Company Rep",
                RecipientPhone = "+380991112233",
                DeliveryMethod = DeliveryMethod.Courier,
                City = "Kyiv",
                AddressOrBranch = "Khreshchatyk 1"
            }
        };

        // Act & Assert
        var act = () => commerceService.CreateOrdersFromCartAsync(request);
        (await act.Should().ThrowAsync<ForbiddenException>())
            .Which.Code.Should().Be("BUYER_ROLE_REQUIRED");
    }
}
