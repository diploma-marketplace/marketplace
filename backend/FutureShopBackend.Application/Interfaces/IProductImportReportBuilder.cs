using FutureShopBackend.Application.DTO.Catalog;

namespace FutureShopBackend.Application.Interfaces;

/// <summary>
/// Builds a summary <see cref="ProductImportReport"/> from upsert outcomes and validation/processing errors.
/// </summary>
public interface IProductImportReportBuilder
{
    ProductImportReport Build(
        int totalRows,
        IReadOnlyList<ImportUpsertItemResult> upsertResults,
        IReadOnlyList<ImportRowError> errors,
        string? limitError = null);
}
