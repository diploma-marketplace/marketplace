namespace FutureShopBackend.Application.Interfaces;

/// <summary>
/// Input command for creating a hosted invoice with an external payment provider (Stripe).
/// Never contains real bank card numbers (PAN/CVV).
/// </summary>
public sealed record CreatePaymentInvoiceCommand
{
    public required int UserId { get; init; }
    public required int OrderId { get; init; }
    public required string CustomerEmail { get; init; }
    public required string CustomerName { get; init; }
    public string Currency { get; init; } = "uah";
    public int DaysUntilDue { get; init; } = 7;
    public string? TokenReference { get; init; }
    public IReadOnlyList<PaymentInvoiceLineItem> Items { get; init; } = [];
}

/// <summary>
/// Individual line item added to a payment provider invoice.
/// </summary>
public sealed record PaymentInvoiceLineItem
{
    public required string Description { get; init; }
    public required int Quantity { get; init; }
    public required decimal UnitPrice { get; init; }
}

/// <summary>
/// Provider-agnostic snapshot of an external invoice returned by the payment gateway.
/// </summary>
public sealed record PaymentGatewayInvoice
{
    public required string InvoiceId { get; init; }
    public required string Status { get; init; }
    public string? HostedInvoiceUrl { get; init; }
    public string? Currency { get; init; }
    public decimal? AmountTotal { get; init; }
    public int? OrderId { get; init; }
}

/// <summary>
/// Verified webhook event parsed from the payment provider.
/// </summary>
public sealed record PaymentGatewayWebhookEvent
{
    public required string EventId { get; init; }
    public required string EventType { get; init; }
    public PaymentGatewayInvoice? Invoice { get; init; }
}

/// <summary>
/// Infrastructure port for Stripe invoicing and webhook verification.
/// Keeps all third-party payment SDK types isolated from Application and Domain layers.
/// </summary>
public interface IPaymentGateway
{
    Task<PaymentGatewayInvoice> CreateInvoiceAsync(
        CreatePaymentInvoiceCommand command,
        CancellationToken cancellationToken = default);

    Task<PaymentGatewayInvoice> GetInvoiceAsync(
        string invoiceId,
        CancellationToken cancellationToken = default);

    Task<PaymentGatewayInvoice> VoidInvoiceAsync(
        string invoiceId,
        CancellationToken cancellationToken = default);

    PaymentGatewayWebhookEvent ParseWebhookEvent(string payload, string signatureHeader);
}
