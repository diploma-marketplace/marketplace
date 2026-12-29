using FutureShopBackend.Domain.Enums;

namespace FutureShopBackend.Application.DTO.Catalog;

/// <summary>
/// Raw product row extracted from an import feed (CSV, XLSX, or XML) prior to row-level validation.
/// </summary>
public sealed record ParsedImportRow
{
    /// <summary>1-based row number in the source file (excluding the header row for tabular formats).</summary>
    public int RowNumber { get; init; }

    public string? Sku { get; init; }
    public string? Title { get; init; }
    public string? Description { get; init; }
    public string? CategoryId { get; init; }
    public string? BrandId { get; init; }
    public string? PriceUah { get; init; }
    public string? Condition { get; init; }
    public string? StockQuantity { get; init; }
    public string? ImageUrls { get; init; }
    public string? Tags { get; init; }
}

/// <summary>
/// Strongly-typed, validated product row ready to be persisted (created or updated by SKU).
/// </summary>
public sealed record ValidatedImportRow
{
    public int RowNumber { get; init; }
    public required string Sku { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public int CategoryId { get; init; }
    public int? BrandId { get; init; }
    public decimal PriceUah { get; init; }
    public ProductCondition Condition { get; init; }
    public int StockQuantity { get; init; }
    public required IReadOnlyList<string> ImageUrls { get; init; }
    public IReadOnlyList<string> Tags { get; init; } = [];
}

/// <summary>
/// Describes a single validation failure for a specific row and field in an import feed.
/// </summary>
public sealed record ImportRowError
{
    public int RowNumber { get; init; }
    public required string Field { get; init; }
    public required string Message { get; init; }

    public override string ToString() => $"Row {RowNumber} [{Field}]: {Message}";
}

/// <summary>
/// Result of validating a single <see cref="ParsedImportRow"/>.
/// </summary>
public sealed record ImportRowValidationResult
{
    public bool IsValid => Errors.Count == 0 && ValidatedRow is not null;
    public ValidatedImportRow? ValidatedRow { get; init; }
    public IReadOnlyList<ImportRowError> Errors { get; init; } = [];
}

/// <summary>
/// Outcome of upserting a single validated import row by SKU.
/// </summary>
public enum ImportUpsertOutcome
{
    Created,
    Updated,
    Skipped
}

/// <summary>
/// Result of creating, updating, or skipping a product from a validated import row.
/// </summary>
public sealed record ImportUpsertItemResult
{
    public int RowNumber { get; init; }
    public required string Sku { get; init; }
    public int ProductId { get; init; }
    public ImportUpsertOutcome Outcome { get; init; }
}

/// <summary>
/// Result of checking whether a company seller has enough active listing quota for new imported products.
/// </summary>
public sealed record CompanyListingLimitCheckResult
{
    public bool IsAllowed { get; init; }
    public int ActiveCount { get; init; }
    public int NewProductsCount { get; init; }
    public int MaxLimit { get; init; }
    public int RemainingSlots { get; init; }
    public string? ErrorMessage { get; init; }
}

/// <summary>
/// Summary report for a bulk product import operation (created, updated, skipped, and error entries).
/// </summary>
public sealed record ProductImportReport
{
    public int TotalRows { get; init; }
    public int CreatedCount { get; init; }
    public int UpdatedCount { get; init; }
    public int SkippedCount { get; init; }
    public int ErrorCount { get; init; }
    public bool HasErrors => ErrorCount > 0 || !string.IsNullOrWhiteSpace(LimitError);
    public string? LimitError { get; init; }
    public IReadOnlyList<ImportUpsertItemResult> Items { get; init; } = [];
    public IReadOnlyList<ImportRowError> Errors { get; init; } = [];
    public DateTimeOffset GeneratedAtUtc { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Result of validating an uploaded import file's extension, MIME type, and size constraints.
/// </summary>
public sealed record ImportFileValidationResult
{
    public bool IsValid => ErrorMessage is null;
    public string? Extension { get; init; }
    public long FileSizeBytes { get; init; }
    public string? ErrorMessage { get; init; }
}
