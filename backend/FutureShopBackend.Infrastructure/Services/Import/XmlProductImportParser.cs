using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Enums;
using System.Xml;
using System.Xml.Linq;

namespace FutureShopBackend.Infrastructure.Services.Import;

/// <summary>
/// Zero-dependency XML parser for bulk product imports.
/// Supports common catalog shapes (e.g. products/product, offers/offer, items/item) with case-insensitive element aliases.
/// </summary>
public sealed class XmlProductImportParser : IProductImportParser
{
    public ImportFeedFormat Format => ImportFeedFormat.Xml;

    public async Task<IReadOnlyList<ParsedImportRow>> ParseAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        cancellationToken.ThrowIfCancellationRequested();

        if (stream.CanSeek && stream.Length == 0)
        {
            throw new BadRequestException("XML file is empty.", "IMPORT_EMPTY_FILE");
        }

        XDocument document;
        try
        {
            var settings = new XmlReaderSettings
            {
                Async = true,
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null
            };

            using var reader = XmlReader.Create(stream, settings);
            document = await XDocument.LoadAsync(reader, LoadOptions.None, cancellationToken);
        }
        catch (XmlException)
        {
            throw new BadRequestException("File is not valid XML.", "IMPORT_INVALID_FILE");
        }

        var root = document.Root
            ?? throw new BadRequestException("XML file is empty.", "IMPORT_EMPTY_FILE");

        var itemElements = ResolveItemElements(root);
        var rows = new List<ParsedImportRow>(itemElements.Count);
        var rowNumber = 0;

        foreach (var item in itemElements)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var sku = GetElementValue(item, "sku", "vendorCode") ?? GetAttributeValue(item, "sku", "id");
            var title = GetElementValue(item, "title", "name");
            var description = GetElementValue(item, "description");
            var categoryId = GetElementValue(item, "categoryid", "category_id", "category");
            var brandId = GetElementValue(item, "brandid", "brand_id", "brand", "vendor");
            var priceUah = GetElementValue(item, "priceuah", "price_uah", "price");
            var condition = GetElementValue(item, "condition");
            var stockQuantity = GetElementValue(item, "stockquantity", "stock_quantity", "stock", "quantity");
            var imageUrls = GetImageUrls(item);
            var tags = GetJoinedValues(item, "tags", "tag");

            if (sku is null && title is null && description is null && priceUah is null)
            {
                continue;
            }

            rowNumber++;
            rows.Add(new ParsedImportRow
            {
                RowNumber = rowNumber,
                Sku = sku,
                Title = title,
                Description = description,
                CategoryId = categoryId,
                BrandId = brandId,
                PriceUah = priceUah,
                Condition = condition,
                StockQuantity = stockQuantity,
                ImageUrls = imageUrls,
                Tags = tags
            });
        }

        return rows;
    }

    private static List<XElement> ResolveItemElements(XElement root)
    {
        var nestedOffers = root.Descendants()
            .Where(e => IsItemElementName(e.Name.LocalName))
            .ToList();

        if (nestedOffers.Count > 0)
        {
            return nestedOffers;
        }

        return root.Elements().ToList();
    }

    private static bool IsItemElementName(string name)
    {
        return string.Equals(name, "product", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "offer", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "item", StringComparison.OrdinalIgnoreCase);
    }

    private static string? GetElementValue(XElement item, params string[] aliases)
    {
        foreach (var alias in aliases)
        {
            var element = item.Elements()
                .FirstOrDefault(e => string.Equals(e.Name.LocalName, alias, StringComparison.OrdinalIgnoreCase));

            if (element is not null)
            {
                var value = element.Value.Trim();
                return value.Length == 0 ? null : value;
            }
        }

        return null;
    }

    private static string? GetAttributeValue(XElement item, params string[] aliases)
    {
        foreach (var alias in aliases)
        {
            var attribute = item.Attributes()
                .FirstOrDefault(a => string.Equals(a.Name.LocalName, alias, StringComparison.OrdinalIgnoreCase));

            if (attribute is not null)
            {
                var value = attribute.Value.Trim();
                return value.Length == 0 ? null : value;
            }
        }

        return null;
    }

    private static string? GetImageUrls(XElement item)
    {
        var direct = GetJoinedValues(item, "imageurls", "image_urls", "images", "imageurl", "image_url", "picture", "image");
        return direct;
    }

    private static string? GetJoinedValues(XElement item, params string[] aliases)
    {
        var values = new List<string>();

        foreach (var alias in aliases)
        {
            var matching = item.Elements()
                .Where(e => string.Equals(e.Name.LocalName, alias, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (matching.Count == 0)
            {
                continue;
            }

            foreach (var element in matching)
            {
                if (element.HasElements)
                {
                    foreach (var child in element.Elements())
                    {
                        var childValue = child.Value.Trim();
                        if (childValue.Length > 0)
                        {
                            values.Add(childValue);
                        }
                    }
                }
                else
                {
                    var value = element.Value.Trim();
                    if (value.Length > 0)
                    {
                        values.Add(value);
                    }
                }
            }

            break;
        }

        return values.Count == 0 ? null : string.Join(",", values);
    }
}
