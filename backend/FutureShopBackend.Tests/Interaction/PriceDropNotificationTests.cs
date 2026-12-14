using FluentAssertions;
using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Services;
using FutureShopBackend.Tests.TestHelpers;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace FutureShopBackend.Tests.Interaction;

/// <summary>
/// Unit tests verifying price-drop detection, wishlist tracking filtering, single-event deduplication,
/// notification read/unread endpoints, and HTML/plain-text email template rendering and delivery.
/// </summary>
public class PriceDropNotificationTests
{
    [Fact]
    public async Task PriceDrop_CreatesNotificationAndSendsEmail_OnlyForUsersTrackingInWishlist()
    {
        using var db = TestDbContextFactory.Create(nameof(PriceDrop_CreatesNotificationAndSendsEmail_OnlyForUsersTrackingInWishlist));
        await TestDbContextFactory.SeedTestDataAsync(db);

        // User 10 tracks price drops (TrackPriceDrop = true); User 20 opted out (TrackPriceDrop = false).
        var sellerMock = CreateUserMock(30);
        var user10Mock = CreateUserMock(10);
        var user20Mock = CreateUserMock(20);

        var emailSenderMock = new Mock<IEmailSender>();
        var renderer = new PriceDropEmailTemplateRenderer();
        var priceDropService = new NotificationService(db, sellerMock.Object, renderer, emailSenderMock.Object);
        var catalogService = new CatalogService(db, sellerMock.Object, new Mock<IPhotoUploadService>().Object, priceDropService);

        var created = await catalogService.CreateProductAsync(new UpsertProductRequest
        {
            Title = "OLED Monitor 32",
            Description = "High refresh rate OLED display.",
            CategoryId = 1,
            PriceUah = 20000m,
            StockQuantity = 5,
            ImageUrls = ["https://example.com/oled.jpg"]
        });

        var commerceUser10 = new CommerceService(db, user10Mock.Object);
        var commerceUser20 = new CommerceService(db, user20Mock.Object);
        await commerceUser10.AddToWishlistAsync(created.Id, trackPriceDrop: true);
        await commerceUser20.AddToWishlistAsync(created.Id, trackPriceDrop: false);

        // Act: drop price from 20000 -> 16000 (-20%)
        await catalogService.UpdateProductAsync(created.Id, new UpsertProductRequest
        {
            Title = "OLED Monitor 32",
            Description = "High refresh rate OLED display.",
            CategoryId = 1,
            PriceUah = 16000m,
            StockQuantity = 5,
            ImageUrls = ["https://example.com/oled.jpg"]
        });

        // Assert: only User 10 received a notification and email; User 20 did not
        var notifications = await db.Notifications.AsNoTracking().ToListAsync();
        notifications.Should().ContainSingle();
        notifications[0].UserId.Should().Be(10);
        notifications[0].Type.Should().Be(NotificationService.PriceDropNotificationType);
        notifications[0].RelatedEntityId.Should().Be(created.Id);
        notifications[0].Message.Should().Contain("20,000.00");
        notifications[0].Message.Should().Contain("16,000.00");
        notifications[0].Message.Should().Contain("-20%");
        notifications[0].IsRead.Should().BeFalse();

        emailSenderMock.Verify(
            s => s.SendEmailAsync(
                It.Is<EmailMessage>(m =>
                    m.ToEmail == "user@test.com" &&
                    m.Subject.Contains("-20%") &&
                    m.HtmlBody.Contains("OLED Monitor 32") &&
                    m.TextBody.Contains("16,000.00")),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task SamePriceChangeOrPriceIncrease_DoesNotCreateDuplicateOrSpuriousNotifications()
    {
        using var db = TestDbContextFactory.Create(nameof(SamePriceChangeOrPriceIncrease_DoesNotCreateDuplicateOrSpuriousNotifications));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var sellerMock = CreateUserMock(30);
        var user10Mock = CreateUserMock(10);
        var emailSenderMock = new Mock<IEmailSender>();
        var renderer = new PriceDropEmailTemplateRenderer();
        var priceDropService = new NotificationService(db, sellerMock.Object, renderer, emailSenderMock.Object);
        var catalogService = new CatalogService(db, sellerMock.Object, new Mock<IPhotoUploadService>().Object, priceDropService);

        var created = await catalogService.CreateProductAsync(new UpsertProductRequest
        {
            Title = "Wireless Mouse",
            Description = "Ergonomic wireless gaming mouse.",
            CategoryId = 1,
            PriceUah = 2500m,
            StockQuantity = 10,
            ImageUrls = ["https://example.com/mouse.jpg"]
        });

        await new CommerceService(db, user10Mock.Object).AddToWishlistAsync(created.Id, trackPriceDrop: true);

        // Price INCREASE (2500 -> 3000) must NOT create any notification
        await catalogService.UpdateProductAsync(created.Id, new UpsertProductRequest
        {
            Title = "Wireless Mouse",
            Description = "Ergonomic wireless gaming mouse.",
            CategoryId = 1,
            PriceUah = 3000m,
            StockQuantity = 10,
            ImageUrls = ["https://example.com/mouse.jpg"]
        });
        (await db.Notifications.CountAsync()).Should().Be(0);

        // Price DROP (3000 -> 2000) creates exactly 1 notification
        await catalogService.UpdateProductAsync(created.Id, new UpsertProductRequest
        {
            Title = "Wireless Mouse",
            Description = "Ergonomic wireless gaming mouse.",
            CategoryId = 1,
            PriceUah = 2000m,
            StockQuantity = 10,
            ImageUrls = ["https://example.com/mouse.jpg"]
        });
        (await db.Notifications.CountAsync()).Should().Be(1);

        // Re-triggering the exact same priceHistoryId must NOT create a duplicate notification or resend email
        var latestHistoryId = await db.ProductPriceHistories
            .OrderByDescending(h => h.Id)
            .Select(h => h.Id)
            .FirstAsync();
        var secondRunCount = await priceDropService.NotifyPriceDropAsync(
            created.Id, "Wireless Mouse", 30, 3000m, 2000m, latestHistoryId);
        secondRunCount.Should().Be(0);

        // Updating product title without changing price creates zero new notifications
        await catalogService.UpdateProductAsync(created.Id, new UpsertProductRequest
        {
            Title = "Wireless Mouse Pro",
            Description = "Ergonomic wireless gaming mouse.",
            CategoryId = 1,
            PriceUah = 2000m,
            StockQuantity = 8,
            ImageUrls = ["https://example.com/mouse.jpg"]
        });

        (await db.Notifications.CountAsync()).Should().Be(1);
        emailSenderMock.Verify(s => s.SendEmailAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task NotificationsApi_ListsUnreadCounts_MarksRead_AndEnforcesOwnership()
    {
        using var db = TestDbContextFactory.Create(nameof(NotificationsApi_ListsUnreadCounts_MarksRead_AndEnforcesOwnership));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Notifications.AddRange(
            new Notification { UserId = 10, Title = "Drop 1", Message = "M1", Type = "PriceDrop", IsRead = false, CreatedAt = DateTime.UtcNow.AddMinutes(-2) },
            new Notification { UserId = 10, Title = "Drop 2", Message = "M2", Type = "PriceDrop", IsRead = false, CreatedAt = DateTime.UtcNow.AddMinutes(-1) },
            new Notification { UserId = 20, Title = "Other User", Message = "M3", Type = "PriceDrop", IsRead = false, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var renderer = new PriceDropEmailTemplateRenderer();
        var emailSender = new Mock<IEmailSender>().Object;
        var user10Notifications = new NotificationService(db, CreateUserMock(10).Object, renderer, emailSender);
        var user20Notifications = new NotificationService(db, CreateUserMock(20).Object, renderer, emailSender);

        // Unread count & listing for user 10
        (await user10Notifications.GetUnreadCountAsync()).UnreadCount.Should().Be(2);
        var list = await user10Notifications.GetMyNotificationsAsync(new NotificationFilterQuery { UnreadOnly = true });
        list.TotalCount.Should().Be(2);

        // User 20 cannot mark User 10's notification as read -> 403
        var user10FirstId = list.Items[0].Id;
        await FluentActions.Invoking(() => user20Notifications.MarkAsReadAsync(user10FirstId))
            .Should().ThrowAsync<ForbiddenException>();

        // User 10 marks one notification as read -> unread count drops to 1
        var readOne = await user10Notifications.MarkAsReadAsync(user10FirstId);
        readOne.IsRead.Should().BeTrue();
        readOne.ReadAt.Should().NotBeNull();
        (await user10Notifications.GetUnreadCountAsync()).UnreadCount.Should().Be(1);

        // User 10 marks all remaining notifications as read -> unread count becomes 0
        var readAll = await user10Notifications.MarkAllAsReadAsync();
        readAll.MarkedAsReadCount.Should().Be(1);
        readAll.UnreadCount.Should().Be(0);
        (await user10Notifications.GetUnreadCountAsync()).UnreadCount.Should().Be(0);
    }

    [Fact]
    public void PriceDropEmailTemplateRenderer_HtmlEncodesUserFields_AndFormatsDiscount()
    {
        var renderer = new PriceDropEmailTemplateRenderer();
        var email = renderer.RenderPriceDropEmail(new PriceDropEmailModel
        {
            RecipientEmail = "buyer@example.com",
            RecipientName = "<script>alert(1)</script>",
            ProductId = 42,
            ProductTitle = "Phone <b>Ultra</b>",
            OldPriceUah = 10000m,
            NewPriceUah = 7500m,
            ProductUrl = "https://futuremarket.local/products/42"
        });

        email.Subject.Should().Contain("-25%");
        email.HtmlBody.Should().NotContain("<script>");
        email.HtmlBody.Should().Contain("&lt;script&gt;alert(1)&lt;/script&gt;");
        email.HtmlBody.Should().Contain("Phone &lt;b&gt;Ultra&lt;/b&gt;");
        email.HtmlBody.Should().Contain("7,500.00 UAH");
        email.TextBody.Should().Contain("2,500.00 UAH (-25%)");
    }

    private static Mock<ICurrentUserService> CreateUserMock(int userId)
    {
        var mock = new Mock<ICurrentUserService>();
        mock.Setup(c => c.IsAuthenticated).Returns(true);
        mock.Setup(c => c.UserId).Returns(userId);
        mock.Setup(c => c.IsAdmin).Returns(false);
        return mock;
    }
}
