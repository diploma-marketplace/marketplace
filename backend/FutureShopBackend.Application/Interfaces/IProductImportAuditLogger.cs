using FutureShopBackend.Application.DTO.Catalog;

namespace FutureShopBackend.Application.Interfaces;

/// <summary>
/// Records bulk product import actions in the audit log.
/// </summary>
public interface IProductImportAuditLogger
{
    /// <summary>
    /// Writes an immutable audit log entry describing the outcome of a company catalog import.
    /// </summary>
    Task LogImportAsync(
        int actorUserId,
        string actorEmail,
        int companyId,
        string fileName,
        ProductImportReport report,
        CancellationToken cancellationToken = default);
}
