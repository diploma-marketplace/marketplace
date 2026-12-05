namespace FutureShopBackend.Domain.Entities
{
    /// <summary>
    /// Immutable audit log entry recording administrative and moderation actions.
    /// </summary>
    public class AuditLog
    {
        public int Id { get; set; }
        public int ActorUserId { get; set; }
        public ApplicationUser? ActorUser { get; set; }
        public string ActorEmail { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string TargetEntityType { get; set; } = string.Empty;
        public string TargetEntityId { get; set; } = string.Empty;
        public string? Details { get; set; }
        public DateTime OccurredAt { get; set; }
    }
}
