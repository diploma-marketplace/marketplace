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
