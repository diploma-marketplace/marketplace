using FutureShopBackend.Domain.Enums;

namespace FutureShopBackend.Domain.Entities
{
    /// <summary>
    /// Stores an individual seller verification application and its review history.
    /// </summary>
    public class SellerVerificationRequest
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public ApplicationUser User { get; set; } = null!;

        public SellerType SellerType { get; set; }
        public string LegalEntityName { get; set; } = string.Empty;
        public string TaxIdentificationCode { get; set; } = string.Empty;
        public string LegalAddress { get; set; } = string.Empty;
        public string BankIban { get; set; } = string.Empty;
        public VerificationStatus Status { get; set; } = VerificationStatus.Pending;

        public string? ReviewerComment { get; set; }
        public int? ReviewedByUserId { get; set; }
        public ApplicationUser? ReviewedByUser { get; set; }
        public DateTime SubmittedAt { get; set; } // Always stored in UTC
        public DateTime? ReviewedAt { get; set; } // Always stored in UTC
    }
}
