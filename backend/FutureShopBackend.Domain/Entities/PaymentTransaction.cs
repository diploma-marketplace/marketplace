using FutureShopBackend.Domain.Enums;

namespace FutureShopBackend.Domain.Entities
{
    /// <summary>
    /// Stores the history of payment attempts and Stripe invoices for an order.
    /// Never stores real bank card numbers (PAN/CVV).
    /// </summary>
    public class PaymentTransaction
    {
        public int Id { get; set; }

        public int OrderId { get; set; }
        public Order Order { get; set; } = null!;

        public decimal Amount { get; set; }
        public PaymentMethod Method { get; set; }
        public PaymentStatus Status { get; set; }

        /// <summary>External provider transaction/invoice identifier (e.g. Stripe invoice ID "in_...").</summary>
        public string? ProviderReference { get; set; }

        /// <summary>Hosted payment URL returned by Stripe for completing payment.</summary>
        public string? PaymentUrl { get; set; }

        /// <summary>Non-sensitive reference token (e.g. fake/sandbox token). Never a real card number.</summary>
        public string? TokenReference { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? ProcessedAt { get; set; }
    }
}
