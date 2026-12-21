using FutureShopBackend.Domain.Enums;

namespace FutureShopBackend.Domain.Entities
{
    /// <summary>
    /// Represents a sandbox/test payment transaction attempt associated with an order.
    /// Intentionally contains zero bank card fields (no PAN, CVV, expiry, or cardholder data).
    /// </summary>
    public class PaymentTransaction
    {
        public int Id { get; set; }

        public int OrderId { get; set; }
        public Order Order { get; set; } = null!;

        public int UserId { get; set; }
        public ApplicationUser User { get; set; } = null!;

        public decimal Amount { get; set; }
        public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.TestCard;
        public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

        /// <summary>
        /// Always true for simulated payments; enforced at the database level via a check constraint.
        /// </summary>
        public bool IsSandbox { get; set; } = true;

        /// <summary>
        /// Server-generated opaque sandbox reference (e.g. "SBX-42-A1B2C3D4E5F6").
        /// </summary>
        public string SandboxTransactionReference { get; set; } = string.Empty;

        /// <summary>
        /// Optional validated sandbox token matching the strict "sbx_..." prefix format.
        /// </summary>
        public string? SandboxToken { get; set; }

        /// <summary>
        /// Optional reason recorded when a simulated payment fails or is superseded.
        /// </summary>
        public string? FailureReason { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? ProcessedAt { get; set; }
    }
}
