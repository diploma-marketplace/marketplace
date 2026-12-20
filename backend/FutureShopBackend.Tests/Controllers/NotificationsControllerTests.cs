using FluentAssertions;
using FutureShopBackend.Api.Controllers;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace FutureShopBackend.Tests.Controllers;

/// <summary>
/// Unit tests verifying NotificationsController endpoints and HTTP responses.
/// </summary>
public class NotificationsControllerTests
{
    private readonly Mock<INotificationService> _serviceMock = new();
    private readonly NotificationsController _controller;

    public NotificationsControllerTests()
    {
        _controller = new NotificationsController(_serviceMock.Object);
    }

    [Fact]
    public async Task GetMyNotifications_ReturnsOkWithPagedResponse()
    {
        var query = new NotificationFilterQuery { UnreadOnly = true, Page = 1, PageSize = 10 };
        var expected = new PagedResponse<NotificationDto>
        {
            Items = [new NotificationDto { Id = 1, Title = "Price dropped", Type = "PriceDrop" }],
            Page = 1,
            PageSize = 10,
            TotalCount = 1
        };
        _serviceMock.Setup(s => s.GetMyNotificationsAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await _controller.GetMyNotifications(query, CancellationToken.None);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task GetUnreadCount_ReturnsOkWithCount()
    {
        var expected = new NotificationUnreadCountResponse { UnreadCount = 3 };
        _serviceMock.Setup(s => s.GetUnreadCountAsync(It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await _controller.GetUnreadCount(CancellationToken.None);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task MarkAsRead_AndMarkAllAsRead_ReturnOk()
    {
        var single = new NotificationDto { Id = 5, Title = "Drop", IsRead = true };
        var all = new MarkAllNotificationsReadResponse { MarkedAsReadCount = 2, UnreadCount = 0, ReadAt = DateTimeOffset.UtcNow };

        _serviceMock.Setup(s => s.MarkAsReadAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(single);
        _serviceMock.Setup(s => s.MarkAllAsReadAsync(It.IsAny<CancellationToken>())).ReturnsAsync(all);

        var singleResult = await _controller.MarkAsRead(5, CancellationToken.None);
        singleResult.Result.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeEquivalentTo(single);

        var allResult = await _controller.MarkAllAsRead(CancellationToken.None);
        allResult.Result.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeEquivalentTo(all);
    }
}
