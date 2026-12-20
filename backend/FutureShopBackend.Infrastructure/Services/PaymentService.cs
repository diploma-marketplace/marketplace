using FutureShopBackend.Application.DTO.Commerce;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FutureShopBackend.Infrastructure.Services;

/// <summary>
/// Application orchestration service for order payments.
/// Delegates all Stripe API calls to <see cref="IPaymentGateway"/> and persists transaction history in the database.
/// Never accepts or stores real bank card numbers.
/// </summary>
public sealed class PaymentService(
    AppDbContext db,
    ICurrentUserService currentUser,
    IPaymentGateway paymentGateway) : IPaymentService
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

        if (order.Items.Count == 0)
        {
            throw new BadRequestException("Cannot create a Stripe invoice for an order with no items.", "ORDER_EMPTY");
        }

        // Reuse an existing open pending Stripe invoice for this order if one already exists
        var existingPending = await db.PaymentTransactions
            .Where(t => t.OrderId == order.Id && t.Status == PaymentStatus.Pending && t.ProviderReference != null)
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (existingPending is not null && IsStripeInvoiceId(existingPending.ProviderReference))
        {
            var existingInvoice = await paymentGateway.GetInvoiceAsync(
                existingPending.ProviderReference!,
                cancellationToken);

            ApplyInvoiceState(order, existingPending, existingInvoice);
            await db.SaveChangesAsync(cancellationToken);

            if (existingPending.Status == PaymentStatus.Pending)
            {
                return MapToResponse(existingPending);
            }

            if (existingPending.Status == PaymentStatus.Succeeded)
            {
                throw new BadRequestException("This order has already been paid.", "ORDER_ALREADY_PAID");
            }
        }

        var invoice = await paymentGateway.CreateInvoiceAsync(new CreatePaymentInvoiceCommand
        {
            UserId = order.UserId,
            OrderId = order.Id,
            CustomerEmail = order.User.Email ?? string.Empty,
            CustomerName = order.User.FullName,
            TokenReference = request.FakeToken.Trim(),
            Items = order.Items.Select(i => new PaymentInvoiceLineItem
            {
                Description = i.Product.Title,
                Quantity = i.Quantity,
                UnitPrice = i.PriceAtPurchase
            }).ToList()
        }, cancellationToken);

        order.PaymentStatus = PaymentStatus.Pending;

        var transaction = new PaymentTransaction
        {
            OrderId = order.Id,
            Amount = order.TotalPrice,
            Method = Domain.Enums.PaymentMethod.TestCard,
            Status = PaymentStatus.Pending,
            ProviderReference = invoice.InvoiceId,
            PaymentUrl = invoice.HostedInvoiceUrl,
            TokenReference = request.FakeToken.Trim(),
            CreatedAt = DateTime.UtcNow,
            ProcessedAt = null
        };

        db.PaymentTransactions.Add(transaction);
        await db.SaveChangesAsync(cancellationToken);

        return MapToResponse(transaction);
    }

    public Task<PaymentDetailsResponse> InitiateTestPaymentAsync(
        InitiateTestPaymentRequest request,
        CancellationToken cancellationToken = default) =>
        ProcessTestCheckoutAsync(
            new TestCheckoutRequest
            {
                OrderId = request.OrderId,
                FakeToken = "stripe_invoice",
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

        var transaction = await db.PaymentTransactions
            .FirstOrDefaultAsync(t => t.Id == paymentId, cancellationToken)
            ?? throw new NotFoundException($"Payment transaction with ID {paymentId} was not found.");

        var order = await db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == transaction.OrderId, cancellationToken)
            ?? throw new NotFoundException($"Order with ID {transaction.OrderId} was not found.");

        EnsureBuyerOrAdmin(order, userId);

        if (!IsStripeInvoiceId(transaction.ProviderReference))
        {
            throw new BadRequestException(
                "Payment transaction does not have a valid Stripe invoice reference.",
                "STRIPE_INVOICE_MISSING");
        }

        if (!string.IsNullOrWhiteSpace(request.SandboxToken))
        {
            transaction.TokenReference = request.SandboxToken.Trim();
        }

        var invoice = await paymentGateway.GetInvoiceAsync(transaction.ProviderReference!, cancellationToken);
        ApplyInvoiceState(order, transaction, invoice);
        await db.SaveChangesAsync(cancellationToken);

        if (transaction.Status == PaymentStatus.Pending)
        {
            throw new BadRequestException(
                $"Stripe invoice '{invoice.InvoiceId}' has not been paid yet (current status: '{invoice.Status}').",
                "STRIPE_INVOICE_NOT_PAID");
        }

        return MapToResponse(transaction);
    }

    public async Task<PaymentDetailsResponse> CancelPaymentAsync(
        int paymentId,
        CancellationToken cancellationToken = default)
    {
        var userId = ServiceHelpers.RequireAuthenticatedUserId(currentUser);

        var transaction = await db.PaymentTransactions
            .FirstOrDefaultAsync(t => t.Id == paymentId, cancellationToken)
            ?? throw new NotFoundException($"Payment transaction with ID {paymentId} was not found.");

        var order = await db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == transaction.OrderId, cancellationToken)
            ?? throw new NotFoundException($"Order with ID {transaction.OrderId} was not found.");

        EnsureBuyerOrAdmin(order, userId);

        if (transaction.Status == PaymentStatus.Succeeded || order.PaymentStatus == PaymentStatus.Succeeded)
        {
            throw new BadRequestException("Cannot cancel a payment that has already been paid.", "PAYMENT_ALREADY_PAID");
        }

        if (IsStripeInvoiceId(transaction.ProviderReference) && transaction.Status == PaymentStatus.Pending)
        {
            var voidedInvoice = await paymentGateway.VoidInvoiceAsync(transaction.ProviderReference!, cancellationToken);
            ApplyInvoiceState(order, transaction, voidedInvoice);
        }
        else
        {
            transaction.Status = PaymentStatus.Failed;
            transaction.ProcessedAt ??= DateTime.UtcNow;
            order.PaymentStatus = PaymentStatus.Failed;
        }

        await db.SaveChangesAsync(cancellationToken);
        return MapToResponse(transaction);
    }

    public async Task<PaymentDetailsResponse> GetPaymentByOrderIdAsync(
        int orderId,
        CancellationToken cancellationToken = default)
    {
        var userId = ServiceHelpers.RequireAuthenticatedUserId(currentUser);

        var order = await db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken)
            ?? throw new NotFoundException($"Order with ID {orderId} was not found.");

        var isParticipant = order.UserId == userId || order.Items.Any(i => i.SellerId == userId) || currentUser.IsAdmin;
        if (!isParticipant)
        {
            throw new ForbiddenException("You do not have permission to view payment details for this order.");
        }

        var latestTransaction = await db.PaymentTransactions
            .Where(t => t.OrderId == orderId)
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"No payment transaction was found for order {orderId}.");

        if (latestTransaction.Status == PaymentStatus.Pending && IsStripeInvoiceId(latestTransaction.ProviderReference))
        {
            var invoice = await paymentGateway.GetInvoiceAsync(latestTransaction.ProviderReference!, cancellationToken);
            ApplyInvoiceState(order, latestTransaction, invoice);
            await db.SaveChangesAsync(cancellationToken);
        }

        return MapToResponse(latestTransaction);
    }

    public async Task HandleWebhookAsync(
        string payload,
        string signatureHeader,
        CancellationToken cancellationToken = default)
    {
        var webhookEvent = paymentGateway.ParseWebhookEvent(payload, signatureHeader);
        if (webhookEvent.Invoice is null)
        {
            return;
        }

        var invoice = webhookEvent.Invoice;
        var transaction = await db.PaymentTransactions
            .FirstOrDefaultAsync(t => t.ProviderReference == invoice.InvoiceId, cancellationToken);

        if (transaction is null)
        {
            return;
        }

        var order = await db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == transaction.OrderId, cancellationToken);

        if (order is null)
        {
            return;
        }

        switch (webhookEvent.EventType)
        {
            case "invoice.paid":
                MarkOrderAndTransactionPaid(order, transaction, invoice);
                break;

            case "invoice.payment_failed":
            case "invoice.voided":
            case "invoice.marked_uncollectible":
                MarkOrderAndTransactionFailed(order, transaction, invoice);
                break;

            default:
                ApplyInvoiceState(order, transaction, invoice);
                break;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static void ApplyInvoiceState(Order order, PaymentTransaction transaction, PaymentGatewayInvoice invoice)
    {
        if (!string.IsNullOrWhiteSpace(invoice.HostedInvoiceUrl))
        {
            transaction.PaymentUrl = invoice.HostedInvoiceUrl;
        }

        if (string.Equals(invoice.Status, "paid", StringComparison.OrdinalIgnoreCase))
        {
            MarkOrderAndTransactionPaid(order, transaction, invoice);
        }
        else if (invoice.Status is "void" or "uncollectible")
        {
            MarkOrderAndTransactionFailed(order, transaction, invoice);
        }
    }

    private static void MarkOrderAndTransactionPaid(Order order, PaymentTransaction transaction, PaymentGatewayInvoice invoice)
    {
        if (!string.IsNullOrWhiteSpace(invoice.HostedInvoiceUrl))
        {
            transaction.PaymentUrl = invoice.HostedInvoiceUrl;
        }

        order.PaymentStatus = PaymentStatus.Succeeded;
        order.OrderStatus = OrderStatus.Paid;
        foreach (var item in order.Items)
        {
            item.OrderStatus = OrderStatus.Paid;
        }

        transaction.Status = PaymentStatus.Succeeded;
        transaction.ProcessedAt ??= DateTime.UtcNow;
    }

    private static void MarkOrderAndTransactionFailed(Order order, PaymentTransaction transaction, PaymentGatewayInvoice invoice)
    {
        if (!string.IsNullOrWhiteSpace(invoice.HostedInvoiceUrl))
        {
            transaction.PaymentUrl = invoice.HostedInvoiceUrl;
        }

        if (order.PaymentStatus != PaymentStatus.Succeeded)
        {
            order.PaymentStatus = PaymentStatus.Failed;
        }

        if (transaction.Status != PaymentStatus.Succeeded)
        {
            transaction.Status = PaymentStatus.Failed;
            transaction.ProcessedAt ??= DateTime.UtcNow;
        }
    }

    private static bool IsStripeInvoiceId(string? reference) =>
        !string.IsNullOrWhiteSpace(reference) && reference.StartsWith("in_", StringComparison.Ordinal);

    private static PaymentDetailsResponse MapToResponse(PaymentTransaction transaction) =>
        new()
        {
            PaymentId = transaction.Id,
            OrderId = transaction.OrderId,
            AmountUah = transaction.Amount,
            Method = transaction.Method,
            Status = transaction.Status,
            SandboxTransactionReference = transaction.ProviderReference,
            PaymentUrl = transaction.PaymentUrl,
            CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(transaction.CreatedAt, DateTimeKind.Utc)),
            ProcessedAt = transaction.ProcessedAt.HasValue
                ? new DateTimeOffset(DateTime.SpecifyKind(transaction.ProcessedAt.Value, DateTimeKind.Utc))
                : null
        };

    private void EnsureBuyerOrAdmin(Order order, int userId)
    {
        if (order.UserId != userId && !currentUser.IsAdmin)
        {
            throw new ForbiddenException("You can only manage payments for your own orders.", "ORDER_PAYMENT_FORBIDDEN");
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
                "Real bank card numbers are strictly forbidden. Use a non-card token (e.g. 'tok_test_success').",
                "REAL_CARD_DATA_FORBIDDEN");
        }
    }
}
