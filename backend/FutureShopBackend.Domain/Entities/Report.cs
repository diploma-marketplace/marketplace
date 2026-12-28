using FutureShopBackend.Domain.Enums;

namespace FutureShopBackend.Domain.Entities
{
    /// <summary>
    /// Represents a user-submitted complaint or moderation report targeting a product, review, or user.
    /// </summary>
    public class Report
    {
        public int Id { get; set; }

        public int UserId { get; set; } // Author of the report
        public ApplicationUser User { get; set; } = null!;

        public ReportTargetType TargetType { get; set; }
        public int TargetId { get; set; }

        public string Reason { get; set; } = string.Empty;
        public string? Comment { get; set; }

        /// <summary>
        /// Optional list of uploaded or external screenshot URLs attached as evidence.
        /// </summary>
        public List<string> ScreenshotUrls { get; set; } = new();

        public ReportStatus Status { get; set; } = ReportStatus.Pending;
        public DateTime CreatedAt { get; set; }
    }
}
