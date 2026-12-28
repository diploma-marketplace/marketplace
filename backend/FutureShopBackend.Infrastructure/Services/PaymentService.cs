using FutureShopBackend.Application.DTO.Commerce;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Application.Validation;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FutureShopBackend.Infrastructure.Services;

/// <summary>
/// Implements sandbox/test payment simulation for orders, transitioning paid orders to Paid
/// and persisting transaction history while strictly prohibiting real bank card data.
/// </summary>
public sealed class PaymentService(
    AppDbContext db,
    ICurrentUserService currentUser) : IPaymentService
{
    public async Task<PaymentDetailsResponse> InitiateTestPaymentAsync(
        InitiateTestPaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = await RequireBuyerUserIdAsync(cancellationToken);

        var order = await db.Orders
            .Include(o => o.PaymentTransactions)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new NotFoundException($"Order with ID {request.OrderId} was not found.");

        if (order.UserId != userId)
        {
            throw new ForbiddenException("You can only initiate payment for your own orders.");
        }

        EnsureOrderIsPayable(order);

        if (order.PaymentMethod != PaymentMethod.TestCard)
        {
            throw new BadRequestException(
                $"Online sandbox checkout is not supported for payment method '{order.PaymentMethod}'.",
                "PAYMENT_METHOD_NOT_SUPPORTED");
        }

        var nowUtc = DateTime.UtcNow;

        // Close any previous pending sandbox attempts on this order so transaction history stays accurate.
        foreach (var staleAttempt in order.PaymentTransactions.Where(t => t.Status == PaymentStatus.Pending))
        {
            staleAttempt.Status = PaymentStatus.Failed;
            staleAttempt.FailureReason = "Superseded by a new sandbox payment session.";
            staleAttempt.ProcessedAt = nowUtc;
        }

        var transaction = new PaymentTransaction
        {
            OrderId = order.Id,
            UserId = userId,
            Amount = order.TotalPrice,
            PaymentMethod = PaymentMethod.TestCard,
            Status = PaymentStatus.Pending,
            IsSandbox = true,
            SandboxTransactionReference = GenerateSandboxReference(order.Id),
            CreatedAt = nowUtc
        };

        order.PaymentStatus = PaymentStatus.Pending;
        db.PaymentTransactions.Add(transaction);
        await db.SaveChangesAsync(cancellationToken);

        return MapToResponse(transaction, order.OrderStatus);
    }

    public async Task<PaymentDetailsResponse> ConfirmTestPaymentAsync(
        int paymentId,
        ConfirmTestPaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = await RequireBuyerUserIdAsync(cancellationToken);

        // Defense-in-depth validation against real card data even when invoked outside HTTP filters.
        var normalizedToken = SandboxPaymentGuard.ValidateAndNormalizeSandboxToken(request.SandboxToken);

        var transaction = await db.PaymentTransactions
            .Include(p => p.Order)
                .ThenInclude(o => o.Items)
            .FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken)
            ?? throw new NotFoundException($"Payment transaction with ID {paymentId} was not found.");

        if (transaction.UserId != userId || transaction.Order.UserId != userId)
        {
            throw new ForbiddenException("You can only confirm payment for your own orders.");
        }

        if (transaction.Status != PaymentStatus.Pending)
        {
            throw new BadRequestException(
                $"Payment transaction #{paymentId} has already been finalized with status '{transaction.Status}'.",
                "PAYMENT_ALREADY_PROCESSED");
        }

        EnsureOrderIsPayable(transaction.Order);

        var nowUtc = DateTime.UtcNow;
        transaction.IsSandbox = true;
        transaction.SandboxToken = normalizedToken;
        transaction.ProcessedAt = nowUtc;

        if (request.SimulateSuccess)
        {
            transaction.Status = PaymentStatus.Succeeded;
            transaction.FailureReason = null;

            transaction.Order.PaymentStatus = PaymentStatus.Succeeded;
            transaction.Order.OrderStatus = OrderStatus.Paid;
            foreach (var item in transaction.Order.Items)
            {
                item.OrderStatus = OrderStatus.Paid;
            }
        }
        else
        {
            transaction.Status = PaymentStatus.Failed;
            transaction.FailureReason = "Simulated sandbox payment failure.";

            // Keep OrderStatus at Created so the buyer can retry checkout with a new sandbox attempt.
            transaction.Order.PaymentStatus = PaymentStatus.Failed;
        }

        await db.SaveChangesAsync(cancellationToken);
        return MapToResponse(transaction, transaction.Order.OrderStatus);
    }

    public async Task<PaymentDetailsResponse> GetPaymentByOrderIdAsync(
        int orderId,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();

        var order = await db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.PaymentTransactions)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken)
            ?? throw new NotFoundException($"Order with ID {orderId} was not found.");

        EnsureCanViewOrderPayment(order, userId);

        var latestTransaction = order.PaymentTransactions
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .FirstOrDefault()
            ?? throw new NotFoundException($"No payment transaction was found for order with ID {orderId}.");

        return MapToResponse(latestTransaction, order.OrderStatus);
    }

    public async Task<OrderPaymentHistoryResponse> GetPaymentHistoryByOrderIdAsync(
        int orderId,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();

        var order = await db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.PaymentTransactions)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken)
            ?? throw new NotFoundException($"Order with ID {orderId} was not found.");

        EnsureCanViewOrderPayment(order, userId);

        var orderedTransactions = order.PaymentTransactions
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Select(t => MapToResponse(t, order.OrderStatus))
            .ToList();

        return new OrderPaymentHistoryResponse
        {
            OrderId = order.Id,
            OrderNumber = $"ORD-{order.Id:D6}",
            OrderStatus = order.OrderStatus,
            PaymentStatus = order.PaymentStatus,
            LatestPayment = orderedTransactions.FirstOrDefault(),
            Transactions = orderedTransactions
        };
    }

    public async Task<PagedResponse<PaymentDetailsResponse>> GetMyPaymentsAsync(
        PaginationQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = await RequireBuyerUserIdAsync(cancellationToken);

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var paymentsQuery = db.PaymentTransactions
            .AsNoTracking()
            .Include(p => p.Order)
            .Where(p => p.UserId == userId);

        var totalCount = await paymentsQuery.CountAsync(cancellationToken);
        var rows = await paymentsQuery
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResponse<PaymentDetailsResponse>
        {
            Items = rows.Select(t => MapToResponse(t, t.Order.OrderStatus)).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    // ─────────────────────── Helpers ───────────────────────

    private int RequireAuthenticatedUserId()
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is null)
        {
            throw new UnauthorizedException();
        }

        return currentUser.UserId.Value;
    }

    private async Task<int> RequireBuyerUserIdAsync(CancellationToken cancellationToken)
    {
        var userId = RequireAuthenticatedUserId();
        var user = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new UnauthorizedException();

        ServiceHelpers.EnsureEmailConfirmed(user);

        // Only individual users and FOP accounts (RoleId 3) can act as buyers and pay for orders.
        if (user.RoleId != 3)
        {
            throw new ForbiddenException(
                "Only individual users and FOP accounts can perform order payments.",
                "BUYER_ROLE_REQUIRED");
        }

        return userId;
    }

    private void EnsureCanViewOrderPayment(Order order, int userId)
    {
        var isParticipant = order.UserId == userId
            || order.Items.Any(i => i.SellerId == userId)
            || currentUser.IsAdmin;

        if (!isParticipant)
        {
            throw new ForbiddenException("You do not have permission to view payment details for this order.");
        }
    }

    private static void EnsureOrderIsPayable(Order order)
    {
        if (order.OrderStatus == OrderStatus.Paid || order.PaymentStatus == PaymentStatus.Succeeded)
        {
            throw new BadRequestException(
                $"Order #{order.Id} has already been paid.",
                "ORDER_ALREADY_PAID");
        }

        if (order.OrderStatus != OrderStatus.Created)
        {
            throw new BadRequestException(
                $"Order #{order.Id} cannot be paid in status '{order.OrderStatus}'.",
                "ORDER_NOT_PAYABLE");
        }
    }

    private static string GenerateSandboxReference(int orderId)
        => $"SBX-{orderId}-{Guid.NewGuid().ToString("N")[..12].ToUpperInvariant()}";

    private static PaymentDetailsResponse MapToResponse(PaymentTransaction transaction, OrderStatus orderStatus) => new()
    {
        PaymentId = transaction.Id,
        OrderId = transaction.OrderId,
        AmountUah = transaction.Amount,
        Method = transaction.PaymentMethod,
        Status = transaction.Status,
        OrderStatus = orderStatus,
        IsSandbox = transaction.IsSandbox,
        SandboxTransactionReference = transaction.SandboxTransactionReference,
        FailureReason = transaction.FailureReason,
        CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(transaction.CreatedAt, DateTimeKind.Utc)),
        ProcessedAt = transaction.ProcessedAt.HasValue
            ? new DateTimeOffset(DateTime.SpecifyKind(transaction.ProcessedAt.Value, DateTimeKind.Utc))
            : null
    };
}
