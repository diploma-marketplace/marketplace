using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.Interfaces;

namespace FutureShopBackend.Infrastructure.Services.Import;

/// <summary>
/// Aggregates per-row upsert results and errors into a <see cref="ProductImportReport"/>.
/// </summary>
public sealed class ProductImportReportBuilder : IProductImportReportBuilder
{
    public ProductImportReport Build(
        int totalRows,
        IReadOnlyList<ImportUpsertItemResult> upsertResults,
        IReadOnlyList<ImportRowError> errors,
        string? limitError = null)
    {
        ArgumentNullException.ThrowIfNull(upsertResults);
        ArgumentNullException.ThrowIfNull(errors);

        var createdCount = upsertResults.Count(r => r.Outcome == ImportUpsertOutcome.Created);
        var updatedCount = upsertResults.Count(r => r.Outcome == ImportUpsertOutcome.Updated);
        var skippedCount = upsertResults.Count(r => r.Outcome == ImportUpsertOutcome.Skipped);

        var orderedErrors = errors
            .OrderBy(e => e.RowNumber)
            .ThenBy(e => e.Field, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new ProductImportReport
        {
            TotalRows = Math.Max(0, totalRows),
            CreatedCount = createdCount,
            UpdatedCount = updatedCount,
            SkippedCount = skippedCount,
            ErrorCount = orderedErrors.Length,
            LimitError = limitError,
            Items = upsertResults.ToArray(),
            Errors = orderedErrors,
            GeneratedAtUtc = DateTimeOffset.UtcNow
        };
    }
}
