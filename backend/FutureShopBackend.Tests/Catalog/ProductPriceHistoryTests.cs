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
/// Unit tests verifying price change recording in the price history table
/// and dynamic price history retrieval across 30, 90, and 365-day windows.
/// </summary>
public class ProductPriceHistoryTests
{
    private readonly Mock<IPhotoUploadService> _photoUploadServiceMock = new();

    [Fact]
    public async Task CreateProduct_RecordsInitialPriceHistorySnapshot()
    {
        // Arrange
        using var db = TestDbContextFactory.Create(nameof(CreateProduct_RecordsInitialPriceHistorySnapshot));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var currentUserMock = CreateSellerUserMock(userId: 10);
        var service = new CatalogService(db, currentUserMock.Object, _photoUploadServiceMock.Object);

        var request = new UpsertProductRequest
        {
            Title = "Wireless Headphones",
            Description = "Noise-cancelling wireless headphones with long battery life.",
            CategoryId = 1,
            PriceUah = 4500m,
            StockQuantity = 10,
            Condition = ProductCondition.New,
            ImageUrls = ["/uploads/products/headphones.jpg"]
        };

        // Act
        var created = await service.CreateProductAsync(request);

        // Assert
        var historyRows = await db.ProductPriceHistories
            .Where(h => h.ProductId == created.Id)
            .ToListAsync();

        historyRows.Should().HaveCount(1);
        historyRows[0].Price.Should().Be(4500m);
        created.PreviousPriceUah.Should().BeNull();
    }

    [Fact]
    public async Task UpdateProduct_WhenPriceChanges_RecordsNewPriceHistoryAndPopulatesPreviousPrice()
    {
        // Arrange
        using var db = TestDbContextFactory.Create(nameof(UpdateProduct_WhenPriceChanges_RecordsNewPriceHistoryAndPopulatesPreviousPrice));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var currentUserMock = CreateSellerUserMock(userId: 10);
        var service = new CatalogService(db, currentUserMock.Object, _photoUploadServiceMock.Object);

        var created = await service.CreateProductAsync(new UpsertProductRequest
        {
            Title = "4K Monitor",
            Description = "Ultra-sharp 27-inch 4K IPS display for work and gaming.",
            CategoryId = 1,
            PriceUah = 18000m,
            StockQuantity = 5,
            ImageUrls = ["/uploads/products/monitor.jpg"]
        });

        // Act
        var updated = await service.UpdateProductAsync(created.Id, new UpsertProductRequest
        {
            Title = "4K Monitor",
            Description = "Ultra-sharp 27-inch 4K IPS display for work and gaming.",
            CategoryId = 1,
            PriceUah = 15500m,
            StockQuantity = 5,
            ImageUrls = ["/uploads/products/monitor.jpg"]
        });

        // Assert
        var historyRows = await db.ProductPriceHistories
            .Where(h => h.ProductId == created.Id)
            .OrderBy(h => h.RecordedAt)
            .ThenBy(h => h.Id)
            .ToListAsync();

        historyRows.Should().HaveCount(2);
        historyRows[0].Price.Should().Be(18000m);
        historyRows[1].Price.Should().Be(15500m);
        updated.PriceUah.Should().Be(15500m);
        updated.PreviousPriceUah.Should().Be(18000m);
    }

    [Fact]
    public async Task UpdateProduct_WhenPriceIsUnchanged_DoesNotAddDuplicateHistoryEntry()
    {
        // Arrange
        using var db = TestDbContextFactory.Create(nameof(UpdateProduct_WhenPriceIsUnchanged_DoesNotAddDuplicateHistoryEntry));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var currentUserMock = CreateSellerUserMock(userId: 10);
        var service = new CatalogService(db, currentUserMock.Object, _photoUploadServiceMock.Object);

        var created = await service.CreateProductAsync(new UpsertProductRequest
        {
            Title = "Mechanical Keyboard",
            Description = "Tactile mechanical keyboard with RGB backlight.",
            CategoryId = 1,
            PriceUah = 3200m,
            StockQuantity = 8,
            ImageUrls = ["/uploads/products/kb.jpg"]
        });

        // Act - update title and stock without changing the price
        await service.UpdateProductAsync(created.Id, new UpsertProductRequest
        {
            Title = "Mechanical Keyboard Pro",
            Description = "Tactile mechanical keyboard with RGB backlight and hot-swap switches.",
            CategoryId = 1,
            PriceUah = 3200m,
            StockQuantity = 4,
            ImageUrls = ["/uploads/products/kb.jpg"]
        });

        // Assert
        var historyCount = await db.ProductPriceHistories.CountAsync(h => h.ProductId == created.Id);
        historyCount.Should().Be(1);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(90)]
    [InlineData(365)]
    public async Task GetProductPriceHistory_Supports30_90_And365DayWindows(int periodDays)
    {
        // Arrange
        using var db = TestDbContextFactory.Create($"{nameof(GetProductPriceHistory_Supports30_90_And365DayWindows)}_{periodDays}");
        await TestDbContextFactory.SeedTestDataAsync(db);

        var now = DateTime.UtcNow;
        var product = new Product
        {
            Id = 500,
            SellerId = 10,
            CategoryId = 1,
            Title = "Smartphone Flagship",
            Price = 28000m,
            StockQuantity = 5,
            CreatedAt = now.AddDays(-200)
        };

        db.Products.Add(product);
        db.ProductPriceHistories.AddRange(
            new ProductPriceHistory { ProductId = 500, Price = 35000m, RecordedAt = now.AddDays(-200) },
            new ProductPriceHistory { ProductId = 500, Price = 32000m, RecordedAt = now.AddDays(-60) },
            new ProductPriceHistory { ProductId = 500, Price = 29000m, RecordedAt = now.AddDays(-15) },
            new ProductPriceHistory { ProductId = 500, Price = 28000m, RecordedAt = now.AddDays(-2) }
        );
        await db.SaveChangesAsync();

        var service = new CatalogService(db, new Mock<ICurrentUserService>().Object, _photoUploadServiceMock.Object);

        // Act
        var history = await service.GetProductPriceHistoryAsync(500, periodDays);

        // Assert
        history.ProductId.Should().Be(500);
        history.PeriodDays.Should().Be(periodDays);
        history.CurrentPriceUah.Should().Be(28000m);
        history.Points.Should().BeInAscendingOrder(p => p.Date);
        history.Points.Last().Date.Should().Be(DateOnly.FromDateTime(now));
        history.Points.Last().PriceUah.Should().Be(28000m);

        if (periodDays == 30)
        {
            // Anchored at -30d with 32000 (from -60d), then -15d (29000), -2d (28000), today (28000)
            history.HighestPriceUah.Should().Be(32000m);
            history.LowestPriceUah.Should().Be(28000m);
            history.Points[0].Date.Should().Be(DateOnly.FromDateTime(now.AddDays(-30)));
            history.Points[0].PriceUah.Should().Be(32000m);
        }
        else if (periodDays == 90)
        {
            // Anchored at -90d with 35000 (from -200d), then -60d (32000), -15d (29000), -2d (28000), today (28000)
            history.HighestPriceUah.Should().Be(35000m);
            history.LowestPriceUah.Should().Be(28000m);
            history.Points[0].Date.Should().Be(DateOnly.FromDateTime(now.AddDays(-90)));
            history.Points[0].PriceUah.Should().Be(35000m);
        }
        else if (periodDays == 365)
        {
            // Starts at -200d (35000), then -60d (32000), -15d (29000), -2d (28000), today (28000)
            history.HighestPriceUah.Should().Be(35000m);
            history.LowestPriceUah.Should().Be(28000m);
            history.Points[0].Date.Should().Be(DateOnly.FromDateTime(now.AddDays(-200)));
            history.Points[0].PriceUah.Should().Be(35000m);
        }
    }

    [Fact]
    public async Task GetProductPriceHistory_WhenMultipleChangesOccurSameDay_UsesLatestPriceForThatDate()
    {
        // Arrange
        using var db = TestDbContextFactory.Create(nameof(GetProductPriceHistory_WhenMultipleChangesOccurSameDay_UsesLatestPriceForThatDate));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var now = DateTime.UtcNow;
        var fiveDaysAgoBase = now.Date.AddDays(-5);

        db.Products.Add(new Product
        {
            Id = 501,
            SellerId = 10,
            CategoryId = 1,
            Title = "SSD 2TB NVMe",
            Price = 5400m,
            StockQuantity = 10,
            CreatedAt = fiveDaysAgoBase
        });

        db.ProductPriceHistories.AddRange(
            new ProductPriceHistory { ProductId = 501, Price = 6000m, RecordedAt = fiveDaysAgoBase.AddHours(9) },
            new ProductPriceHistory { ProductId = 501, Price = 5400m, RecordedAt = fiveDaysAgoBase.AddHours(17) }
        );
        await db.SaveChangesAsync();

        var service = new CatalogService(db, new Mock<ICurrentUserService>().Object, _photoUploadServiceMock.Object);

        // Act
        var history = await service.GetProductPriceHistoryAsync(501, 30);

        // Assert
        var targetDate = DateOnly.FromDateTime(fiveDaysAgoBase);
        history.Points.Where(p => p.Date == targetDate).Should().ContainSingle()
            .Which.PriceUah.Should().Be(5400m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(60)]
    [InlineData(180)]
    [InlineData(-30)]
    public async Task GetProductPriceHistory_WhenPeriodDaysIsInvalid_ThrowsBadRequestException(int invalidPeriod)
    {
        // Arrange
        using var db = TestDbContextFactory.Create($"{nameof(GetProductPriceHistory_WhenPeriodDaysIsInvalid_ThrowsBadRequestException)}_{invalidPeriod}");
        await TestDbContextFactory.SeedTestDataAsync(db);

        var service = new CatalogService(db, new Mock<ICurrentUserService>().Object, _photoUploadServiceMock.Object);

        // Act
        var act = () => service.GetProductPriceHistoryAsync(1, invalidPeriod);

        // Assert
        var ex = await act.Should().ThrowAsync<BadRequestException>();
        ex.Which.Code.Should().Be("INVALID_PERIOD_DAYS");
    }

    [Fact]
    public async Task GetProductPriceHistory_WhenProductDoesNotExistOrIsDeleted_ThrowsNotFoundException()
    {
        // Arrange
        using var db = TestDbContextFactory.Create(nameof(GetProductPriceHistory_WhenProductDoesNotExistOrIsDeleted_ThrowsNotFoundException));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Products.Add(new Product
        {
            Id = 502,
            SellerId = 10,
            CategoryId = 1,
            Title = "Deleted Product",
            Price = 1000m,
            StockQuantity = 0,
            IsDeleted = true,
            CreatedAt = DateTime.UtcNow.AddDays(-10)
        });
        await db.SaveChangesAsync();

        var service = new CatalogService(db, new Mock<ICurrentUserService>().Object, _photoUploadServiceMock.Object);

        // Act & Assert
        await FluentActions.Invoking(() => service.GetProductPriceHistoryAsync(9999, 30))
            .Should().ThrowAsync<NotFoundException>();

        await FluentActions.Invoking(() => service.GetProductPriceHistoryAsync(502, 30))
            .Should().ThrowAsync<NotFoundException>();
    }

    private static Mock<ICurrentUserService> CreateSellerUserMock(int userId)
    {
        var mock = new Mock<ICurrentUserService>();
        mock.Setup(c => c.IsAuthenticated).Returns(true);
        mock.Setup(c => c.UserId).Returns(userId);
        mock.Setup(c => c.IsAdmin).Returns(false);
        return mock;
    }
}
