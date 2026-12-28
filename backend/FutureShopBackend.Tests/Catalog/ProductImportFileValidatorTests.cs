using FluentAssertions;
using FutureShopBackend.Infrastructure.Services.Import;
using Xunit;

namespace FutureShopBackend.Tests.Catalog;

public class ProductImportFileValidatorTests
{
    private readonly ProductImportFileValidator _sut = new();

    [Theory]
    [InlineData("catalog.csv", 1024, "text/csv", ".csv")]
    [InlineData("catalog.CSV", 2048, "application/vnd.ms-excel", ".csv")]
    [InlineData("catalog.xlsx", 4096, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ".xlsx")]
    [InlineData("catalog.xml", 512, "application/xml", ".xml")]
    [InlineData("catalog.xml", 512, "text/xml; charset=utf-8", ".xml")]
    [InlineData("catalog.csv", 1024, "application/octet-stream", ".csv")]
    [InlineData("catalog.xlsx", 1024, null, ".xlsx")]
    public void Validate_WithValidFile_ReturnsValid(
        string fileName,
        long size,
        string? contentType,
        string expectedExtension)
    {
        var result = _sut.Validate(fileName, size, contentType);

        result.IsValid.Should().BeTrue();
        result.Extension.Should().Be(expectedExtension);
        result.FileSizeBytes.Should().Be(size);
        result.ErrorMessage.Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_WithMissingFileName_ReturnsInvalid(string? fileName)
    {
        var result = _sut.Validate(fileName, 1024);

        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("catalog.json")]
    [InlineData("catalog.pdf")]
    [InlineData("catalog")]
    public void Validate_WithUnsupportedExtension_ReturnsInvalid(string fileName)
    {
        var result = _sut.Validate(fileName, 1024);

        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().Contain(".csv");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void Validate_WithEmptyFile_ReturnsInvalid(long size)
    {
        var result = _sut.Validate("catalog.csv", size);

        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().Contain("empty");
    }

    [Fact]
    public void Validate_WithOversizedFile_ReturnsInvalid()
    {
        var size = ProductImportFileValidator.DefaultMaxFileSizeBytes + 1;

        var result = _sut.Validate("catalog.csv", size);

        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().Contain("exceeds");
    }

    [Fact]
    public void Validate_WithMismatchedContentType_ReturnsInvalid()
    {
        var result = _sut.Validate("catalog.csv", 1024, "application/pdf");

        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().Contain("application/pdf");
    }
}
