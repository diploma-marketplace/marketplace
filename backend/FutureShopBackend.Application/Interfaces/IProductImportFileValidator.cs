using FutureShopBackend.Application.DTO.Catalog;

namespace FutureShopBackend.Application.Interfaces;

/// <summary>
/// Validates uploaded product import files against allowed types and size limits.
/// </summary>
public interface IProductImportFileValidator
{
    ImportFileValidationResult Validate(string? fileName, long fileSizeBytes, string? contentType = null);
}
