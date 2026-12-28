using FutureShopBackend.Application.DTO.Catalog;

namespace FutureShopBackend.Application.Interfaces;

/// <summary>
/// Contract for validating raw <see cref="ParsedImportRow"/> items extracted from bulk product import feeds.
/// </summary>
public interface IProductImportRowValidator
{
    ImportRowValidationResult Validate(ParsedImportRow row);
}
