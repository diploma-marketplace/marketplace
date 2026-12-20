namespace FutureShopBackend.Domain.Entities
{
    /// <summary>
    /// Represents a user notification (e.g., price drop, order status update, or system alert).
    /// </summary>
    public class Notification
    {
        public int Id { get; set; }

        public int UserId { get; set; }
        public ApplicationUser User { get; set; } = null!;

        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string Type { get; set; } = "System";

        public string? RelatedEntityType { get; set; }
        public int? RelatedEntityId { get; set; }

        /// <summary>
        /// Deterministic idempotency key per user (e.g. "price-drop:{productId}:{priceHistoryId}")
        /// preventing duplicate notifications for the same price change event.
        /// </summary>
        public string? EventKey { get; set; }

        public bool IsRead { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ReadAt { get; set; }
    }
}
