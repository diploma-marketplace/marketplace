using FluentAssertions;
using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Infrastructure.Services.Import;
using Xunit;

namespace FutureShopBackend.Tests.Catalog;

public class ProductImportReportBuilderTests
{
    private readonly ProductImportReportBuilder _sut = new();

    [Fact]
    public void Build_WithEmptyInputs_ReturnsZeroCountsAndNoErrors()
    {
        var report = _sut.Build(0, [], []);

        report.TotalRows.Should().Be(0);
        report.CreatedCount.Should().Be(0);
        report.UpdatedCount.Should().Be(0);
        report.SkippedCount.Should().Be(0);
        report.ErrorCount.Should().Be(0);
        report.HasErrors.Should().BeFalse();
        report.LimitError.Should().BeNull();
        report.Items.Should().BeEmpty();
        report.Errors.Should().BeEmpty();
    }

    [Fact]
    public void Build_WithMixedOutcomesAndErrors_CountsCorrectlyAndOrdersErrors()
    {
        var items = new[]
        {
            new ImportUpsertItemResult { RowNumber = 1, Sku = "SKU-1", ProductId = 10, Outcome = ImportUpsertOutcome.Created },
            new ImportUpsertItemResult { RowNumber = 2, Sku = "SKU-2", ProductId = 20, Outcome = ImportUpsertOutcome.Updated },
            new ImportUpsertItemResult { RowNumber = 3, Sku = "SKU-3", ProductId = 30, Outcome = ImportUpsertOutcome.Created },
            new ImportUpsertItemResult { RowNumber = 4, Sku = "SKU-4", ProductId = 0, Outcome = ImportUpsertOutcome.Skipped }
        };

        var errors = new[]
        {
            new ImportRowError { RowNumber = 5, Field = "Title", Message = "Required" },
            new ImportRowError { RowNumber = 5, Field = "PriceUah", Message = "Invalid price" }
        };

        var report = _sut.Build(5, items, errors);

        report.TotalRows.Should().Be(5);
        report.CreatedCount.Should().Be(2);
        report.UpdatedCount.Should().Be(1);
        report.SkippedCount.Should().Be(1);
        report.ErrorCount.Should().Be(2);
        report.HasErrors.Should().BeTrue();
        report.Items.Should().HaveCount(4);
        report.Errors.Select(e => e.Field).Should().ContainInOrder("PriceUah", "Title");
    }

    [Fact]
    public void Build_WithLimitError_SetsHasErrorsTrue()
    {
        var report = _sut.Build(10, [], [], "Company listing limit exceeded.");

        report.HasErrors.Should().BeTrue();
        report.ErrorCount.Should().Be(0);
        report.LimitError.Should().Be("Company listing limit exceeded.");
    }
}
