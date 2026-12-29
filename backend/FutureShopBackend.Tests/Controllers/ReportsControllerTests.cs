using FutureShopBackend.Api.Controllers;
using FutureShopBackend.Application.DTO.Admin;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Services;
using FutureShopBackend.Tests.TestHelpers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace FutureShopBackend.Tests.Controllers;

public class ReportsControllerTests
{
    private sealed class FakeCurrentUserService(int? userId, bool isAdmin = false) : ICurrentUserService
    {
        public int? UserId => userId;
        public string? Email => "reporter@test.com";
        public string? Role => isAdmin ? "Admin" : "User";
        public bool IsAuthenticated => userId.HasValue;
        public bool IsAdmin => isAdmin;
        public bool IsCompany => false;
        public bool IsUser => !isAdmin;
        public bool IsGuest => false;
        public void EnsureOwner(int resourceOwnerId) { }
    }

    [Fact]
    public async Task CreateReport_ValidProductReport_Returns201AndPersists()
    {
        await using var db = TestDbContextFactory.Create(nameof(CreateReport_ValidProductReport_Returns201AndPersists));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Users.Add(new ApplicationUser
        {
            Id = 99,
            UserName = "reporter@test.com",
            NormalizedUserName = "REPORTER@TEST.COM",
            Email = "reporter@test.com",
            NormalizedEmail = "REPORTER@TEST.COM",
            PasswordHash = "hash",
            FullName = "Reporter User",
            RoleId = 3
        });
        db.Products.Add(new Product
        {
            Id = 100,
            SellerId = 10,
            CategoryId = 1,
            Title = "Test Phone",
            Price = 500m,
            StockQuantity = 5
        });
        await db.SaveChangesAsync();

        var service = new ReportService(db, new FakeCurrentUserService(99));
        var controller = new ReportsController(service);

        var request = new CreateReportRequest
        {
            TargetType = ReportTargetType.Product,
            TargetId = 100,
            Reason = "Counterfeit item",
            Description = "The listing uses fake photos."
        };

        var result = await controller.CreateReport(request, CancellationToken.None);

        var created = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(201, created.StatusCode);
        var dto = Assert.IsType<ReportDetailsDto>(created.Value);
        Assert.Equal(99, dto.ReporterId);
        Assert.Equal("reporter@test.com", dto.ReporterEmail);
        Assert.Equal(ReportTargetType.Product, dto.TargetType);
        Assert.Equal(100, dto.TargetId);
        Assert.Equal("Counterfeit item", dto.Reason);
        Assert.Equal("The listing uses fake photos.", dto.Description);
        Assert.Equal(ReportStatus.Pending, dto.Status);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("   ")]
    public async Task CreateReport_InvalidReasonLength_ThrowsBadRequest(string reason)
    {
        await using var db = TestDbContextFactory.Create(nameof(CreateReport_InvalidReasonLength_ThrowsBadRequest) + reason.Length);
        var service = new ReportService(db, new FakeCurrentUserService(10));

        var request = new CreateReportRequest
        {
            TargetType = ReportTargetType.Product,
            TargetId = 1,
            Reason = reason
        };

        await Assert.ThrowsAsync<BadRequestException>(() => service.CreateReportAsync(request));
    }

    [Fact]
    public async Task CreateReport_CommentTooLong_ThrowsBadRequest()
    {
        await using var db = TestDbContextFactory.Create(nameof(CreateReport_CommentTooLong_ThrowsBadRequest));
        var service = new ReportService(db, new FakeCurrentUserService(10));

        var request = new CreateReportRequest
        {
            TargetType = ReportTargetType.Product,
            TargetId = 1,
            Reason = "Spam",
            Description = new string('x', 2001)
        };

        await Assert.ThrowsAsync<BadRequestException>(() => service.CreateReportAsync(request));
    }

    [Fact]
    public async Task CreateReport_TargetNotFound_ThrowsNotFound()
    {
        await using var db = TestDbContextFactory.Create(nameof(CreateReport_TargetNotFound_ThrowsNotFound));
        var service = new ReportService(db, new FakeCurrentUserService(10));

        var request = new CreateReportRequest
        {
            TargetType = ReportTargetType.Product,
            TargetId = 9999,
            Reason = "Spam listing"
        };

        await Assert.ThrowsAsync<NotFoundException>(() => service.CreateReportAsync(request));
    }

    [Fact]
    public async Task CreateReport_OwnProduct_ThrowsBadRequest()
    {
        await using var db = TestDbContextFactory.Create(nameof(CreateReport_OwnProduct_ThrowsBadRequest));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Products.Add(new Product
        {
            Id = 200,
            SellerId = 10,
            CategoryId = 1,
            Title = "My Own Phone",
            Price = 500m,
            StockQuantity = 5
        });
        await db.SaveChangesAsync();

        var service = new ReportService(db, new FakeCurrentUserService(10));
        var request = new CreateReportRequest
        {
            TargetType = ReportTargetType.Product,
            TargetId = 200,
            Reason = "Test reason"
        };

        await Assert.ThrowsAsync<BadRequestException>(() => service.CreateReportAsync(request));
    }

    [Fact]
    public async Task CreateReport_OwnReview_ThrowsBadRequest()
    {
        await using var db = TestDbContextFactory.Create(nameof(CreateReport_OwnReview_ThrowsBadRequest));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Reviews.Add(new Review
        {
            Id = 300,
            UserId = 10,
            ProductId = 1,
            Rating = 5,
            Comment = "Great!"
        });
        await db.SaveChangesAsync();

        var service = new ReportService(db, new FakeCurrentUserService(10));
        var request = new CreateReportRequest
        {
            TargetType = ReportTargetType.Review,
            TargetId = 300,
            Reason = "Test reason"
        };

        await Assert.ThrowsAsync<BadRequestException>(() => service.CreateReportAsync(request));
    }

    [Fact]
    public async Task CreateReport_SelfUser_ThrowsBadRequest()
    {
        await using var db = TestDbContextFactory.Create(nameof(CreateReport_SelfUser_ThrowsBadRequest));
        var service = new ReportService(db, new FakeCurrentUserService(10));

        var request = new CreateReportRequest
        {
            TargetType = ReportTargetType.User,
            TargetId = 10,
            Reason = "Test reason"
        };

        await Assert.ThrowsAsync<BadRequestException>(() => service.CreateReportAsync(request));
    }

    [Fact]
    public async Task CreateReport_DuplicateReport_ThrowsBadRequest()
    {
        await using var db = TestDbContextFactory.Create(nameof(CreateReport_DuplicateReport_ThrowsBadRequest));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Products.Add(new Product
        {
            Id = 400,
            SellerId = 10,
            CategoryId = 1,
            Title = "Other Seller Phone",
            Price = 500m,
            StockQuantity = 5
        });
        await db.SaveChangesAsync();

        var service = new ReportService(db, new FakeCurrentUserService(99));
        var request = new CreateReportRequest
        {
            TargetType = ReportTargetType.Product,
            TargetId = 400,
            Reason = "Spam listing"
        };

        await service.CreateReportAsync(request);
        await Assert.ThrowsAsync<BadRequestException>(() => service.CreateReportAsync(request));
    }

    [Fact]
    public async Task GetReports_FiltersByStatus_ReturnsMatchingReports()
    {
        await using var db = TestDbContextFactory.Create(nameof(GetReports_FiltersByStatus_ReturnsMatchingReports));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Reports.AddRange(
            new Report { Id = 1, UserId = 10, TargetType = ReportTargetType.Product, TargetId = 1, Reason = "Spam", Status = ReportStatus.Pending },
            new Report { Id = 2, UserId = 10, TargetType = ReportTargetType.Product, TargetId = 2, Reason = "Fake", Status = ReportStatus.Resolved });
        await db.SaveChangesAsync();

        var service = new ReportService(db, new FakeCurrentUserService(10, isAdmin: true));
        var controller = new ReportsController(service);

        var result = await controller.GetReports(ReportStatus.Pending, new PaginationQuery(), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var paged = Assert.IsType<PagedResponse<ReportDetailsDto>>(ok.Value);
        Assert.Equal(1, paged.TotalCount);
        Assert.Single(paged.Items);
        Assert.Equal(ReportStatus.Pending, paged.Items[0].Status);
    }

    [Fact]
    public async Task UpdateReportStatus_ValidReport_UpdatesStatus()
    {
        await using var db = TestDbContextFactory.Create(nameof(UpdateReportStatus_ValidReport_UpdatesStatus));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Reports.Add(new Report
        {
            Id = 5,
            UserId = 10,
            TargetType = ReportTargetType.Product,
            TargetId = 1,
            Reason = "Spam",
            Status = ReportStatus.Pending
        });
        await db.SaveChangesAsync();

        var service = new ReportService(db, new FakeCurrentUserService(10, isAdmin: true));
        var controller = new ReportsController(service);

        var result = await controller.UpdateReportStatus(
            5,
            new ResolveReportRequest { Status = ReportStatus.Resolved, ModeratorNote = "Reviewed and resolved" },
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<ReportDetailsDto>(ok.Value);
        Assert.Equal(ReportStatus.Resolved, dto.Status);
        Assert.Equal("Reviewed and resolved", dto.ModeratorNote);

        var auditLog = Assert.Single(db.AuditLogs);
        Assert.Equal(10, auditLog.ActorUserId);
        Assert.Equal("UpdateReportStatus", auditLog.Action);
        Assert.Equal("Report", auditLog.TargetEntityType);
        Assert.Equal("5", auditLog.TargetEntityId);
    }

    [Fact]
    public async Task CreateReport_WithOptionalScreenshots_PersistsAndReturnsAcrossAdminQueries()
    {
        await using var db = TestDbContextFactory.Create(nameof(CreateReport_WithOptionalScreenshots_PersistsAndReturnsAcrossAdminQueries));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Products.Add(new Product
        {
            Id = 500,
            SellerId = 30,
            CategoryId = 1,
            Title = "Suspicious Listing",
            Price = 1000m,
            StockQuantity = 1
        });
        await db.SaveChangesAsync();

        var reporterService = new ReportService(db, new FakeCurrentUserService(10));
        var created = await reporterService.CreateReportAsync(new CreateReportRequest
        {
            TargetType = ReportTargetType.Product,
            TargetId = 500,
            Reason = "Fraudulent photos",
            Description = "Attached proof screenshots.",
            ScreenshotUrls =
            [
                " /uploads/reports/proof1.png ",
                "https://cdn.example.com/evidence/proof2.jpg",
                "/uploads/reports/proof1.png"
            ]
        });

        Assert.Equal(2, created.ScreenshotUrls.Count);
        Assert.Equal("/uploads/reports/proof1.png", created.ScreenshotUrls[0]);
        Assert.Equal("https://cdn.example.com/evidence/proof2.jpg", created.ScreenshotUrls[1]);

        var adminService = new ReportService(db, new FakeCurrentUserService(1, isAdmin: true));
        var list = await adminService.GetReportsAsync(ReportStatus.Pending, new PaginationQuery());
        var fetched = Assert.Single(list.Items);
        Assert.Equal(created.ScreenshotUrls, fetched.ScreenshotUrls);

        var updated = await adminService.UpdateReportStatusAsync(
            created.Id,
            new ResolveReportRequest { Status = ReportStatus.InReview, ModeratorNote = "Reviewing screenshots" });
        Assert.Equal(created.ScreenshotUrls, updated.ScreenshotUrls);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("/uploads/../etc/passwd")]
    [InlineData("not-a-valid-url")]
    public async Task CreateReport_InvalidScreenshotUrl_ThrowsBadRequest(string badUrl)
    {
        await using var db = TestDbContextFactory.Create(nameof(CreateReport_InvalidScreenshotUrl_ThrowsBadRequest) + Math.Abs(badUrl.GetHashCode()));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Products.Add(new Product
        {
            Id = 510,
            SellerId = 30,
            CategoryId = 1,
            Title = "Listing",
            Price = 500m,
            StockQuantity = 1
        });
        await db.SaveChangesAsync();

        var service = new ReportService(db, new FakeCurrentUserService(10));
        var ex = await Assert.ThrowsAsync<BadRequestException>(() => service.CreateReportAsync(new CreateReportRequest
        {
            TargetType = ReportTargetType.Product,
            TargetId = 510,
            Reason = "Spam listing",
            ScreenshotUrls = [badUrl]
        }));

        Assert.Equal("INVALID_SCREENSHOT_URL", ex.Code);
    }

    [Fact]
    public async Task UploadScreenshots_DelegatesToPhotoUploadServiceInReportsFolder_AndEnforcesLimit()
    {
        await using var db = TestDbContextFactory.Create(nameof(UploadScreenshots_DelegatesToPhotoUploadServiceInReportsFolder_AndEnforcesLimit));

        var uploadMock = new Mock<IPhotoUploadService>();
        uploadMock
            .Setup(u => u.UploadPhotosAsync(It.IsAny<IEnumerable<IFormFile>>(), "reports", It.IsAny<CancellationToken>()))
            .ReturnsAsync(["/uploads/reports/shot1.png"]);

        var service = new ReportService(db, new FakeCurrentUserService(10), uploadMock.Object);
        var controller = new ReportsController(service);

        var pngHeader = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00 };
        var formFiles = new FormFileCollection
        {
            new FormFile(new MemoryStream(pngHeader), 0, pngHeader.Length, "files", "proof.png")
            {
                Headers = new HeaderDictionary(),
                ContentType = "image/png"
            }
        };

        var result = await controller.UploadScreenshots(formFiles, CancellationToken.None);
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var urls = Assert.IsAssignableFrom<IReadOnlyList<string>>(ok.Value);
        Assert.Single(urls, "/uploads/reports/shot1.png");

        // Uploading more than 5 screenshots is rejected
        var tooMany = new FormFileCollection();
        for (var i = 0; i < 6; i++)
        {
            tooMany.Add(new FormFile(new MemoryStream(pngHeader), 0, pngHeader.Length, "files", $"proof{i}.png")
            {
                Headers = new HeaderDictionary(),
                ContentType = "image/png"
            });
        }

        var ex = await Assert.ThrowsAsync<BadRequestException>(() => service.UploadReportScreenshotsAsync(tooMany));
        Assert.Equal("MAX_SCREENSHOT_COUNT_EXCEEDED", ex.Code);
    }
}
