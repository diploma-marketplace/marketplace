using System.Text;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Services.Import;
using Xunit;

namespace FutureShopBackend.Tests.Catalog;

public sealed class CsvProductImportParserTests
{
    private readonly CsvProductImportParser _parser = new();

    [Fact]
    public void Format_IsCsv()
    {
        Assert.Equal(ImportFeedFormat.Csv, _parser.Format);
    }

    [Fact]
    public async Task ParseAsync_ValidCommaSeparatedCsv_ParsesAllRows()
    {
        const string csv = """
            sku,title,description,categoryId,brandId,priceUah,condition,stockQuantity,imageUrls,tags
            SKU-001,Laptop Pro,Fast laptop for work,1,2,45000.50,New,10,https://example.com/1.jpg,tech|laptop
            SKU-002,Mouse Wireless,Ergonomic wireless mouse,1,3,1200,Used,5,https://example.com/2.jpg,mouse
            """;

        using var stream = CreateStream(csv);
        var rows = await _parser.ParseAsync(stream);

        Assert.Equal(2, rows.Count);

        Assert.Equal(1, rows[0].RowNumber);
        Assert.Equal("SKU-001", rows[0].Sku);
        Assert.Equal("Laptop Pro", rows[0].Title);
        Assert.Equal("Fast laptop for work", rows[0].Description);
        Assert.Equal("1", rows[0].CategoryId);
        Assert.Equal("2", rows[0].BrandId);
        Assert.Equal("45000.50", rows[0].PriceUah);
        Assert.Equal("New", rows[0].Condition);
        Assert.Equal("10", rows[0].StockQuantity);
        Assert.Equal("https://example.com/1.jpg", rows[0].ImageUrls);
        Assert.Equal("tech|laptop", rows[0].Tags);

        Assert.Equal(2, rows[1].RowNumber);
        Assert.Equal("SKU-002", rows[1].Sku);
        Assert.Equal("Used", rows[1].Condition);
    }

    [Fact]
    public async Task ParseAsync_SemicolonSeparatedCsvWithBomAndCyrillic_ParsesCorrectly()
    {
        const string csv = "sku;name;description;category_id;price;stock;images\r\n" +
                           "UA-01;Ноутбук;Опис товару;5;32999;3;https://example.com/a.jpg\r\n";

        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(csv);
        using var stream = new MemoryStream([.. preamble, .. body]);

        var rows = await _parser.ParseAsync(stream);

        Assert.Single(rows);
        Assert.Equal("UA-01", rows[0].Sku);
        Assert.Equal("Ноутбук", rows[0].Title);
        Assert.Equal("Опис товару", rows[0].Description);
        Assert.Equal("5", rows[0].CategoryId);
        Assert.Equal("32999", rows[0].PriceUah);
        Assert.Equal("3", rows[0].StockQuantity);
        Assert.Equal("https://example.com/a.jpg", rows[0].ImageUrls);
    }

    [Fact]
    public async Task ParseAsync_QuotedFieldsWithCommasAndEscapedQuotes_PreservesValues()
    {
        const string csv = "sku,title,description,price\n" +
                           "Q-1,\"Phone \"\"X\"\", 256GB\",\"Line 1\nLine 2\",25000\n";

        using var stream = CreateStream(csv);
        var rows = await _parser.ParseAsync(stream);

        Assert.Single(rows);
        Assert.Equal("Q-1", rows[0].Sku);
        Assert.Equal("Phone \"X\", 256GB", rows[0].Title);
        Assert.Equal("Line 1\nLine 2", rows[0].Description);
        Assert.Equal("25000", rows[0].PriceUah);
    }

    [Fact]
    public async Task ParseAsync_SkipsEmptyLines()
    {
        const string csv = "sku,title,price\n\nSKU-1,Item 1,100\n   ,   ,   \nSKU-2,Item 2,200\n\n";

        using var stream = CreateStream(csv);
        var rows = await _parser.ParseAsync(stream);

        Assert.Equal(2, rows.Count);
        Assert.Equal("SKU-1", rows[0].Sku);
        Assert.Equal("SKU-2", rows[1].Sku);
    }

    [Fact]
    public async Task ParseAsync_EmptyStream_ThrowsBadRequestException()
    {
        using var stream = CreateStream("   \r\n  ");

        var ex = await Assert.ThrowsAsync<BadRequestException>(() => _parser.ParseAsync(stream));
        Assert.Equal("IMPORT_EMPTY_FILE", ex.Code);
    }

    private static MemoryStream CreateStream(string content) =>
        new(Encoding.UTF8.GetBytes(content));
}
