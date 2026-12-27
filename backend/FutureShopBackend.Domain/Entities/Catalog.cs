using FutureShopBackend.Domain.Enums;

namespace FutureShopBackend.Domain.Entities
{
    /// <summary>
    /// Hierarchical product category supporting dynamic specification attributes.
    /// </summary>
    public class Category
    {
        public int Id { get; set; }
        public int? ParentId { get; set; }
        public Category? Parent { get; set; }
        public ICollection<Category> Children { get; set; } = new List<Category>();

        public string Name { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;

        public ICollection<Product> Products { get; set; } = new List<Product>();
        public ICollection<ProductAttribute> Attributes { get; set; } = new List<ProductAttribute>();
    }

    /// <summary>
    /// Product brand managed by platform administrators.
    /// </summary>
    public class Brand
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public string? LogoUrl { get; set; }

        public ICollection<Product> Products { get; set; } = new List<Product>();
    }

    /// <summary>
    /// Product listing offered either by the first-party Marketplace or by a third-party seller.
    /// </summary>
    public class Product
    {
        public int Id { get; set; }

        public int SellerId { get; set; }
        public ApplicationUser Seller { get; set; } = null!;

        public int CategoryId { get; set; }
        public Category Category { get; set; } = null!;

        public int? BrandId { get; set; }
        public Brand? Brand { get; set; }

        public string Title { get; set; } = string.Empty;
        public string? Sku { get; set; }
        public string? Description { get; set; }
        public decimal Price { get; set; }
        public int StockQuantity { get; set; }
        public ProductCondition Condition { get; set; } = ProductCondition.New;
        public ProductStatus Status { get; set; } = ProductStatus.Active;
        public bool IsMarketplace { get; set; }
        public decimal Rating { get; set; }
        public int ReviewsCount { get; set; }
        public long ViewsCount { get; set; }
        public bool IsDeleted { get; set; } // Soft delete flag
        public DateTime CreatedAt { get; set; }

        public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();
        public ICollection<ProductAttributeValue> AttributeValues { get; set; } = new List<ProductAttributeValue>();
        public ICollection<Review> Reviews { get; set; } = new List<Review>();
        public ICollection<ProductPriceHistory> PriceHistories { get; set; } = new List<ProductPriceHistory>();
    }

    /// <summary>
    /// Tracks historical price changes for a product when its price is updated.
    /// </summary>
    public class ProductPriceHistory
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public Product Product { get; set; } = null!;

        public decimal OldPrice { get; set; }
        public decimal NewPrice { get; set; }
        public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// Product gallery image ordered by SortOrder.
    /// </summary>
    public class ProductImage
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public Product Product { get; set; } = null!;

        public string FilePath { get; set; } = string.Empty; // Relative path or URL served via Nginx
        public int SortOrder { get; set; }
    }

    // Named ProductAttribute (instead of Attribute) to avoid conflict with System.Attribute.
    // Mapped to the "attributes" table in PostgreSQL.
    public class ProductAttribute
    {
        public int Id { get; set; }
        public int CategoryId { get; set; }
        public Category Category { get; set; } = null!;

        public string Name { get; set; } = string.Empty;
        public string? Unit { get; set; }
        public AttributeDataType DataType { get; set; } = AttributeDataType.Text;
        public bool IsRequired { get; set; }
        public bool IsFilterable { get; set; } = true;
        public bool IsComparable { get; set; } = true;
        public List<string> AllowedValues { get; set; } = new();

        public ICollection<ProductAttributeValue> Values { get; set; } = new List<ProductAttributeValue>();
    }

    /// <summary>
    /// Specification value assigned to a product for a specific category attribute.
    /// </summary>
    public class ProductAttributeValue
    {
        public int Id { get; set; }

        public int ProductId { get; set; }
        public Product Product { get; set; } = null!;

        public int AttributeId { get; set; }
        public ProductAttribute Attribute { get; set; } = null!;

        public string Value { get; set; } = string.Empty;
    }
}