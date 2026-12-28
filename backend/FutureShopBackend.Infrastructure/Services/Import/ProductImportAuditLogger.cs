using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Infrastructure.Persistence;
using System.Text.Json;

namespace FutureShopBackend.Infrastructure.Services.Import;

/// <summary>
/// Persists bulk product import actions into the <see cref="AuditLog"/> table.
/// </summary>
public sealed class ProductImportAuditLogger : IProductImportAuditLogger
{
    public const string ActionName = "PRODUCT_BULK_IMPORT";
    public const string TargetEntityTypeName = "CompanyCatalog";

    private readonly AppDbContext _dbContext;

    public ProductImportAuditLogger(AppDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task LogImportAsync(
        int actorUserId,
        string actorEmail,
        int companyId,
        string fileName,
        ProductImportReport report,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);

        var details = JsonSerializer.Serialize(new
        {
            fileName,
            report.TotalRows,
            report.CreatedCount,
            report.UpdatedCount,
            report.SkippedCount,
            report.ErrorCount,
            report.LimitError
        });

        var entry = new AuditLog
        {
            ActorUserId = actorUserId,
            ActorEmail = actorEmail ?? string.Empty,
            Action = ActionName,
            TargetEntityType = TargetEntityTypeName,
            TargetEntityId = companyId.ToString(),
            Details = details,
            OccurredAt = DateTime.UtcNow
        };

        _dbContext.AuditLogs.Add(entry);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
