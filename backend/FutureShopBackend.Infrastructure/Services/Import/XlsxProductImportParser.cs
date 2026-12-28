using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Enums;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace FutureShopBackend.Infrastructure.Services.Import;

/// <summary>
/// Zero-dependency OpenXML (.xlsx) parser for bulk product imports.
/// Reads the first worksheet, supporting shared strings, inline strings, numeric/boolean cells, and sparse cell references.
/// </summary>
public sealed class XlsxProductImportParser : IProductImportParser
{
    private static readonly XNamespace SpreadsheetNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace RelationshipsNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelNs = "http://schemas.openxmlformats.org/package/2006/relationships";

    public ImportFeedFormat Format => ImportFeedFormat.Xlsx;

    public Task<IReadOnlyList<ParsedImportRow>> ParseAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        cancellationToken.ThrowIfCancellationRequested();

        if (stream.CanSeek && stream.Length == 0)
        {
            throw new BadRequestException("XLSX file is empty.", "IMPORT_EMPTY_FILE");
        }

        ZipArchive archive;
        try
        {
            archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        }
        catch (InvalidDataException)
        {
            throw new BadRequestException("File is not a valid XLSX archive.", "IMPORT_INVALID_FILE");
        }

        using (archive)
        {
            var sharedStrings = LoadSharedStrings(archive);
            var worksheetEntry = ResolveFirstWorksheetEntry(archive)
                ?? throw new BadRequestException("XLSX file does not contain any worksheet.", "IMPORT_INVALID_FILE");

            var sheetDoc = LoadXml(worksheetEntry);
            var sheetData = sheetDoc.Root?.Element(SpreadsheetNs + "sheetData")
                ?? throw new BadRequestException("XLSX worksheet is missing sheetData.", "IMPORT_INVALID_FILE");

            var rowElements = sheetData.Elements(SpreadsheetNs + "row").ToList();
            if (rowElements.Count == 0)
            {
                throw new BadRequestException("XLSX file does not contain a header row.", "IMPORT_MISSING_HEADER");
            }

            var headerCells = ExtractRowCells(rowElements[0], sharedStrings);
            if (headerCells.Count == 0 || headerCells.Values.All(string.IsNullOrWhiteSpace))
            {
                throw new BadRequestException("XLSX file does not contain a header row.", "IMPORT_MISSING_HEADER");
            }

            var headerMap = BuildHeaderMap(headerCells);
            var rows = new List<ParsedImportRow>(Math.Max(0, rowElements.Count - 1));
            var dataRowNumber = 0;

            for (var i = 1; i < rowElements.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var cells = ExtractRowCells(rowElements[i], sharedStrings);
                if (cells.Count == 0 || cells.Values.All(string.IsNullOrWhiteSpace))
                {
                    continue;
                }

                dataRowNumber++;
                rows.Add(new ParsedImportRow
                {
                    RowNumber = dataRowNumber,
                    Sku = GetField(cells, headerMap, "sku"),
                    Title = GetField(cells, headerMap, "title", "name"),
                    Description = GetField(cells, headerMap, "description"),
                    CategoryId = GetField(cells, headerMap, "categoryid", "category_id", "category"),
                    BrandId = GetField(cells, headerMap, "brandid", "brand_id", "brand"),
                    PriceUah = GetField(cells, headerMap, "priceuah", "price_uah", "price"),
                    Condition = GetField(cells, headerMap, "condition"),
                    StockQuantity = GetField(cells, headerMap, "stockquantity", "stock_quantity", "stock", "quantity"),
                    ImageUrls = GetField(cells, headerMap, "imageurls", "image_urls", "images", "imageurl", "image_url"),
                    Tags = GetField(cells, headerMap, "tags")
                });
            }

            return Task.FromResult<IReadOnlyList<ParsedImportRow>>(rows);
        }
    }

    private static List<string> LoadSharedStrings(ZipArchive archive)
    {
        var entry = FindEntry(archive, "xl/sharedStrings.xml");
        if (entry is null)
        {
            return [];
        }

        var doc = LoadXml(entry);
        var result = new List<string>();

        if (doc.Root is null)
        {
            return result;
        }

        foreach (var si in doc.Root.Elements(SpreadsheetNs + "si"))
        {
            var sb = new StringBuilder();
            foreach (var t in si.Descendants(SpreadsheetNs + "t"))
            {
                sb.Append(t.Value);
            }

            result.Add(sb.ToString());
        }

        return result;
    }

    private static ZipArchiveEntry? ResolveFirstWorksheetEntry(ZipArchive archive)
    {
        var workbookEntry = FindEntry(archive, "xl/workbook.xml");
        var relsEntry = FindEntry(archive, "xl/_rels/workbook.xml.rels");

        if (workbookEntry is not null && relsEntry is not null)
        {
            var workbookDoc = LoadXml(workbookEntry);
            var firstSheet = workbookDoc.Root?
                .Element(SpreadsheetNs + "sheets")?
                .Element(SpreadsheetNs + "sheet");

            var relId = firstSheet?.Attribute(RelationshipsNs + "id")?.Value;
            if (!string.IsNullOrEmpty(relId))
            {
                var relsDoc = LoadXml(relsEntry);
                var target = relsDoc.Root?
                    .Elements(PackageRelNs + "Relationship")
                    .FirstOrDefault(r => string.Equals(r.Attribute("Id")?.Value, relId, StringComparison.Ordinal))?
                    .Attribute("Target")?.Value;

                if (!string.IsNullOrEmpty(target))
                {
                    var normalizedTarget = target.TrimStart('/');
                    if (!normalizedTarget.StartsWith("xl/", StringComparison.OrdinalIgnoreCase))
                    {
                        normalizedTarget = "xl/" + normalizedTarget;
                    }

                    var resolved = FindEntry(archive, normalizedTarget);
                    if (resolved is not null)
                    {
                        return resolved;
                    }
                }
            }
        }

        return FindEntry(archive, "xl/worksheets/sheet1.xml");
    }

    private static Dictionary<int, string> ExtractRowCells(XElement rowElement, IReadOnlyList<string> sharedStrings)
    {
        var cells = new Dictionary<int, string>();
        var nextColumnIndex = 0;

        foreach (var cell in rowElement.Elements(SpreadsheetNs + "c"))
        {
            var reference = cell.Attribute("r")?.Value;
            var columnIndex = !string.IsNullOrEmpty(reference)
                ? ParseColumnIndex(reference)
                : nextColumnIndex;

            nextColumnIndex = columnIndex + 1;

            var value = ReadCellValue(cell, sharedStrings);
            cells[columnIndex] = value;
        }

        return cells;
    }

    private static string ReadCellValue(XElement cell, IReadOnlyList<string> sharedStrings)
    {
        var type = cell.Attribute("t")?.Value;

        if (string.Equals(type, "inlineStr", StringComparison.Ordinal))
        {
            var inline = cell.Element(SpreadsheetNs + "is");
            if (inline is null) return string.Empty;

            var sb = new StringBuilder();
            foreach (var t in inline.Descendants(SpreadsheetNs + "t"))
            {
                sb.Append(t.Value);
            }

            return sb.ToString();
        }

        var rawValue = cell.Element(SpreadsheetNs + "v")?.Value;
        if (rawValue is null)
        {
            return string.Empty;
        }

        if (string.Equals(type, "s", StringComparison.Ordinal))
        {
            if (int.TryParse(rawValue, out var index) && index >= 0 && index < sharedStrings.Count)
            {
                return sharedStrings[index];
            }

            return string.Empty;
        }

        if (string.Equals(type, "b", StringComparison.Ordinal))
        {
            return rawValue == "1" ? "true" : "false";
        }

        return rawValue;
    }

    private static int ParseColumnIndex(string cellReference)
    {
        var index = 0;
        foreach (var ch in cellReference)
        {
            if (ch is >= 'A' and <= 'Z')
            {
                index = (index * 26) + (ch - 'A' + 1);
            }
            else if (ch is >= 'a' and <= 'z')
            {
                index = (index * 26) + (ch - 'a' + 1);
            }
            else
            {
                break;
            }
        }

        return Math.Max(0, index - 1);
    }

    private static Dictionary<string, int> BuildHeaderMap(Dictionary<int, string> headerCells)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var (columnIndex, headerValue) in headerCells.OrderBy(kv => kv.Key))
        {
            var normalized = headerValue.Trim().TrimStart('\uFEFF');
            if (!string.IsNullOrEmpty(normalized) && !map.ContainsKey(normalized))
            {
                map[normalized] = columnIndex;
            }
        }

        return map;
    }

    private static string? GetField(Dictionary<int, string> cells, Dictionary<string, int> headerMap, params string[] aliases)
    {
        foreach (var alias in aliases)
        {
            if (headerMap.TryGetValue(alias, out var columnIndex) && cells.TryGetValue(columnIndex, out var raw))
            {
                var value = raw.Trim();
                return value.Length == 0 ? null : value;
            }
        }

        return null;
    }

    private static ZipArchiveEntry? FindEntry(ZipArchive archive, string path)
    {
        return archive.Entries.FirstOrDefault(e =>
            string.Equals(e.FullName.Replace('\\', '/'), path, StringComparison.OrdinalIgnoreCase));
    }

    private static XDocument LoadXml(ZipArchiveEntry entry)
    {
        using var entryStream = entry.Open();
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null
        };

        using var reader = XmlReader.Create(entryStream, settings);
        return XDocument.Load(reader);
    }
}
