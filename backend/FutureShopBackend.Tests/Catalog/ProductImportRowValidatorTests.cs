using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Services.Import;
using Xunit;

namespace FutureShopBackend.Tests.Catalog;

public sealed class ProductImportRowValidatorTests
{
    private readonly ProductImportRowValidator _validator = new();

    private static ParsedImportRow CreateValidRow() => new()
    {
        RowNumber = 1,
        Sku = "SKU-001",
        Title = "Wireless Headphones",
        Description = "Noise-cancelling over-ear wireless headphones.",
        CategoryId = "10",
        BrandId = "5",
        PriceUah = "2999.99",
        Condition = "New",
        StockQuantity = "15",
        ImageUrls = "https://cdn.example.com/1.jpg, https://cdn.example.com/2.jpg",
        Tags = "audio, wireless, Audio"
    };

    [Fact]
    public void Validate_ValidRow_ReturnsValidatedImportRow()
    {
        var result = _validator.Validate(CreateValidRow());

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
        Assert.NotNull(result.ValidatedRow);
        Assert.Equal("SKU-001", result.ValidatedRow.Sku);
        Assert.Equal("Wireless Headphones", result.ValidatedRow.Title);
        Assert.Equal(10, result.ValidatedRow.CategoryId);
        Assert.Equal(5, result.ValidatedRow.BrandId);
        Assert.Equal(2999.99m, result.ValidatedRow.PriceUah);
        Assert.Equal(ProductCondition.New, result.ValidatedRow.Condition);
        Assert.Equal(15, result.ValidatedRow.StockQuantity);
        Assert.Equal(2, result.ValidatedRow.ImageUrls.Count);
        Assert.Equal(2, result.ValidatedRow.Tags.Count);
    }

    [Fact]
    public void Validate_OptionalFieldsEmpty_AppliesDefaults()
    {
        var row = CreateValidRow() with
        {
            BrandId = "   ",
            Condition = null,
            StockQuantity = "",
            Tags = null,
            PriceUah = "1499,50"
        };

        var result = _validator.Validate(row);

        Assert.True(result.IsValid);
        Assert.NotNull(result.ValidatedRow);
        Assert.Null(result.ValidatedRow.BrandId);
        Assert.Equal(ProductCondition.New, result.ValidatedRow.Condition);
        Assert.Equal(1, result.ValidatedRow.StockQuantity);
        Assert.Empty(result.ValidatedRow.Tags);
        Assert.Equal(1499.50m, result.ValidatedRow.PriceUah);
    }

    [Fact]
    public void Validate_MissingRequiredFields_ReportsAllErrors()
    {
        var row = new ParsedImportRow
        {
            RowNumber = 3,
            Sku = "",
            Title = " ",
            Description = null,
            CategoryId = "",
            PriceUah = "",
            ImageUrls = ""
        };

        var result = _validator.Validate(row);

        Assert.False(result.IsValid);
        Assert.Null(result.ValidatedRow);
        Assert.Contains(result.Errors, e => e.Field == nameof(ParsedImportRow.Sku) && e.RowNumber == 3);
        Assert.Contains(result.Errors, e => e.Field == nameof(ParsedImportRow.Title) && e.RowNumber == 3);
        Assert.Contains(result.Errors, e => e.Field == nameof(ParsedImportRow.Description) && e.RowNumber == 3);
        Assert.Contains(result.Errors, e => e.Field == nameof(ParsedImportRow.CategoryId) && e.RowNumber == 3);
        Assert.Contains(result.Errors, e => e.Field == nameof(ParsedImportRow.PriceUah) && e.RowNumber == 3);
        Assert.Contains(result.Errors, e => e.Field == nameof(ParsedImportRow.ImageUrls) && e.RowNumber == 3);
    }

    [Fact]
    public void Validate_InvalidNumericAndEnumValues_ReturnsErrors()
    {
        var row = CreateValidRow() with
        {
            CategoryId = "abc",
            BrandId = "0",
            PriceUah = "-5",
            Condition = "Refurbished",
            StockQuantity = "-1",
            ImageUrls = "ftp://example.com/img.jpg"
        };

        var result = _validator.Validate(row);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Field == nameof(ParsedImportRow.CategoryId));
        Assert.Contains(result.Errors, e => e.Field == nameof(ParsedImportRow.BrandId));
        Assert.Contains(result.Errors, e => e.Field == nameof(ParsedImportRow.PriceUah));
        Assert.Contains(result.Errors, e => e.Field == nameof(ParsedImportRow.Condition));
        Assert.Contains(result.Errors, e => e.Field == nameof(ParsedImportRow.StockQuantity));
        Assert.Contains(result.Errors, e => e.Field == nameof(ParsedImportRow.ImageUrls));
    }

    [Fact]
    public void Validate_ExceedsCollectionAndLengthLimits_ReturnsErrors()
    {
        var row = CreateValidRow() with
        {
            Sku = new string('S', 101),
            Title = "ab",
            Description = "short",
            ImageUrls = string.Join(",", Enumerable.Range(1, 11).Select(i => $"https://cdn.example.com/{i}.jpg")),
            Tags = string.Join(",", Enumerable.Range(1, 21).Select(i => $"tag{i}"))
        };

        var result = _validator.Validate(row);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Field == nameof(ParsedImportRow.Sku));
        Assert.Contains(result.Errors, e => e.Field == nameof(ParsedImportRow.Title));
        Assert.Contains(result.Errors, e => e.Field == nameof(ParsedImportRow.Description));
        Assert.Contains(result.Errors, e => e.Field == nameof(ParsedImportRow.ImageUrls));
        Assert.Contains(result.Errors, e => e.Field == nameof(ParsedImportRow.Tags));
    }
}
