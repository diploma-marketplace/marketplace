using FluentAssertions;
using FutureShopBackend.Api.Attributes;
using FutureShopBackend.Api.Controllers;
using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Moq;
using System.Reflection;

namespace FutureShopBackend.Tests.Controllers;

/// <summary>
/// Unit tests for BrandsController endpoints and Admin-only authorization attributes
/// across AdminController, BrandsController, and CategoriesController.
/// </summary>
public class BrandsControllerTests
{
    private readonly Mock<IBrandService> _brandServiceMock = new();
    private readonly BrandsController _controller;

    public BrandsControllerTests()
    {
        _controller = new BrandsController(_brandServiceMock.Object);
    }

    [Fact]
    public async Task GetBrands_ReturnsOkWithBrands()
    {
        // Arrange
        var brands = new List<BrandDto>
        {
            new() { Id = 1, Name = "Apple", Slug = "apple" },
            new() { Id = 2, Name = "Samsung", Slug = "samsung" }
        };

        _brandServiceMock
            .Setup(s => s.GetBrandsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(brands);

        // Act
        var result = await _controller.GetBrands(CancellationToken.None);

        // Assert
        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeEquivalentTo(brands);
    }

    [Fact]
    public async Task CreateBrand_ReturnsCreatedAtGetBrandById()
    {
        // Arrange
        var request = new UpsertBrandRequest { Name = "Sony", Slug = "sony" };
        var created = new BrandDto { Id = 7, Name = "Sony", Slug = "sony" };

        _brandServiceMock
            .Setup(s => s.CreateBrandAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(created);

        // Act
        var result = await _controller.CreateBrand(request, CancellationToken.None);

        // Assert
        var createdResult = result.Result.Should().BeOfType<CreatedAtActionResult>().Subject;
        createdResult.ActionName.Should().Be(nameof(BrandsController.GetBrandById));
        createdResult.RouteValues!["brandId"].Should().Be(7);
        createdResult.Value.Should().Be(created);
    }

    [Fact]
    public async Task UpdateBrand_ReturnsOkWithUpdatedBrand()
    {
        // Arrange
        var request = new UpsertBrandRequest { Name = "Sony Electronics", Slug = "sony-electronics" };
        var updated = new BrandDto { Id = 7, Name = request.Name, Slug = request.Slug };

        _brandServiceMock
            .Setup(s => s.UpdateBrandAsync(7, request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(updated);

        // Act
        var result = await _controller.UpdateBrand(7, request, CancellationToken.None);

        // Assert
        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().Be(updated);
    }

    [Fact]
    public async Task DeleteBrand_ReturnsNoContent()
    {
        // Arrange
        _brandServiceMock
            .Setup(s => s.DeleteBrandAsync(7, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _controller.DeleteBrand(7, CancellationToken.None);

        // Assert
        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public void AdminPanelAndCatalogMutationEndpoints_RequireAdminRole()
    {
        // AdminController must require Admin role at controller level
        var adminControllerAuth = typeof(AdminController).GetCustomAttribute<AuthorizeRolesAttribute>();
        adminControllerAuth.Should().NotBeNull();
        adminControllerAuth!.Roles!.Split(',').Should().Contain(["Admin", "admin"]);

        // BrandsController mutations must require Admin role
        foreach (var methodName in new[] { nameof(BrandsController.CreateBrand), nameof(BrandsController.UpdateBrand), nameof(BrandsController.DeleteBrand) })
        {
            var attr = typeof(BrandsController).GetMethod(methodName)!.GetCustomAttribute<AuthorizeRolesAttribute>();
            attr.Should().NotBeNull($"BrandsController.{methodName} must be restricted to Admin");
            attr!.Roles!.Split(',').Should().Contain(["Admin", "admin"]);
        }

        // CategoriesController mutations must require Admin role
        foreach (var methodName in new[] { nameof(CategoriesController.CreateCategory), nameof(CategoriesController.UpdateCategory), nameof(CategoriesController.DeleteCategory) })
        {
            var attr = typeof(CategoriesController).GetMethod(methodName)!.GetCustomAttribute<AuthorizeRolesAttribute>();
            attr.Should().NotBeNull($"CategoriesController.{methodName} must be restricted to Admin");
            attr!.Roles!.Split(',').Should().Contain(["Admin", "admin"]);
        }
    }
}
