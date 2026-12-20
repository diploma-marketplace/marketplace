using FluentAssertions;
using FutureShopBackend.Api.Controllers;
using FutureShopBackend.Api.Filters;
using FutureShopBackend.Application.DTO.Commerce;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Application.Validation;
using FutureShopBackend.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Moq;
using System.Text;

namespace FutureShopBackend.Tests.Controllers;

/// <summary>
/// Unit tests for PaymentsController endpoints and the RejectRealCardDataAttribute HTTP filter.
/// </summary>
public class PaymentsControllerTests
{
    private readonly Mock<IPaymentService> _serviceMock = new();
    private readonly PaymentsController _controller;

    public PaymentsControllerTests()
    {
        _controller = new PaymentsController(_serviceMock.Object);
    }

    [Fact]
    public async Task InitiateTestPayment_ReturnsCreatedWithPaymentDetails()
    {
        var expected = new PaymentDetailsResponse
        {
            PaymentId = 15,
            OrderId = 42,
            AmountUah = 1999m,
            Method = PaymentMethod.TestCard,
            Status = PaymentStatus.Pending,
            OrderStatus = OrderStatus.Created,
            IsSandbox = true,
            SandboxTransactionReference = "SBX-42-AABBCCDDEEFF",
            CreatedAt = DateTimeOffset.UtcNow
        };

        _serviceMock
            .Setup(s => s.InitiateTestPaymentAsync(It.Is<InitiateTestPaymentRequest>(r => r.OrderId == 42), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _controller.InitiateTestPayment(new InitiateTestPaymentRequest { OrderId = 42 }, CancellationToken.None);

        var created = result.Result.Should().BeOfType<CreatedAtActionResult>().Subject;
        created.ActionName.Should().Be(nameof(PaymentsController.GetPaymentByOrderId));
        created.Value.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task ConfirmTestPayment_ReturnsOkWithPaidOrderStatus()
    {
        var expected = new PaymentDetailsResponse
        {
            PaymentId = 15,
            OrderId = 42,
            AmountUah = 1999m,
            Method = PaymentMethod.TestCard,
            Status = PaymentStatus.Succeeded,
            OrderStatus = OrderStatus.Paid,
            IsSandbox = true,
            SandboxTransactionReference = "SBX-42-AABBCCDDEEFF",
            CreatedAt = DateTimeOffset.UtcNow,
            ProcessedAt = DateTimeOffset.UtcNow
        };

        _serviceMock
            .Setup(s => s.ConfirmTestPaymentAsync(15, It.Is<ConfirmTestPaymentRequest>(r => r.SimulateSuccess), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _controller.ConfirmTestPayment(15, new ConfirmTestPaymentRequest { SimulateSuccess = true, SandboxToken = "sbx_ok_test" }, CancellationToken.None);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task GetPaymentHistoryByOrderId_ReturnsOkWithTransactions()
    {
        var expected = new OrderPaymentHistoryResponse
        {
            OrderId = 42,
            OrderNumber = "ORD-000042",
            OrderStatus = OrderStatus.Paid,
            PaymentStatus = PaymentStatus.Succeeded,
            Transactions = []
        };

        _serviceMock
            .Setup(s => s.GetPaymentHistoryByOrderIdAsync(42, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _controller.GetPaymentHistoryByOrderId(42, CancellationToken.None);

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task RejectRealCardDataFilter_BlocksForbiddenCardPayloadBeforeModelBinding()
    {
        var httpContext = new DefaultHttpContext();
        var bodyBytes = Encoding.UTF8.GetBytes("{\"orderId\":10,\"cardNumber\":\"4111111111111111\",\"cvv\":\"123\"}");
        httpContext.Request.Path = "/api/payments/checkout";
        httpContext.Request.Body = new MemoryStream(bodyBytes);
        httpContext.Request.ContentLength = bodyBytes.Length;

        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var executingContext = new ResourceExecutingContext(actionContext, [], []);
        var nextCalled = false;

        var filter = new RejectRealCardDataAttribute();
        await filter.OnResourceExecutionAsync(executingContext, () =>
        {
            nextCalled = true;
            return Task.FromResult(new ResourceExecutedContext(actionContext, []));
        });

        nextCalled.Should().BeFalse();
        var badRequest = executingContext.Result.Should().BeOfType<BadRequestObjectResult>().Subject;
        var error = badRequest.Value.Should().BeOfType<ApiErrorResponse>().Subject;
        error.Code.Should().Be(SandboxPaymentGuard.RealCardDataErrorCode);
        error.Message.Should().NotContain("4111111111111111");
    }

    [Fact]
    public async Task RejectRealCardDataFilter_AllowsValidSandboxPayloadAndRewindsBody()
    {
        var httpContext = new DefaultHttpContext();
        var payload = "{\"simulateSuccess\":true,\"sandboxToken\":\"sbx_tok_valid_01\"}";
        var bodyBytes = Encoding.UTF8.GetBytes(payload);
        httpContext.Request.Path = "/api/payments/1/confirm";
        httpContext.Request.Body = new MemoryStream(bodyBytes);
        httpContext.Request.ContentLength = bodyBytes.Length;

        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var executingContext = new ResourceExecutingContext(actionContext, [], []);
        var nextCalled = false;

        var filter = new RejectRealCardDataAttribute();
        await filter.OnResourceExecutionAsync(executingContext, () =>
        {
            nextCalled = true;
            return Task.FromResult(new ResourceExecutedContext(actionContext, []));
        });

        nextCalled.Should().BeTrue();
        executingContext.Result.Should().BeNull();
        httpContext.Request.Body.Position.Should().Be(0);
    }
}
