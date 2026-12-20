using FluentAssertions;
using FutureShopBackend.Api.Controllers;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace FutureShopBackend.Tests.Controllers;

/// <summary>
/// Unit tests verifying ConversationsController endpoint wiring and HTTP status codes.
/// </summary>
public class ConversationsControllerTests
{
    private readonly Mock<IConversationService> _serviceMock = new();
    private readonly ConversationsController _controller;

    public ConversationsControllerTests()
    {
        _controller = new ConversationsController(_serviceMock.Object);
    }

    [Fact]
    public async Task GetUnreadCount_ReturnsOkWithSummary()
    {
        var expected = new UnreadMessagesCountResponse { TotalUnreadMessages = 4, UnreadConversationsCount = 2 };
        _serviceMock.Setup(s => s.GetUnreadCountAsync(It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await _controller.GetUnreadCount(CancellationToken.None);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task MarkConversationAsRead_ReturnsOkWithReceipt()
    {
        var expected = new MarkMessagesReadResponse
        {
            ConversationId = 7,
            MarkedAsReadCount = 3,
            TotalUnreadMessages = 1,
            ReadAt = DateTimeOffset.UtcNow
        };
        _serviceMock.Setup(s => s.MarkConversationAsReadAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await _controller.MarkConversationAsRead(7, CancellationToken.None);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task GetMessages_ForwardsPollingQueryParameters()
    {
        var query = new ConversationMessagesQuery { AfterMessageId = 42, MarkAsRead = false, Page = 1, PageSize = 25 };
        var expected = new PagedResponse<ChatMessageDto> { Items = [], Page = 1, PageSize = 25, TotalCount = 0 };
        _serviceMock.Setup(s => s.GetMessagesAsync(5, query, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await _controller.GetMessages(5, query, CancellationToken.None);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeEquivalentTo(expected);
    }
}
