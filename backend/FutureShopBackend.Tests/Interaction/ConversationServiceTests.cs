using FluentAssertions;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Infrastructure.Services;
using FutureShopBackend.Tests.TestHelpers;
using Moq;

namespace FutureShopBackend.Tests.Interaction;

/// <summary>
/// Unit tests for buyer-seller messaging: strict two-participant access (403), self-chat prevention,
/// unread counts, explicit read receipts, incremental polling cursors, realtime notifier hooks,
/// and message length and frequency rate limiting.
/// </summary>
public class ConversationServiceTests
{
    [Fact]
    public async Task StartConversation_WithSelf_ThrowsBadRequestException()
    {
        using var db = TestDbContextFactory.Create(nameof(StartConversation_WithSelf_ThrowsBadRequestException));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var product = new Product
        {
            Id = 900,
            SellerId = 10,
            CategoryId = 1,
            Title = "Self Product",
            Price = 1000m,
            StockQuantity = 1,
            CreatedAt = DateTime.UtcNow
        };
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var service = new ConversationService(db, CreateUserMock(10).Object);

        var act = () => service.StartConversationAsync(new StartConversationRequest
        {
            SellerId = 10,
            ProductId = 900,
            InitialMessage = "Hello myself"
        });

        (await act.Should().ThrowAsync<BadRequestException>())
            .Which.Code.Should().Be("SELF_CONVERSATION_FORBIDDEN");
    }

    [Fact]
    public async Task StartConversation_WhenSellerDoesNotOwnProduct_ThrowsBadRequestException()
    {
        using var db = TestDbContextFactory.Create(nameof(StartConversation_WhenSellerDoesNotOwnProduct_ThrowsBadRequestException));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Products.Add(new Product
        {
            Id = 901,
            SellerId = 30,
            CategoryId = 1,
            Title = "Company Product",
            Price = 2000m,
            StockQuantity = 5,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new ConversationService(db, CreateUserMock(10).Object);

        var act = () => service.StartConversationAsync(new StartConversationRequest
        {
            SellerId = 20, // Wrong seller (product belongs to 30)
            ProductId = 901,
            InitialMessage = "Is this available?"
        });

        (await act.Should().ThrowAsync<BadRequestException>())
            .Which.Code.Should().Be("INVALID_PRODUCT_SELLER");
    }

    [Fact]
    public async Task ConversationAndMessages_AreAccessibleOnlyToTwoParticipants_Returns403ForOthers()
    {
        using var db = TestDbContextFactory.Create(nameof(ConversationAndMessages_AreAccessibleOnlyToTwoParticipants_Returns403ForOthers));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Products.Add(new Product
        {
            Id = 902,
            SellerId = 30,
            CategoryId = 1,
            Title = "Laptop Pro",
            Price = 35000m,
            StockQuantity = 3,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var buyerService = new ConversationService(db, CreateUserMock(10).Object);
        var outsiderService = new ConversationService(db, CreateUserMock(20).Object);
        var nonParticipantAdminService = new ConversationService(db, CreateUserMock(1, isAdmin: true).Object);

        var created = await buyerService.StartConversationAsync(new StartConversationRequest
        {
            SellerId = 30,
            ProductId = 902,
            InitialMessage = "Hi, is warranty included?"
        });

        // Third-party user (20) gets 403 on all conversation endpoints
        await FluentActions.Invoking(() => outsiderService.GetConversationByIdAsync(created.Id))
            .Should().ThrowAsync<ForbiddenException>();
        await FluentActions.Invoking(() => outsiderService.GetMessagesAsync(created.Id, new ConversationMessagesQuery()))
            .Should().ThrowAsync<ForbiddenException>();
        await FluentActions.Invoking(() => outsiderService.SendMessageAsync(created.Id, new SendMessageRequest { Content = "Sneaking in" }))
            .Should().ThrowAsync<ForbiddenException>();
        await FluentActions.Invoking(() => outsiderService.MarkConversationAsReadAsync(created.Id))
            .Should().ThrowAsync<ForbiddenException>();

        // Even a non-participating Admin (1) gets 403 (strictly two participants only)
        await FluentActions.Invoking(() => nonParticipantAdminService.GetMessagesAsync(created.Id, new ConversationMessagesQuery()))
            .Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task UnreadCount_MarkAsRead_IncrementalPolling_AndRealtimeNotifier_WorkEndToEnd()
    {
        using var db = TestDbContextFactory.Create(nameof(UnreadCount_MarkAsRead_IncrementalPolling_AndRealtimeNotifier_WorkEndToEnd));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Products.Add(new Product
        {
            Id = 903,
            SellerId = 30,
            CategoryId = 1,
            Title = "Headphones ANC",
            Price = 5500m,
            StockQuantity = 4,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var notifierMock = new Mock<IChatRealtimeNotifier>();
        var buyerService = new ConversationService(db, CreateUserMock(10).Object, notifierMock.Object);
        var sellerService = new ConversationService(db, CreateUserMock(30).Object, notifierMock.Object);

        // Buyer starts conversation and sends a 2nd message
        var conv = await buyerService.StartConversationAsync(new StartConversationRequest
        {
            SellerId = 30,
            ProductId = 903,
            InitialMessage = "First question"
        });
        var secondMsg = await buyerService.SendMessageAsync(conv.Id, new SendMessageRequest { Content = "Second question" });

        // Seller sees 2 unread messages in 1 unread conversation; buyer sees 0
        var sellerUnreadBefore = await sellerService.GetUnreadCountAsync();
        sellerUnreadBefore.TotalUnreadMessages.Should().Be(2);
        sellerUnreadBefore.UnreadConversationsCount.Should().Be(1);

        var buyerUnread = await buyerService.GetUnreadCountAsync();
        buyerUnread.TotalUnreadMessages.Should().Be(0);

        // Background polling with markAsRead=false does NOT clear unread count
        var pollAll = await sellerService.GetMessagesAsync(conv.Id, new ConversationMessagesQuery { MarkAsRead = false });
        pollAll.TotalCount.Should().Be(2);
        (await sellerService.GetUnreadCountAsync()).TotalUnreadMessages.Should().Be(2);

        // Incremental polling with AfterMessageId returns only newer messages
        var firstMsgId = pollAll.Items[0].Id;
        var polledDelta = await sellerService.GetMessagesAsync(conv.Id, new ConversationMessagesQuery
        {
            AfterMessageId = firstMsgId,
            MarkAsRead = false
        });
        polledDelta.Items.Should().ContainSingle(m => m.Id == secondMsg.Id && m.Content == "Second question");

        // Explicit mark-as-read marks both messages read and updates unread count to 0
        var readResult = await sellerService.MarkConversationAsReadAsync(conv.Id);
        readResult.MarkedAsReadCount.Should().Be(2);
        readResult.TotalUnreadMessages.Should().Be(0);

        var sellerUnreadAfter = await sellerService.GetUnreadCountAsync();
        sellerUnreadAfter.TotalUnreadMessages.Should().Be(0);
        sellerUnreadAfter.UnreadConversationsCount.Should().Be(0);

        // Realtime notifier was invoked for both messages and the read receipt
        notifierMock.Verify(
            n => n.NotifyMessageSentAsync(conv.Id, 30, It.IsAny<ChatMessageDto>(), It.IsAny<UnreadMessagesCountResponse>(), It.IsAny<CancellationToken>()),
            Times.Exactly(2));
        notifierMock.Verify(
            n => n.NotifyMessagesReadAsync(conv.Id, 30, It.Is<MessagesReadEventDto>(e => e.MarkedAsReadCount == 2), It.Is<UnreadMessagesCountResponse>(u => u.TotalUnreadMessages == 0), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task SendMessage_EnforcesLengthAndBurstRateLimits()
    {
        using var db = TestDbContextFactory.Create(nameof(SendMessage_EnforcesLengthAndBurstRateLimits));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Products.Add(new Product
        {
            Id = 904,
            SellerId = 30,
            CategoryId = 1,
            Title = "Mechanical Keyboard",
            Price = 3200m,
            StockQuantity = 10,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var buyerService = new ConversationService(db, CreateUserMock(10).Object);
        var conv = await buyerService.StartConversationAsync(new StartConversationRequest
        {
            SellerId = 30,
            ProductId = 904,
            InitialMessage = "Msg 1"
        });

        // Empty / whitespace and >2000 character messages are rejected with 400
        (await FluentActions.Invoking(() => buyerService.SendMessageAsync(conv.Id, new SendMessageRequest { Content = "   " }))
            .Should().ThrowAsync<BadRequestException>())
            .Which.Code.Should().Be("MESSAGE_LENGTH_INVALID");

        var tooLong = new string('a', ConversationService.MaxMessageLength + 1);
        (await FluentActions.Invoking(() => buyerService.SendMessageAsync(conv.Id, new SendMessageRequest { Content = tooLong }))
            .Should().ThrowAsync<BadRequestException>())
            .Which.Code.Should().Be("MESSAGE_LENGTH_INVALID");

        // Send messages 2..5 (reaches burst limit of 5 messages per 10 seconds)
        for (var i = 2; i <= ConversationService.MaxMessagesPerShortWindow; i++)
        {
            await buyerService.SendMessageAsync(conv.Id, new SendMessageRequest { Content = $"Msg {i}" });
        }

        // 6th message within 10 seconds must fail with 429 TooManyRequestsException
        var rateLimited = await FluentActions.Invoking(() =>
                buyerService.SendMessageAsync(conv.Id, new SendMessageRequest { Content = "Msg 6 (spam)" }))
            .Should().ThrowAsync<TooManyRequestsException>();
        rateLimited.Which.StatusCode.Should().Be(429);
        rateLimited.Which.Code.Should().Be("MESSAGE_RATE_LIMIT_EXCEEDED");
    }

    private static Mock<ICurrentUserService> CreateUserMock(int userId, bool isAdmin = false)
    {
        var mock = new Mock<ICurrentUserService>();
        mock.Setup(c => c.IsAuthenticated).Returns(true);
        mock.Setup(c => c.UserId).Returns(userId);
        mock.Setup(c => c.IsAdmin).Returns(isAdmin);
        return mock;
    }
}
