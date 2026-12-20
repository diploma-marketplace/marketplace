namespace FutureShopBackend.Domain.Entities
{
    /// <summary>
    /// Represents a messaging dialog between a buyer and a seller about a specific product.
    /// </summary>
    public class Conversation
    {
        public int Id { get; set; }

        public int ProductId { get; set; }
        public Product Product { get; set; } = null!;

        public int BuyerId { get; set; }
        public ApplicationUser Buyer { get; set; } = null!;

        public int SellerId { get; set; }
        public ApplicationUser Seller { get; set; } = null!;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime LastMessageAt { get; set; } = DateTime.UtcNow;

        public ICollection<Message> Messages { get; set; } = new List<Message>();
    }

    /// <summary>
    /// Represents a single message within a product conversation.
    /// </summary>
    public class Message
    {
        public int Id { get; set; }

        public int ConversationId { get; set; }
        public Conversation Conversation { get; set; } = null!;

        public int SenderId { get; set; }
        public ApplicationUser Sender { get; set; } = null!;

        public string Content { get; set; } = string.Empty;
        public bool IsRead { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ReadAt { get; set; }
    }
}
