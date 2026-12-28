using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Enums;
using System.Text;

namespace FutureShopBackend.Infrastructure.Services.Import;

/// <summary>
/// RFC 4180-compatible CSV parser for bulk product imports.
/// Supports UTF-8 (with or without BOM), comma or semicolon delimiters, quoted fields, and escaped quotes.
/// </summary>
public sealed class CsvProductImportParser : IProductImportParser
{
    public ImportFeedFormat Format => ImportFeedFormat.Csv;

    public async Task<IReadOnlyList<ParsedImportRow>> ParseAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var content = await reader.ReadToEndAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new BadRequestException("CSV file is empty.", "IMPORT_EMPTY_FILE");
        }

        // Detect delimiter from the first non-empty line (support ';' for Ukrainian/European Excel exports).
        var delimiter = DetectDelimiter(content);
        var records = ParseRecords(content, delimiter);

        if (records.Count == 0)
        {
            throw new BadRequestException("CSV file does not contain a header row.", "IMPORT_MISSING_HEADER");
        }

        var headerMap = BuildHeaderMap(records[0]);
        var rows = new List<ParsedImportRow>(Math.Max(0, records.Count - 1));

        for (var i = 1; i < records.Count; i++)
        {
            var fields = records[i];
            if (fields.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            rows.Add(new ParsedImportRow
            {
                RowNumber = i,
                Sku = GetField(fields, headerMap, "sku"),
                Title = GetField(fields, headerMap, "title", "name"),
                Description = GetField(fields, headerMap, "description"),
                CategoryId = GetField(fields, headerMap, "categoryid", "category_id", "category"),
                BrandId = GetField(fields, headerMap, "brandid", "brand_id", "brand"),
                PriceUah = GetField(fields, headerMap, "priceuah", "price_uah", "price"),
                Condition = GetField(fields, headerMap, "condition"),
                StockQuantity = GetField(fields, headerMap, "stockquantity", "stock_quantity", "stock", "quantity"),
                ImageUrls = GetField(fields, headerMap, "imageurls", "image_urls", "images", "imageurl", "image_url"),
                Tags = GetField(fields, headerMap, "tags")
            });
        }

        return rows;
    }

    private static char DetectDelimiter(string content)
    {
        var lineEnd = content.IndexOfAny(['\r', '\n']);
        var firstLine = lineEnd >= 0 ? content[..lineEnd] : content;

        var commaCount = 0;
        var semicolonCount = 0;
        var inQuotes = false;

        foreach (var ch in firstLine)
        {
            if (ch == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (!inQuotes)
            {
                if (ch == ',') commaCount++;
                else if (ch == ';') semicolonCount++;
            }
        }

        return semicolonCount > commaCount ? ';' : ',';
    }

    private static Dictionary<string, int> BuildHeaderMap(IReadOnlyList<string> headerFields)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < headerFields.Count; i++)
        {
            var normalized = headerFields[i].Trim().TrimStart('\uFEFF');
            if (!string.IsNullOrEmpty(normalized) && !map.ContainsKey(normalized))
            {
                map[normalized] = i;
            }
        }

        return map;
    }

    private static string? GetField(IReadOnlyList<string> fields, Dictionary<string, int> headerMap, params string[] aliases)
    {
        foreach (var alias in aliases)
        {
            if (headerMap.TryGetValue(alias, out var index) && index < fields.Count)
            {
                var value = fields[index].Trim();
                return value.Length == 0 ? null : value;
            }
        }

        return null;
    }

    private static List<List<string>> ParseRecords(string content, char delimiter)
    {
        var records = new List<List<string>>();
        var currentRecord = new List<string>();
        var currentField = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < content.Length; i++)
        {
            var ch = content[i];

            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < content.Length && content[i + 1] == '"')
                    {
                        currentField.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    currentField.Append(ch);
                }
            }
            else
            {
                if (ch == '"')
                {
                    inQuotes = true;
                }
                else if (ch == delimiter)
                {
                    currentRecord.Add(currentField.ToString());
                    currentField.Clear();
                }
                else if (ch == '\r' || ch == '\n')
                {
                    if (ch == '\r' && i + 1 < content.Length && content[i + 1] == '\n')
                    {
                        i++;
                    }

                    currentRecord.Add(currentField.ToString());
                    currentField.Clear();

                    if (currentRecord.Count > 1 || currentRecord[0].Length > 0)
                    {
                        records.Add(currentRecord);
                    }

                    currentRecord = [];
                }
                else
                {
                    currentField.Append(ch);
                }
            }
        }

        if (currentField.Length > 0 || currentRecord.Count > 0)
        {
            currentRecord.Add(currentField.ToString());
            if (currentRecord.Count > 1 || currentRecord[0].Length > 0)
            {
                records.Add(currentRecord);
            }
        }

        return records;
    }
}
