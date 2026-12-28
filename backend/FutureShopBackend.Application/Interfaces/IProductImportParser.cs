using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Domain.Enums;

namespace FutureShopBackend.Application.Interfaces;

/// <summary>
/// Contract for parsing bulk product import feeds into raw rows for validation and upsert.
/// </summary>
public interface IProductImportParser
{
    ImportFeedFormat Format { get; }

    Task<IReadOnlyList<ParsedImportRow>> ParseAsync(Stream stream, CancellationToken cancellationToken = default);
}
