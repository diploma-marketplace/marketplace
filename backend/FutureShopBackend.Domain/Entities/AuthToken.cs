using FutureShopBackend.Domain.Enums;

namespace FutureShopBackend.Domain.Entities
{
    /// <summary>
    /// Stores a single-use, time-limited verification or password-reset token as a SHA-256 hash only.
    /// Raw tokens are never persisted in the database.
    /// </summary>
    public class AuthToken
    {
        public int Id { get; set; }

        public int UserId { get; set; }
        public ApplicationUser User { get; set; } = null!;

        public AuthTokenPurpose Purpose { get; set; }

        /// <summary>
        /// Uppercase hexadecimal SHA-256 hash (64 chars) of the raw cryptographically random token.
        /// </summary>
        public string TokenHash { get; set; } = string.Empty;

        public AuthTokenStatus Status { get; set; } = AuthTokenStatus.Active;

        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public DateTime? ConsumedAt { get; set; }
        public DateTime? RevokedAt { get; set; }

        /// <summary>
        /// Optional client IP recorded for security auditing.
        /// </summary>
        public string? RequestedFromIp { get; set; }
    }
}
