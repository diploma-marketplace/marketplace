using FutureShopBackend.Application.DTO.Commerce;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Stripe;

namespace FutureShopBackend.Infrastructure.Services;

/// <summary>
/// Stripe test-mode payment service. Creates real Stripe Invoices and returns their hosted payment link.
/// Never accepts or stores real bank card data.
/// </summary>
public sealed class PaymentService(
    AppDbContext db,
    ICurrentUserService currentUser,
    IConfiguration configuration) : IPaymentService
{
    public async Task<PaymentDetailsResponse> ProcessTestCheckoutAsync(
        TestCheckoutRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = ServiceHelpers.RequireAuthenticatedUserId(currentUser);
        EnsureNotRealCardNumber(request.FakeToken);

        var order = await db.Orders
            .Include(o => o.User)
            .Include(o => o.Items)
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new NotFoundException($"Order with ID {request.OrderId} was not found.");

        EnsureBuyerOrAdmin(order, userId);
        EnsureOrderPayable(order);

        var secretKey = configuration["Stripe:SecretKey"];
        if (string.IsNullOrWhiteSpace(secretKey))
        {
            throw new BadRequestException(
                "Stripe secret key is not configured. Set 'Stripe:SecretKey' (e.g. sk_test_...) in configuration or user secrets.",
                "STRIPE_NOT_CONFIGURED");
        }

        var stripeClient = new StripeClient(secretKey);
        var customerService = new CustomerService(stripeClient);
        var invoiceService = new InvoiceService(stripeClient);
        var invoiceItemService = new InvoiceItemService(stripeClient);

        // 1. Create Stripe customer for the buyer
        var customer = await customerService.CreateAsync(new CustomerCreateOptions
        {
            Email = order.User.Email,
            Name = order.User.FullName,
            Metadata = new Dictionary<string, string>
            {
                ["user_id"] = order.UserId.ToString()
            }
        }, cancellationToken: cancellationToken);

        // 2. Create draft invoice linked to this order
        var draftInvoice = await invoiceService.CreateAsync(new InvoiceCreateOptions
        {
            Customer = customer.Id,
            CollectionMethod = "send_invoice",
            DaysUntilDue = 7,
            AutoAdvance = false,
            Currency = "uah",
            Metadata = new Dictionary<string, string>
            {
                ["order_id"] = order.Id.ToString(),
                ["sandbox_token"] = request.FakeToken.Trim()
            }
        }, cancellationToken: cancellationToken);

        // 3. Add each order item as an invoice line item
        foreach (var item in order.Items)
        {
            await invoiceItemService.CreateAsync(new InvoiceItemCreateOptions
            {
                Customer = customer.Id,
                Invoice = draftInvoice.Id,
                Currency = "uah",
                Quantity = item.Quantity,
                UnitAmountDecimal = item.PriceAtPurchase * 100m,
                Description = item.Product.Title
            }, cancellationToken: cancellationToken);
        }

        // 4. Finalize invoice so Stripe generates the hosted payment link
        var finalizedInvoice = await invoiceService.FinalizeInvoiceAsync(
            draftInvoice.Id,
            cancellationToken: cancellationToken);

        order.PaymentStatus = PaymentStatus.Pending;
        await db.SaveChangesAsync(cancellationToken);

        return new PaymentDetailsResponse
        {
            PaymentId = order.Id,
            OrderId = order.Id,
            AmountUah = order.TotalPrice,
            Method = Domain.Enums.PaymentMethod.TestCard,
            Status = order.PaymentStatus,
            SandboxTransactionReference = finalizedInvoice.Id,
            PaymentUrl = finalizedInvoice.HostedInvoiceUrl,
            CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(order.CreatedAt, DateTimeKind.Utc)),
            ProcessedAt = null
        };
    }

    public Task<PaymentDetailsResponse> InitiateTestPaymentAsync(
        InitiateTestPaymentRequest request,
        CancellationToken cancellationToken = default) =>
        ProcessTestCheckoutAsync(
            new TestCheckoutRequest
            {
                OrderId = request.OrderId,
                FakeToken = "tok_test_invoice",
                SimulateSuccess = true
            },
            cancellationToken);

    public async Task<PaymentDetailsResponse> ConfirmTestPaymentAsync(
        int paymentId,
        ConfirmTestPaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = ServiceHelpers.RequireAuthenticatedUserId(currentUser);
        EnsureNotRealCardNumber(request.SandboxToken);

        var order = await db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == paymentId, cancellationToken)
            ?? throw new NotFoundException($"Order with ID {paymentId} was not found.");

        EnsureBuyerOrAdmin(order, userId);
        EnsureOrderPayable(order);

        if (request.SimulateSuccess)
        {
            order.PaymentStatus = PaymentStatus.Succeeded;
            order.OrderStatus = OrderStatus.Paid;
            foreach (var item in order.Items)
            {
                item.OrderStatus = OrderStatus.Paid;
            }
        }
        else
        {
            order.PaymentStatus = PaymentStatus.Failed;
        }

        await db.SaveChangesAsync(cancellationToken);

        return new PaymentDetailsResponse
        {
            PaymentId = order.Id,
            OrderId = order.Id,
            AmountUah = order.TotalPrice,
            Method = Domain.Enums.PaymentMethod.TestCard,
            Status = order.PaymentStatus,
            SandboxTransactionReference = $"test_confirm_{order.Id}_{Guid.NewGuid():N}"[..32],
            PaymentUrl = null,
            CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(order.CreatedAt, DateTimeKind.Utc)),
            ProcessedAt = DateTimeOffset.UtcNow
        };
    }

    public async Task<PaymentDetailsResponse> GetPaymentByOrderIdAsync(
        int orderId,
        CancellationToken cancellationToken = default)
    {
        var userId = ServiceHelpers.RequireAuthenticatedUserId(currentUser);

        var order = await db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken)
            ?? throw new NotFoundException($"Order with ID {orderId} was not found.");

        var isParticipant = order.UserId == userId || order.Items.Any(i => i.SellerId == userId) || currentUser.IsAdmin;
        if (!isParticipant)
        {
            throw new ForbiddenException("You do not have permission to view payment details for this order.");
        }

        return new PaymentDetailsResponse
        {
            PaymentId = order.Id,
            OrderId = order.Id,
            AmountUah = order.TotalPrice,
            Method = Domain.Enums.PaymentMethod.TestCard,
            Status = order.PaymentStatus,
            SandboxTransactionReference = null,
            PaymentUrl = null,
            CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(order.CreatedAt, DateTimeKind.Utc)),
            ProcessedAt = order.PaymentStatus is PaymentStatus.Succeeded or PaymentStatus.Failed
                ? DateTimeOffset.UtcNow
                : null
        };
    }

    private void EnsureBuyerOrAdmin(Order order, int userId)
    {
        if (order.UserId != userId && !currentUser.IsAdmin)
        {
            throw new ForbiddenException("You can only pay for your own orders.", "ORDER_PAYMENT_FORBIDDEN");
        }
    }

    private static void EnsureOrderPayable(Order order)
    {
        if (order.PaymentStatus == PaymentStatus.Succeeded || order.OrderStatus == OrderStatus.Paid)
        {
            throw new BadRequestException("This order has already been paid.", "ORDER_ALREADY_PAID");
        }

        if (order.OrderStatus is OrderStatus.Cancelled or OrderStatus.Returned or OrderStatus.Completed)
        {
            throw new BadRequestException(
                $"Cannot pay for an order in status '{order.OrderStatus}'.",
                "ORDER_NOT_PAYABLE");
        }
    }

    private static void EnsureNotRealCardNumber(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return;
        }

        var normalized = token.Replace(" ", string.Empty).Replace("-", string.Empty);
        if (normalized.Length is >= 13 and <= 19 && normalized.All(char.IsDigit))
        {
            throw new BadRequestException(
                "Real bank card numbers are strictly forbidden. Use a fake test token (e.g. 'tok_test_success').",
                "REAL_CARD_DATA_FORBIDDEN");
        }
    }
}
