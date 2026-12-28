using System.IO.Compression;
using System.Text;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Infrastructure.Services.Import;
using Xunit;

namespace FutureShopBackend.Tests.Catalog;

public class XlsxProductImportParserTests
{
    private readonly XlsxProductImportParser _parser = new();

    [Fact]
    public async Task ParseAsync_ValidXlsxWithSharedStringsAndNumbers_ReturnsExpectedRows()
    {
        var sharedStrings = new[] { "sku", "title", "price_uah", "stock_quantity", "SKU-1", "iPhone 15", "SKU-2", "MacBook Air" };
        const string sheetXml = """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
              <sheetData>
                <row r="1">
                  <c r="A1" t="s"><v>0</v></c>
                  <c r="B1" t="s"><v>1</v></c>
                  <c r="C1" t="s"><v>2</v></c>
                  <c r="D1" t="s"><v>3</v></c>
                </row>
                <row r="2">
                  <c r="A2" t="s"><v>4</v></c>
                  <c r="B2" t="s"><v>5</v></c>
                  <c r="C2"><v>42999.50</v></c>
                  <c r="D2"><v>10</v></c>
                </row>
                <row r="3">
                  <c r="A3" t="s"><v>6</v></c>
                  <c r="B3" t="s"><v>7</v></c>
                  <c r="C3"><v>55000</v></c>
                  <c r="D3"><v>3</v></c>
                </row>
              </sheetData>
            </worksheet>
            """;

        using var stream = BuildXlsxStream(sheetXml, sharedStrings);
        var rows = await _parser.ParseAsync(stream);

        Assert.Equal(2, rows.Count);
        Assert.Equal(1, rows[0].RowNumber);
        Assert.Equal("SKU-1", rows[0].Sku);
        Assert.Equal("iPhone 15", rows[0].Title);
        Assert.Equal("42999.50", rows[0].PriceUah);
        Assert.Equal("10", rows[0].StockQuantity);

        Assert.Equal(2, rows[1].RowNumber);
        Assert.Equal("SKU-2", rows[1].Sku);
        Assert.Equal("MacBook Air", rows[1].Title);
        Assert.Equal("55000", rows[1].PriceUah);
        Assert.Equal("3", rows[1].StockQuantity);
    }

    [Fact]
    public async Task ParseAsync_InlineStringsAndSparseCells_MapsColumnsCorrectly()
    {
        const string sheetXml = """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
              <sheetData>
                <row r="1">
                  <c r="A1" t="inlineStr"><is><t>SKU</t></is></c>
                  <c r="B1" t="inlineStr"><is><t>Name</t></is></c>
                  <c r="C1" t="inlineStr"><is><t>Description</t></is></c>
                  <c r="D1" t="inlineStr"><is><t>Price</t></is></c>
                </row>
                <row r="2">
                  <c r="A2" t="inlineStr"><is><t>UA-100</t></is></c>
                  <c r="B2" t="inlineStr"><is><t>Чохол для телефону</t></is></c>
                  <c r="D2"><v>499</v></c>
                </row>
              </sheetData>
            </worksheet>
            """;

        using var stream = BuildXlsxStream(sheetXml);
        var rows = await _parser.ParseAsync(stream);

        Assert.Single(rows);
        Assert.Equal("UA-100", rows[0].Sku);
        Assert.Equal("Чохол для телефону", rows[0].Title);
        Assert.Null(rows[0].Description);
        Assert.Equal("499", rows[0].PriceUah);
    }

    [Fact]
    public async Task ParseAsync_EmptyRows_AreSkipped()
    {
        const string sheetXml = """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
              <sheetData>
                <row r="1">
                  <c r="A1" t="inlineStr"><is><t>sku</t></is></c>
                  <c r="B1" t="inlineStr"><is><t>title</t></is></c>
                </row>
                <row r="2">
                  <c r="A2" t="inlineStr"><is><t>   </t></is></c>
                </row>
                <row r="3">
                  <c r="A3" t="inlineStr"><is><t>SKU-3</t></is></c>
                  <c r="B3" t="inlineStr"><is><t>Keyboard</t></is></c>
                </row>
              </sheetData>
            </worksheet>
            """;

        using var stream = BuildXlsxStream(sheetXml);
        var rows = await _parser.ParseAsync(stream);

        Assert.Single(rows);
        Assert.Equal(1, rows[0].RowNumber);
        Assert.Equal("SKU-3", rows[0].Sku);
    }

    [Fact]
    public async Task ParseAsync_EmptyStream_ThrowsBadRequestException()
    {
        using var stream = new MemoryStream();
        var ex = await Assert.ThrowsAsync<BadRequestException>(() => _parser.ParseAsync(stream));
        Assert.Equal("IMPORT_EMPTY_FILE", ex.ErrorCode);
    }

    [Fact]
    public async Task ParseAsync_InvalidArchive_ThrowsBadRequestException()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("not a zip file"));
        var ex = await Assert.ThrowsAsync<BadRequestException>(() => _parser.ParseAsync(stream));
        Assert.Equal("IMPORT_INVALID_FILE", ex.ErrorCode);
    }

    private static MemoryStream BuildXlsxStream(string sheetXml, IReadOnlyList<string>? sharedStrings = null)
    {
        var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteEntry(archive, "xl/workbook.xml", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"
                          xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                  <sheets>
                    <sheet name="Products" sheetId="1" r:id="rId1"/>
                  </sheets>
                </workbook>
                """);

            WriteEntry(archive, "xl/_rels/workbook.xml.rels", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
                </Relationships>
                """);

            if (sharedStrings is not null)
            {
                var sb = new StringBuilder();
                sb.Append("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""");
                sb.Append("""<sst xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">""");
                foreach (var value in sharedStrings)
                {
                    sb.Append("<si><t>").Append(System.Security.SecurityElement.Escape(value)).Append("</t></si>");
                }
                sb.Append("</sst>");
                WriteEntry(archive, "xl/sharedStrings.xml", sb.ToString());
            }

            WriteEntry(archive, "xl/worksheets/sheet1.xml", sheetXml);
        }

        ms.Position = 0;
        return ms;
    }

    private static void WriteEntry(ZipArchive archive, string path, string content)
    {
        var entry = archive.CreateEntry(path);
        using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
        writer.Write(content);
    }
}
