namespace FutureShopBackend.Infrastructure.Payments;

/// <summary>
/// Configuration options bound from the "Stripe" section in appsettings or user secrets.
/// </summary>
public sealed class StripeOptions
{
    public const string SectionName = "Stripe";

    /// <summary>Stripe secret API key (e.g. "sk_test_..." for sandbox or "sk_live_..." for production).</summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>Stripe webhook signing secret (e.g. "whsec_...").</summary>
    public string WebhookSecret { get; set; } = string.Empty;

    /// <summary>Default ISO 4217 lowercase currency code (default: "uah").</summary>
    public string Currency { get; set; } = "uah";

    /// <summary>Number of days until an open invoice becomes overdue.</summary>
    public int DaysUntilDue { get; set; } = 7;
}
