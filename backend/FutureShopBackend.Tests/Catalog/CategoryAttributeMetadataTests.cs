using FluentAssertions;
using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Services;
using FutureShopBackend.Tests.TestHelpers;
using Moq;

namespace FutureShopBackend.Tests.Catalog;

/// <summary>
/// Unit tests verifying that category attribute metadata (Unit, DataType, IsRequired, IsFilterable,
/// IsComparable, AllowedValues) is persisted in the database and returned across catalog endpoints.
/// </summary>
public class CategoryAttributeMetadataTests
{
    private static Mock<ICurrentUserService> CreateAdminMock()
    {
        var mock = new Mock<ICurrentUserService>();
        mock.Setup(c => c.IsAuthenticated).Returns(true);
        mock.Setup(c => c.UserId).Returns(1);
        mock.Setup(c => c.IsAdmin).Returns(true);
        return mock;
    }

    [Fact]
    public async Task AddAndUpdateCategoryAttribute_PersistsAllMetadataFieldsAndReadsThemBack()
    {
        using var db = TestDbContextFactory.Create(nameof(AddAndUpdateCategoryAttribute_PersistsAllMetadataFieldsAndReadsThemBack));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var service = new CatalogService(db, CreateAdminMock().Object, new Mock<IPhotoUploadService>().Object);

        // Add attribute with all non-default metadata
        var added = await service.AddCategoryAttributeAsync(1, new UpsertCategoryAttributeRequest
        {
            Name = "Connection",
            Unit = "  ",
            DataType = AttributeDataType.Select,
            IsRequired = true,
            IsFilterable = false,
            IsComparable = true,
            AllowedValues = [" Wired ", "Wireless", "wired", ""]
        });

        added.Unit.Should().BeNull();
        added.DataType.Should().Be(AttributeDataType.Select);
        added.IsRequired.Should().BeTrue();
        added.IsFilterable.Should().BeFalse();
        added.IsComparable.Should().BeTrue();
        added.AllowedValues.Should().Equal("Wired", "Wireless");

        // Re-fetch from database via GET endpoint service method
        var fetchedList = await service.GetCategoryAttributesAsync(1);
        var fetched = fetchedList.Single(a => a.Id == added.Id);
        fetched.Name.Should().Be("Connection");
        fetched.Unit.Should().BeNull();
        fetched.DataType.Should().Be(AttributeDataType.Select);
        fetched.IsRequired.Should().BeTrue();
        fetched.IsFilterable.Should().BeFalse();
        fetched.IsComparable.Should().BeTrue();
        fetched.AllowedValues.Should().Equal("Wired", "Wireless");

        // Update all metadata fields
        var updated = await service.UpdateCategoryAttributeAsync(1, added.Id, new UpsertCategoryAttributeRequest
        {
            Name = "Driver Size",
            Unit = "mm",
            DataType = AttributeDataType.Number,
            IsRequired = false,
            IsFilterable = true,
            IsComparable = false,
            AllowedValues = []
        });

        updated.Name.Should().Be("Driver Size");
        updated.Unit.Should().Be("mm");
        updated.DataType.Should().Be(AttributeDataType.Number);
        updated.IsRequired.Should().BeFalse();
        updated.IsFilterable.Should().BeTrue();
        updated.IsComparable.Should().BeFalse();
        updated.AllowedValues.Should().BeEmpty();

        // Confirm updated metadata is persisted in DB
        var refetched = (await service.GetCategoryAttributesAsync(1)).Single(a => a.Id == added.Id);
        refetched.Should().BeEquivalentTo(updated);
    }

    [Fact]
    public async Task CreateAndUpdateCategory_PersistsInlineAttributeMetadata_AndCompareRespectsIsComparableAndUnit()
    {
        using var db = TestDbContextFactory.Create(nameof(CreateAndUpdateCategory_PersistsInlineAttributeMetadata_AndCompareRespectsIsComparableAndUnit));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var service = new CatalogService(db, CreateAdminMock().Object, new Mock<IPhotoUploadService>().Object);

        var category = await service.CreateCategoryAsync(new UpsertCategoryRequest
        {
            Name = "Monitors",
            Slug = "monitors",
            Attributes =
            [
                new UpsertCategoryAttributeRequest
                {
                    Name = "Refresh Rate",
                    Unit = "Hz",
                    DataType = AttributeDataType.Number,
                    IsRequired = true,
                    IsFilterable = true,
                    IsComparable = true,
                    AllowedValues = []
                },
                new UpsertCategoryAttributeRequest
                {
                    Name = "Internal Note",
                    Unit = null,
                    DataType = AttributeDataType.Text,
                    IsRequired = false,
                    IsFilterable = false,
                    IsComparable = false,
                    AllowedValues = []
                }
            ]
        });

        var attrs = await service.GetCategoryAttributesAsync(category.Id);
        attrs.Should().HaveCount(2);

        var refreshRateAttr = attrs.Single(a => a.Name == "Refresh Rate");
        refreshRateAttr.Unit.Should().Be("Hz");
        refreshRateAttr.DataType.Should().Be(AttributeDataType.Number);
        refreshRateAttr.IsRequired.Should().BeTrue();
        refreshRateAttr.IsComparable.Should().BeTrue();

        var internalAttr = attrs.Single(a => a.Name == "Internal Note");
        internalAttr.IsComparable.Should().BeFalse();
        internalAttr.IsFilterable.Should().BeFalse();

        // Add two products with both attributes
        db.Products.AddRange(
            new Product
            {
                Id = 980,
                SellerId = 10,
                CategoryId = category.Id,
                Title = "Monitor 144",
                Price = 8000m,
                StockQuantity = 3,
                CreatedAt = DateTime.UtcNow,
                AttributeValues =
                [
                    new ProductAttributeValue { AttributeId = refreshRateAttr.Id, Value = "144" },
                    new ProductAttributeValue { AttributeId = internalAttr.Id, Value = "Batch A" }
                ]
            },
            new Product
            {
                Id = 981,
                SellerId = 10,
                CategoryId = category.Id,
                Title = "Monitor 240",
                Price = 12000m,
                StockQuantity = 3,
                CreatedAt = DateTime.UtcNow,
                AttributeValues =
                [
                    new ProductAttributeValue { AttributeId = refreshRateAttr.Id, Value = "240" },
                    new ProductAttributeValue { AttributeId = internalAttr.Id, Value = "Batch B" }
                ]
            });
        await db.SaveChangesAsync();

        // CompareProducts includes only IsComparable attributes and populates Unit
        var comparison = await service.CompareProductsAsync([980, 981]);
        comparison.SpecificationRows.Should().ContainSingle();
        comparison.SpecificationRows[0].AttributeName.Should().Be("Refresh Rate");
        comparison.SpecificationRows[0].Unit.Should().Be("Hz");

        // Product details also populate Unit on specifications
        var details = await service.GetProductByIdAsync(980);
        details.Specifications.Single(s => s.AttributeId == refreshRateAttr.Id).Unit.Should().Be("Hz");
    }
}
