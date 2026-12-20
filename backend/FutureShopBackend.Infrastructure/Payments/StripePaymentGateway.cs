using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using Microsoft.Extensions.Options;
using Stripe;

namespace FutureShopBackend.Infrastructure.Payments;

/// <summary>
/// Stripe SDK adapter implementing <see cref="IPaymentGateway"/>.
/// Follows the official Stripe invoicing workflow:
/// Create Customer → Create Draft Invoice → Add Invoice Items → Finalize Invoice → Verify via Get/Webhook.
/// </summary>
public sealed class StripePaymentGateway(IOptions<StripeOptions> options) : IPaymentGateway
{
    private readonly StripeOptions _options = options.Value;
    private readonly object _clientLock = new();
    private StripeClient? _stripeClient;

    public async Task<PaymentGatewayInvoice> CreateInvoiceAsync(
        CreatePaymentInvoiceCommand command,
        CancellationToken cancellationToken = default)
    {
        var stripeClient = CreateClient();
        var customerService = new CustomerService(stripeClient);
        var invoiceService = new InvoiceService(stripeClient);
        var invoiceItemService = new InvoiceItemService(stripeClient);

        var currency = string.IsNullOrWhiteSpace(command.Currency)
            ? _options.Currency
            : command.Currency.Trim().ToLowerInvariant();

        var daysUntilDue = command.DaysUntilDue > 0 ? command.DaysUntilDue : _options.DaysUntilDue;

        try
        {
            // 1. Reuse an existing Stripe customer by email when possible, otherwise create one
            var existingCustomers = await customerService.ListAsync(new CustomerListOptions
            {
                Email = command.CustomerEmail,
                Limit = 1
            }, cancellationToken: cancellationToken);

            var customer = existingCustomers.Data.FirstOrDefault()
                ?? await customerService.CreateAsync(new CustomerCreateOptions
                {
                    Email = command.CustomerEmail,
                    Name = command.CustomerName,
                    Metadata = new Dictionary<string, string>
                    {
                        ["user_id"] = command.UserId.ToString()
                    }
                }, cancellationToken: cancellationToken);

            // 2. Create a draft invoice linked to the order
            var metadata = new Dictionary<string, string>
            {
                ["order_id"] = command.OrderId.ToString()
            };
            if (!string.IsNullOrWhiteSpace(command.TokenReference))
            {
                metadata["token_reference"] = command.TokenReference.Trim();
            }

            var draftInvoice = await invoiceService.CreateAsync(new InvoiceCreateOptions
            {
                Customer = customer.Id,
                CollectionMethod = "send_invoice",
                DaysUntilDue = daysUntilDue,
                AutoAdvance = false,
                Currency = currency,
                Metadata = metadata
            }, cancellationToken: cancellationToken);

            // 3. Attach each order line item to the draft invoice (amounts in minor currency units)
            foreach (var item in command.Items)
            {
                await invoiceItemService.CreateAsync(new InvoiceItemCreateOptions
                {
                    Customer = customer.Id,
                    Invoice = draftInvoice.Id,
                    Currency = currency,
                    Quantity = item.Quantity,
                    UnitAmountDecimal = Math.Round(item.UnitPrice * 100m, 0, MidpointRounding.AwayFromZero),
                    Description = item.Description
                }, cancellationToken: cancellationToken);
            }

            // 4. Finalize the invoice so Stripe transitions it to "open" and generates HostedInvoiceUrl
            var finalizedInvoice = await invoiceService.FinalizeInvoiceAsync(
                draftInvoice.Id,
                cancellationToken: cancellationToken);

            return MapInvoice(finalizedInvoice);
        }
        catch (StripeException ex)
        {
            throw new BadRequestException(
                $"Stripe failed to create invoice: {ex.StripeError?.Message ?? ex.Message}",
                "STRIPE_INVOICE_CREATE_FAILED");
        }
    }

    public async Task<PaymentGatewayInvoice> GetInvoiceAsync(
        string invoiceId,
        CancellationToken cancellationToken = default)
    {
        var stripeClient = CreateClient();
        var invoiceService = new InvoiceService(stripeClient);

        try
        {
            var invoice = await invoiceService.GetAsync(invoiceId, cancellationToken: cancellationToken);
            return MapInvoice(invoice);
        }
        catch (StripeException ex)
        {
            throw new BadRequestException(
                $"Stripe failed to retrieve invoice '{invoiceId}': {ex.StripeError?.Message ?? ex.Message}",
                "STRIPE_INVOICE_FETCH_FAILED");
        }
    }

    public async Task<PaymentGatewayInvoice> VoidInvoiceAsync(
        string invoiceId,
        CancellationToken cancellationToken = default)
    {
        var stripeClient = CreateClient();
        var invoiceService = new InvoiceService(stripeClient);

        try
        {
            var voidedInvoice = await invoiceService.VoidInvoiceAsync(invoiceId, cancellationToken: cancellationToken);
            return MapInvoice(voidedInvoice);
        }
        catch (StripeException ex)
        {
            throw new BadRequestException(
                $"Stripe failed to void invoice '{invoiceId}': {ex.StripeError?.Message ?? ex.Message}",
                "STRIPE_INVOICE_VOID_FAILED");
        }
    }

    public PaymentGatewayWebhookEvent ParseWebhookEvent(string payload, string signatureHeader)
    {
        if (string.IsNullOrWhiteSpace(_options.WebhookSecret))
        {
            throw new BadRequestException(
                "Stripe webhook secret is not configured. Set 'Stripe:WebhookSecret' (e.g. whsec_...) in configuration or user secrets.",
                "STRIPE_WEBHOOK_NOT_CONFIGURED");
        }

        if (string.IsNullOrWhiteSpace(signatureHeader))
        {
            throw new BadRequestException(
                "Missing 'Stripe-Signature' header.",
                "STRIPE_SIGNATURE_MISSING");
        }

        try
        {
            var stripeEvent = EventUtility.ConstructEvent(
                payload,
                signatureHeader,
                _options.WebhookSecret);

            var invoice = stripeEvent.Data.Object is Invoice stripeInvoice
                ? MapInvoice(stripeInvoice)
                : null;

            return new PaymentGatewayWebhookEvent
            {
                EventId = stripeEvent.Id,
                EventType = stripeEvent.Type,
                Invoice = invoice
            };
        }
        catch (StripeException ex)
        {
            throw new BadRequestException(
                $"Invalid Stripe webhook signature or payload: {ex.Message}",
                "STRIPE_WEBHOOK_INVALID");
        }
    }

    private StripeClient CreateClient()
    {
        if (_stripeClient is not null)
        {
            return _stripeClient;
        }

        lock (_clientLock)
        {
            if (_stripeClient is not null)
            {
                return _stripeClient;
            }

            if (string.IsNullOrWhiteSpace(_options.SecretKey))
            {
                throw new BadRequestException(
                    "Stripe secret key is not configured. Set 'Stripe:SecretKey' (e.g. sk_test_... or sk_live_...) in configuration or user secrets.",
                    "STRIPE_NOT_CONFIGURED");
            }

            _stripeClient = new StripeClient(_options.SecretKey);
            return _stripeClient;
        }
    }

    private static PaymentGatewayInvoice MapInvoice(Invoice invoice)
    {
        int? orderId = null;
        if (invoice.Metadata is not null &&
            invoice.Metadata.TryGetValue("order_id", out var rawOrderId) &&
            int.TryParse(rawOrderId, out var parsedOrderId))
        {
            orderId = parsedOrderId;
        }

        return new PaymentGatewayInvoice
        {
            InvoiceId = invoice.Id,
            Status = invoice.Status ?? "unknown",
            HostedInvoiceUrl = invoice.HostedInvoiceUrl,
            Currency = invoice.Currency,
            AmountTotal = invoice.Total / 100m,
            OrderId = orderId
        };
    }
}
