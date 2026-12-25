using FluentAssertions;
using FutureShopBackend.Application.DTO.Commerce;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Application.Validation;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Persistence;
using FutureShopBackend.Infrastructure.Services;
using FutureShopBackend.Tests.TestHelpers;
using Microsoft.EntityFrameworkCore;
using Moq;
using System.Text.Json;

namespace FutureShopBackend.Tests.Commerce;

/// <summary>
/// Unit tests for sandbox payment simulation, order Paid status transition, transaction history persistence,
/// role/ownership enforcement, and strict blocking of real bank card data.
/// </summary>
public class SandboxPaymentTests
{
    [Fact]
    public async Task SandboxPayment_Success_TransitionsOrderToPaid_SavesHistory_AndCompletesLifecycle()
    {
        using var db = TestDbContextFactory.Create(nameof(SandboxPayment_Success_TransitionsOrderToPaid_SavesHistory_AndCompletesLifecycle));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var orderId = await CreateOrderInCartAsync(db, buyerId: 10, sellerId: 30, price: 4500m, PaymentMethod.TestCard);

        var buyerPaymentService = new PaymentService(db, CreateUserMock(10, isAdmin: false).Object);
        var sellerPaymentService = new PaymentService(db, CreateUserMock(30, isAdmin: false).Object);
        var sellerCommerce = new CommerceService(db, CreateUserMock(30, isAdmin: false).Object);
        var buyerCommerce = new CommerceService(db, CreateUserMock(10, isAdmin: false).Object);

        // Initiate sandbox checkout
        var initiated = await buyerPaymentService.InitiateTestPaymentAsync(new InitiateTestPaymentRequest { OrderId = orderId });
        initiated.Status.Should().Be(PaymentStatus.Pending);
        initiated.OrderStatus.Should().Be(OrderStatus.Created);
        initiated.IsSandbox.Should().BeTrue();
        initiated.AmountUah.Should().Be(4500m);
        initiated.SandboxTransactionReference.Should().StartWith($"SBX-{orderId}-");
        initiated.ProcessedAt.Should().BeNull();

        // Confirm sandbox payment with valid opaque sandbox token
        var confirmed = await buyerPaymentService.ConfirmTestPaymentAsync(initiated.PaymentId, new ConfirmTestPaymentRequest
        {
            SimulateSuccess = true,
            SandboxToken = "sbx_tok_approve_01"
        });

        confirmed.Status.Should().Be(PaymentStatus.Succeeded);
        confirmed.OrderStatus.Should().Be(OrderStatus.Paid);
        confirmed.IsSandbox.Should().BeTrue();
        confirmed.ProcessedAt.Should().NotBeNull();
        confirmed.FailureReason.Should().BeNull();

        // Verify order and order items transitioned to Paid in DB
        var orderInDb = await db.Orders.Include(o => o.Items).AsNoTracking().FirstAsync(o => o.Id == orderId);
        orderInDb.OrderStatus.Should().Be(OrderStatus.Paid);
        orderInDb.PaymentStatus.Should().Be(PaymentStatus.Succeeded);
        orderInDb.Items.Should().OnlyContain(i => i.OrderStatus == OrderStatus.Paid);

        // Verify transaction persisted in DB with no card fields and visible to seller
        var txInDb = await db.PaymentTransactions.AsNoTracking().SingleAsync(t => t.OrderId == orderId);
        txInDb.Status.Should().Be(PaymentStatus.Succeeded);
        txInDb.IsSandbox.Should().BeTrue();
        txInDb.SandboxToken.Should().Be("sbx_tok_approve_01");

        var sellerView = await sellerPaymentService.GetPaymentByOrderIdAsync(orderId);
        sellerView.PaymentId.Should().Be(initiated.PaymentId);
        sellerView.Status.Should().Be(PaymentStatus.Succeeded);

        // Complete the full order lifecycle after payment: Paid -> ConfirmedBySeller -> Shipped -> Delivered -> Completed
        (await sellerCommerce.UpdateOrderStatusAsync(orderId, new UpdateOrderStatusRequest { Status = OrderStatus.ConfirmedBySeller })).Status.Should().Be(OrderStatus.ConfirmedBySeller);
        (await sellerCommerce.UpdateOrderStatusAsync(orderId, new UpdateOrderStatusRequest { Status = OrderStatus.Shipped, TrackingNumber = "NP-2045001122" })).Status.Should().Be(OrderStatus.Shipped);
        (await sellerCommerce.UpdateOrderStatusAsync(orderId, new UpdateOrderStatusRequest { Status = OrderStatus.Delivered })).Status.Should().Be(OrderStatus.Delivered);
        (await buyerCommerce.UpdateOrderStatusAsync(orderId, new UpdateOrderStatusRequest { Status = OrderStatus.Completed })).Status.Should().Be(OrderStatus.Completed);
    }

    [Fact]
    public async Task SandboxPayment_SimulatedFailure_AllowsRetry_AndPreservesFullTransactionHistory()
    {
        using var db = TestDbContextFactory.Create(nameof(SandboxPayment_SimulatedFailure_AllowsRetry_AndPreservesFullTransactionHistory));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var orderId = await CreateOrderInCartAsync(db, buyerId: 10, sellerId: 30, price: 2999m, PaymentMethod.TestCard);
        var buyerPaymentService = new PaymentService(db, CreateUserMock(10, isAdmin: false).Object);

        // First attempt fails
        var attempt1 = await buyerPaymentService.InitiateTestPaymentAsync(new InitiateTestPaymentRequest { OrderId = orderId });
        var failed = await buyerPaymentService.ConfirmTestPaymentAsync(attempt1.PaymentId, new ConfirmTestPaymentRequest
        {
            SimulateSuccess = false,
            SandboxToken = "sbx_tok_decline"
        });

        failed.Status.Should().Be(PaymentStatus.Failed);
        failed.OrderStatus.Should().Be(OrderStatus.Created);
        failed.FailureReason.Should().NotBeNullOrWhiteSpace();

        // Confirming an already failed payment must fail with PAYMENT_ALREADY_PROCESSED
        await FluentActions.Invoking(() => buyerPaymentService.ConfirmTestPaymentAsync(attempt1.PaymentId, new ConfirmTestPaymentRequest
        {
            SimulateSuccess = true
        })).Should().ThrowAsync<BadRequestException>().Where(ex => ex.Code == "PAYMENT_ALREADY_PROCESSED");

        // Second attempt succeeds
        var attempt2 = await buyerPaymentService.InitiateTestPaymentAsync(new InitiateTestPaymentRequest { OrderId = orderId });
        var succeeded = await buyerPaymentService.ConfirmTestPaymentAsync(attempt2.PaymentId, new ConfirmTestPaymentRequest
        {
            SimulateSuccess = true
        });
        succeeded.Status.Should().Be(PaymentStatus.Succeeded);
        succeeded.OrderStatus.Should().Be(OrderStatus.Paid);

        // Full history contains both transactions (newest first)
        var history = await buyerPaymentService.GetPaymentHistoryByOrderIdAsync(orderId);
        history.OrderId.Should().Be(orderId);
        history.OrderStatus.Should().Be(OrderStatus.Paid);
        history.PaymentStatus.Should().Be(PaymentStatus.Succeeded);
        history.Transactions.Should().HaveCount(2);
        history.LatestPayment!.PaymentId.Should().Be(attempt2.PaymentId);
        history.Transactions.Select(t => t.Status).Should().ContainInOrder(PaymentStatus.Succeeded, PaymentStatus.Failed);

        // Buyer's paginated payment list includes both records
        var myPayments = await buyerPaymentService.GetMyPaymentsAsync(new PaginationQuery { Page = 1, PageSize = 10 });
        myPayments.TotalCount.Should().Be(2);
        myPayments.Items.Should().HaveCount(2);

        // Initiating another payment on an already-paid order is rejected
        await FluentActions.Invoking(() => buyerPaymentService.InitiateTestPaymentAsync(new InitiateTestPaymentRequest { OrderId = orderId }))
            .Should().ThrowAsync<BadRequestException>().Where(ex => ex.Code == "ORDER_ALREADY_PAID");
    }

    [Theory]
    [InlineData("4111111111111111")]
    [InlineData("4111 1111 1111 1111")]
    [InlineData("4242-4242-4242-4242")]
    [InlineData("5555555555554444")]
    [InlineData("378282246310005")]
    [InlineData("5168757312345678")]
    [InlineData("sbx_4111111111111111")]
    [InlineData("12/28")]
    [InlineData("05/2029")]
    [InlineData("123")]
    [InlineData("4567")]
    public async Task ConfirmTestPayment_StrictlyBlocksRealBankCardDataInSandboxToken(string forbiddenToken)
    {
        using var db = TestDbContextFactory.Create(nameof(ConfirmTestPayment_StrictlyBlocksRealBankCardDataInSandboxToken) + "_" + Math.Abs(forbiddenToken.GetHashCode()));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var orderId = await CreateOrderInCartAsync(db, buyerId: 10, sellerId: 30, price: 1200m, PaymentMethod.TestCard);
        var buyerPaymentService = new PaymentService(db, CreateUserMock(10, isAdmin: false).Object);
        var initiated = await buyerPaymentService.InitiateTestPaymentAsync(new InitiateTestPaymentRequest { OrderId = orderId });

        var ex = await FluentActions.Invoking(() => buyerPaymentService.ConfirmTestPaymentAsync(initiated.PaymentId, new ConfirmTestPaymentRequest
        {
            SimulateSuccess = true,
            SandboxToken = forbiddenToken
        })).Should().ThrowAsync<BadRequestException>();

        ex.Which.Code.Should().Be(SandboxPaymentGuard.RealCardDataErrorCode);
        // Never echo sensitive submitted input back in the error message
        ex.Which.Message.Should().NotContain(forbiddenToken);

        // Transaction and order must remain Pending / Created and untouched in DB
        var txInDb = await db.PaymentTransactions.AsNoTracking().SingleAsync(t => t.Id == initiated.PaymentId);
        txInDb.Status.Should().Be(PaymentStatus.Pending);
        txInDb.SandboxToken.Should().BeNull();
    }

    [Theory]
    [InlineData("{\"orderId\":1,\"cardNumber\":\"4111111111111111\"}")]
    [InlineData("{\"orderId\":1,\"card_number\":\"4111-1111-1111-1111\"}")]
    [InlineData("{\"orderId\":1,\"pan\":\"5555555555554444\"}")]
    [InlineData("{\"simulateSuccess\":true,\"cvv\":\"123\"}")]
    [InlineData("{\"simulateSuccess\":true,\"expiryDate\":\"12/28\"}")]
    [InlineData("{\"simulateSuccess\":true,\"cardHolderName\":\"IVAN PETRENKO\"}")]
    [InlineData("{\"simulateSuccess\":true,\"card\":{\"number\":\"4242424242424242\"}}")]
    [InlineData("{\"simulateSuccess\":true,\"sandboxToken\":\"4111 1111 1111 1111\"}")]
    [InlineData("{\"orderId\":4111111111111111}")]
    public void SandboxPaymentGuard_ValidateJsonPayload_RejectsAnyCardFieldsOrPanValues(string json)
    {
        using var doc = JsonDocument.Parse(json);

        var act = () => SandboxPaymentGuard.ValidateJsonPayload(doc.RootElement);
        act.Should().Throw<BadRequestException>()
            .Where(ex => ex.Code == SandboxPaymentGuard.RealCardDataErrorCode);
    }

    [Fact]
    public async Task SandboxPayment_EnforcesRbacOwnershipAndOrderEligibility()
    {
        using var db = TestDbContextFactory.Create(nameof(SandboxPayment_EnforcesRbacOwnershipAndOrderEligibility));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var orderId = await CreateOrderInCartAsync(db, buyerId: 10, sellerId: 30, price: 850m, PaymentMethod.TestCard);
        var codOrderId = await CreateOrderInCartAsync(db, buyerId: 10, sellerId: 30, price: 500m, PaymentMethod.CashOnDelivery);

        var buyerService = new PaymentService(db, CreateUserMock(10, isAdmin: false).Object);
        var otherUserService = new PaymentService(db, CreateUserMock(20, isAdmin: false).Object);
        var companyService = new PaymentService(db, CreateUserMock(30, isAdmin: false).Object);
        var adminService = new PaymentService(db, CreateUserMock(1, isAdmin: true).Object);

        // Company role cannot initiate payments
        await FluentActions.Invoking(() => companyService.InitiateTestPaymentAsync(new InitiateTestPaymentRequest { OrderId = orderId }))
            .Should().ThrowAsync<ForbiddenException>().Where(ex => ex.Code == "BUYER_ROLE_REQUIRED");

        // Another user cannot pay for buyer 10's order
        await FluentActions.Invoking(() => otherUserService.InitiateTestPaymentAsync(new InitiateTestPaymentRequest { OrderId = orderId }))
            .Should().ThrowAsync<ForbiddenException>();

        // CashOnDelivery order cannot use online sandbox checkout
        await FluentActions.Invoking(() => buyerService.InitiateTestPaymentAsync(new InitiateTestPaymentRequest { OrderId = codOrderId }))
            .Should().ThrowAsync<BadRequestException>().Where(ex => ex.Code == "PAYMENT_METHOD_NOT_SUPPORTED");

        // Buyer initiates payment; another user cannot confirm or inspect it, but Admin can inspect it
        var initiated = await buyerService.InitiateTestPaymentAsync(new InitiateTestPaymentRequest { OrderId = orderId });

        await FluentActions.Invoking(() => otherUserService.ConfirmTestPaymentAsync(initiated.PaymentId, new ConfirmTestPaymentRequest { SimulateSuccess = true }))
            .Should().ThrowAsync<ForbiddenException>();

        await FluentActions.Invoking(() => otherUserService.GetPaymentByOrderIdAsync(orderId))
            .Should().ThrowAsync<ForbiddenException>();

        var adminView = await adminService.GetPaymentHistoryByOrderIdAsync(orderId);
        adminView.Transactions.Should().HaveCount(1);
    }

    [Fact]
    public async Task SandboxPayment_AdminReturnAfterPayment_MarksTransactionRefunded()
    {
        using var db = TestDbContextFactory.Create(nameof(SandboxPayment_AdminReturnAfterPayment_MarksTransactionRefunded));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var orderId = await CreateOrderInCartAsync(db, buyerId: 10, sellerId: 30, price: 3200m, PaymentMethod.TestCard);
        var buyerPayment = new PaymentService(db, CreateUserMock(10, isAdmin: false).Object);
        var adminCommerce = new CommerceService(db, CreateUserMock(1, isAdmin: true).Object);

        var initiated = await buyerPayment.InitiateTestPaymentAsync(new InitiateTestPaymentRequest { OrderId = orderId });
        await buyerPayment.ConfirmTestPaymentAsync(initiated.PaymentId, new ConfirmTestPaymentRequest { SimulateSuccess = true });

        await adminCommerce.UpdateOrderStatusAsync(orderId, new UpdateOrderStatusRequest { Status = OrderStatus.Returned });

        var refunded = await buyerPayment.GetPaymentByOrderIdAsync(orderId);
        refunded.Status.Should().Be(PaymentStatus.Refunded);
        refunded.OrderStatus.Should().Be(OrderStatus.Returned);
    }

    private static async Task<int> CreateOrderInCartAsync(
        AppDbContext db,
        int buyerId,
        int sellerId,
        decimal price,
        PaymentMethod paymentMethod)
    {
        var product = new Product
        {
            SellerId = sellerId,
            CategoryId = 1,
            Title = $"Test Product {Guid.NewGuid():N}",
            Price = price,
            StockQuantity = 10,
            IsDeleted = false,
            CreatedAt = DateTime.UtcNow
        };
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var existingCart = await db.Carts.Include(c => c.Items).FirstOrDefaultAsync(c => c.UserId == buyerId);
        if (existingCart is null)
        {
            existingCart = new Cart { UserId = buyerId };
            db.Carts.Add(existingCart);
        }
        existingCart.Items.Add(new CartItem { ProductId = product.Id, Quantity = 1 });
        await db.SaveChangesAsync();

        var commerce = new CommerceService(db, CreateUserMock(buyerId, isAdmin: false).Object);
        var checkout = await commerce.CreateOrdersFromCartAsync(new CreateOrderRequest
        {
            PaymentMethod = paymentMethod,
            Shipping = new ShippingDetailsDto
            {
                RecipientFullName = "Buyer Name",
                RecipientPhone = "+380991234567",
                DeliveryMethod = DeliveryMethod.Courier,
                City = "Kyiv",
                AddressOrBranch = "Khreshchatyk 1"
            }
        });

        return checkout.Orders[0].Id;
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
