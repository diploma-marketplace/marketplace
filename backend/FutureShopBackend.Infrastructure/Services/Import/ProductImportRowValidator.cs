using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Enums;
using System.Globalization;

namespace FutureShopBackend.Infrastructure.Services.Import;

/// <summary>
/// Validates raw <see cref="ParsedImportRow"/> records against catalog product constraints
/// (matching <c>UpsertProductRequest</c> rules plus required SKU for upsert).
/// </summary>
public sealed class ProductImportRowValidator : IProductImportRowValidator
{
    private const int MaxSkuLength = 100;
    private const int MinTitleLength = 3;
    private const int MaxTitleLength = 200;
    private const int MinDescriptionLength = 10;
    private const int MaxDescriptionLength = 10000;
    private const decimal MinPriceUah = 0.01m;
    private const decimal MaxPriceUah = 100_000_000m;
    private const int MinStockQuantity = 0;
    private const int MaxStockQuantity = 1_000_000;
    private const int MinImageCount = 1;
    private const int MaxImageCount = 10;
    private const int MaxTagCount = 20;

    private static readonly char[] ListSeparators = [',', ';'];

    public ImportRowValidationResult Validate(ParsedImportRow row)
    {
        ArgumentNullException.ThrowIfNull(row);

        var errors = new List<ImportRowError>();

        var sku = ValidateSku(row, errors);
        var title = ValidateTitle(row, errors);
        var description = ValidateDescription(row, errors);
        var categoryId = ValidateCategoryId(row, errors);
        var brandId = ValidateBrandId(row, errors);
        var priceUah = ValidatePriceUah(row, errors);
        var condition = ValidateCondition(row, errors);
        var stockQuantity = ValidateStockQuantity(row, errors);
        var imageUrls = ValidateImageUrls(row, errors);
        var tags = ValidateTags(row, errors);

        if (errors.Count > 0)
        {
            return new ImportRowValidationResult { Errors = errors };
        }

        return new ImportRowValidationResult
        {
            ValidatedRow = new ValidatedImportRow
            {
                RowNumber = row.RowNumber,
                Sku = sku!,
                Title = title!,
                Description = description!,
                CategoryId = categoryId!.Value,
                BrandId = brandId,
                PriceUah = priceUah!.Value,
                Condition = condition!.Value,
                StockQuantity = stockQuantity!.Value,
                ImageUrls = imageUrls,
                Tags = tags
            }
        };
    }

    private static string? ValidateSku(ParsedImportRow row, List<ImportRowError> errors)
    {
        var value = row.Sku?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            AddError(errors, row.RowNumber, nameof(row.Sku), "SKU is required.");
            return null;
        }

        if (value.Length > MaxSkuLength)
        {
            AddError(errors, row.RowNumber, nameof(row.Sku), $"SKU must not exceed {MaxSkuLength} characters.");
            return null;
        }

        return value;
    }

    private static string? ValidateTitle(ParsedImportRow row, List<ImportRowError> errors)
    {
        var value = row.Title?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            AddError(errors, row.RowNumber, nameof(row.Title), "Title is required.");
            return null;
        }

        if (value.Length < MinTitleLength || value.Length > MaxTitleLength)
        {
            AddError(errors, row.RowNumber, nameof(row.Title), $"Title length must be between {MinTitleLength} and {MaxTitleLength} characters.");
            return null;
        }

        return value;
    }

    private static string? ValidateDescription(ParsedImportRow row, List<ImportRowError> errors)
    {
        var value = row.Description?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            AddError(errors, row.RowNumber, nameof(row.Description), "Description is required.");
            return null;
        }

        if (value.Length < MinDescriptionLength || value.Length > MaxDescriptionLength)
        {
            AddError(errors, row.RowNumber, nameof(row.Description), $"Description length must be between {MinDescriptionLength} and {MaxDescriptionLength} characters.");
            return null;
        }

        return value;
    }

    private static int? ValidateCategoryId(ParsedImportRow row, List<ImportRowError> errors)
    {
        var raw = row.CategoryId?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            AddError(errors, row.RowNumber, nameof(row.CategoryId), "CategoryId is required.");
            return null;
        }

        if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) || id <= 0)
        {
            AddError(errors, row.RowNumber, nameof(row.CategoryId), "CategoryId must be a positive integer.");
            return null;
        }

        return id;
    }

    private static int? ValidateBrandId(ParsedImportRow row, List<ImportRowError> errors)
    {
        var raw = row.BrandId?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            return null;
        }

        if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) || id <= 0)
        {
            AddError(errors, row.RowNumber, nameof(row.BrandId), "BrandId must be a positive integer.");
            return null;
        }

        return id;
    }

    private static decimal? ValidatePriceUah(ParsedImportRow row, List<ImportRowError> errors)
    {
        var raw = row.PriceUah?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            AddError(errors, row.RowNumber, nameof(row.PriceUah), "PriceUah is required.");
            return null;
        }

        var normalized = raw.Replace(',', '.');
        if (!decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out var price) ||
            price < MinPriceUah || price > MaxPriceUah)
        {
            AddError(errors, row.RowNumber, nameof(row.PriceUah), $"PriceUah must be between {MinPriceUah} and {MaxPriceUah}.");
            return null;
        }

        return price;
    }

    private static ProductCondition? ValidateCondition(ParsedImportRow row, List<ImportRowError> errors)
    {
        var raw = row.Condition?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            return ProductCondition.New;
        }

        if (!Enum.TryParse<ProductCondition>(raw, ignoreCase: true, out var condition) || !Enum.IsDefined(condition))
        {
            AddError(errors, row.RowNumber, nameof(row.Condition), "Condition must be a valid product condition (e.g. New or Used).");
            return null;
        }

        return condition;
    }

    private static int? ValidateStockQuantity(ParsedImportRow row, List<ImportRowError> errors)
    {
        var raw = row.StockQuantity?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            return 1;
        }

        if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var quantity) ||
            quantity < MinStockQuantity || quantity > MaxStockQuantity)
        {
            AddError(errors, row.RowNumber, nameof(row.StockQuantity), $"StockQuantity must be between {MinStockQuantity} and {MaxStockQuantity}.");
            return null;
        }

        return quantity;
    }

    private static List<string> ValidateImageUrls(ParsedImportRow row, List<ImportRowError> errors)
    {
        var urls = SplitList(row.ImageUrls);
        if (urls.Count < MinImageCount)
        {
            AddError(errors, row.RowNumber, nameof(row.ImageUrls), "At least one image URL is required.");
            return [];
        }

        if (urls.Count > MaxImageCount)
        {
            AddError(errors, row.RowNumber, nameof(row.ImageUrls), $"At most {MaxImageCount} image URLs are allowed.");
            return [];
        }

        var invalidUrls = urls.Where(u => !IsValidHttpUrl(u)).ToList();
        if (invalidUrls.Count > 0)
        {
            AddError(errors, row.RowNumber, nameof(row.ImageUrls), $"Invalid image URL(s): {string.Join(", ", invalidUrls)}.");
            return [];
        }

        return urls;
    }

    private static List<string> ValidateTags(ParsedImportRow row, List<ImportRowError> errors)
    {
        var tags = SplitList(row.Tags)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (tags.Count > MaxTagCount)
        {
            AddError(errors, row.RowNumber, nameof(row.Tags), $"At most {MaxTagCount} tags are allowed.");
            return [];
        }

        return tags;
    }

    private static List<string> SplitList(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        return raw
            .Split(ListSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(s => s.Length > 0)
            .ToList();
    }

    private static bool IsValidHttpUrl(string value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    private static void AddError(List<ImportRowError> errors, int rowNumber, string field, string message)
    {
        errors.Add(new ImportRowError
        {
            RowNumber = rowNumber,
            Field = field,
            Message = message
        });
    }
}
