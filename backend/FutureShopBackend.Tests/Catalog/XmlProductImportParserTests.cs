using System.Text;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Infrastructure.Services.Import;
using Xunit;

namespace FutureShopBackend.Tests.Catalog;

public class XmlProductImportParserTests
{
    private readonly XmlProductImportParser _parser = new();

    [Fact]
    public async Task ParseAsync_ValidProductsXml_ReturnsExpectedRows()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <products>
              <product>
                <sku>SKU-101</sku>
                <title>iPhone 15</title>
                <description>Смартфон Apple</description>
                <price_uah>42999.50</price_uah>
                <stock_quantity>5</stock_quantity>
                <images>
                  <url>https://example.com/1.jpg</url>
                  <url>https://example.com/2.jpg</url>
                </images>
                <tags>phone,apple</tags>
              </product>
              <product>
                <SKU>SKU-102</SKU>
                <Name>MacBook Air</Name>
                <Price>55000</Price>
                <Quantity>2</Quantity>
              </product>
            </products>
            """;

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var rows = await _parser.ParseAsync(stream);

        Assert.Equal(2, rows.Count);
        Assert.Equal(1, rows[0].RowNumber);
        Assert.Equal("SKU-101", rows[0].Sku);
        Assert.Equal("iPhone 15", rows[0].Title);
        Assert.Equal("Смартфон Apple", rows[0].Description);
        Assert.Equal("42999.50", rows[0].PriceUah);
        Assert.Equal("5", rows[0].StockQuantity);
        Assert.Equal("https://example.com/1.jpg,https://example.com/2.jpg", rows[0].ImageUrls);
        Assert.Equal("phone,apple", rows[0].Tags);

        Assert.Equal(2, rows[1].RowNumber);
        Assert.Equal("SKU-102", rows[1].Sku);
        Assert.Equal("MacBook Air", rows[1].Title);
        Assert.Equal("55000", rows[1].PriceUah);
        Assert.Equal("2", rows[1].StockQuantity);
    }

    [Fact]
    public async Task ParseAsync_OffersFeedShape_MapsVendorCodeAndPictures()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <yml_catalog>
              <shop>
                <offers>
                  <offer id="999">
                    <vendorCode>OFF-999</vendorCode>
                    <name>Навушники</name>
                    <vendor>Sony</vendor>
                    <price>8999</price>
                    <picture>https://example.com/a.jpg</picture>
                    <picture>https://example.com/b.jpg</picture>
                  </offer>
                </offers>
              </shop>
            </yml_catalog>
            """;

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var rows = await _parser.ParseAsync(stream);

        Assert.Single(rows);
        Assert.Equal("OFF-999", rows[0].Sku);
        Assert.Equal("Навушники", rows[0].Title);
        Assert.Equal("Sony", rows[0].BrandId);
        Assert.Equal("8999", rows[0].PriceUah);
        Assert.Equal("https://example.com/a.jpg,https://example.com/b.jpg", rows[0].ImageUrls);
    }

    [Fact]
    public async Task ParseAsync_EmptyStream_ThrowsBadRequestException()
    {
        using var stream = new MemoryStream();
        var ex = await Assert.ThrowsAsync<BadRequestException>(() => _parser.ParseAsync(stream));
        Assert.Equal("IMPORT_EMPTY_FILE", ex.ErrorCode);
    }

    [Fact]
    public async Task ParseAsync_InvalidXml_ThrowsBadRequestException()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("<products><product></products>"));
        var ex = await Assert.ThrowsAsync<BadRequestException>(() => _parser.ParseAsync(stream));
        Assert.Equal("IMPORT_INVALID_FILE", ex.ErrorCode);
    }
}
