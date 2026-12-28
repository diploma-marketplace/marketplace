using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.Interfaces;

namespace FutureShopBackend.Infrastructure.Services.Import;

/// <summary>
/// Validates uploaded product import files for allowed extensions (.csv, .xlsx, .xml),
/// optional MIME content types, and maximum file size.
/// </summary>
public sealed class ProductImportFileValidator : IProductImportFileValidator
{
    public const long DefaultMaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".csv",
        ".xlsx",
        ".xml"
    };

    private static readonly Dictionary<string, HashSet<string>> AllowedContentTypesByExtension =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".csv"] = new(StringComparer.OrdinalIgnoreCase)
            {
                "text/csv",
                "text/plain",
                "application/csv",
                "application/vnd.ms-excel",
                "application/octet-stream"
            },
            [".xlsx"] = new(StringComparer.OrdinalIgnoreCase)
            {
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "application/octet-stream"
            },
            [".xml"] = new(StringComparer.OrdinalIgnoreCase)
            {
                "application/xml",
                "text/xml",
                "application/octet-stream"
            }
        };

    private readonly long _maxFileSizeBytes;

    public ProductImportFileValidator(long maxFileSizeBytes = DefaultMaxFileSizeBytes)
    {
        if (maxFileSizeBytes <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxFileSizeBytes), "Max file size must be positive.");

        _maxFileSizeBytes = maxFileSizeBytes;
    }

    public ImportFileValidationResult Validate(string? fileName, long fileSizeBytes, string? contentType = null)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return Fail(null, fileSizeBytes, "File name is required.");
        }

        var extension = Path.GetExtension(fileName.Trim()).ToLowerInvariant();
        if (string.IsNullOrEmpty(extension) || !AllowedExtensions.Contains(extension))
        {
            return Fail(
                string.IsNullOrEmpty(extension) ? null : extension,
                fileSizeBytes,
                "Unsupported file type. Allowed formats: .csv, .xlsx, .xml.");
        }

        if (fileSizeBytes <= 0)
        {
            return Fail(extension, fileSizeBytes, "File is empty.");
        }

        if (fileSizeBytes > _maxFileSizeBytes)
        {
            var maxMb = _maxFileSizeBytes / (1024d * 1024d);
            return Fail(extension, fileSizeBytes, $"File size exceeds the maximum allowed limit of {maxMb:0.##} MB.");
        }

        if (!string.IsNullOrWhiteSpace(contentType))
        {
            var normalizedContentType = contentType.Split(';', 2)[0].Trim();
            if (AllowedContentTypesByExtension.TryGetValue(extension, out var allowedTypes)
                && !allowedTypes.Contains(normalizedContentType))
            {
                return Fail(
                    extension,
                    fileSizeBytes,
                    $"Content type '{normalizedContentType}' is not allowed for '{extension}' files.");
            }
        }

        return new ImportFileValidationResult
        {
            Extension = extension,
            FileSizeBytes = fileSizeBytes
        };
    }

    private static ImportFileValidationResult Fail(string? extension, long fileSizeBytes, string message) =>
        new()
        {
            Extension = extension,
            FileSizeBytes = fileSizeBytes,
            ErrorMessage = message
        };
}
