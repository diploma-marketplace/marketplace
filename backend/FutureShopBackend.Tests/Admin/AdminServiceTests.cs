using FluentAssertions;
using FutureShopBackend.Application.DTO.Admin;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Services;
using FutureShopBackend.Tests.TestHelpers;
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
}
