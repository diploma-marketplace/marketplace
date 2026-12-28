using System.Text.Json;
using FluentAssertions;
using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Infrastructure.Persistence;
using FutureShopBackend.Infrastructure.Services.Import;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FutureShopBackend.Tests.Catalog;

public class ProductImportAuditLoggerTests
{
    private static AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new AppDbContext(options);
    }

    [Fact]
    public async Task LogImportAsync_PersistsAuditLogWithExpectedFields()
    {
        await using var dbContext = CreateDbContext();
        var logger = new ProductImportAuditLogger(dbContext);
        var report = new ProductImportReport
        {
            TotalRows = 10,
            CreatedCount = 6,
            UpdatedCount = 2,
            SkippedCount = 1,
            ErrorCount = 1,
            LimitError = null
        };

        await logger.LogImportAsync(
            actorUserId: 42,
            actorEmail: "company@example.com",
            companyId: 7,
            fileName: "catalog.csv",
            report: report);

        var logs = await dbContext.AuditLogs.ToListAsync();
        logs.Should().ContainSingle();

        var entry = logs[0];
        entry.ActorUserId.Should().Be(42);
        entry.ActorEmail.Should().Be("company@example.com");
        entry.Action.Should().Be(ProductImportAuditLogger.ActionName);
        entry.TargetEntityType.Should().Be(ProductImportAuditLogger.TargetEntityTypeName);
        entry.TargetEntityId.Should().Be("7");
        entry.OccurredAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));

        using var doc = JsonDocument.Parse(entry.Details!);
        doc.RootElement.GetProperty("fileName").GetString().Should().Be("catalog.csv");
        doc.RootElement.GetProperty("TotalRows").GetInt32().Should().Be(10);
        doc.RootElement.GetProperty("CreatedCount").GetInt32().Should().Be(6);
        doc.RootElement.GetProperty("UpdatedCount").GetInt32().Should().Be(2);
        doc.RootElement.GetProperty("SkippedCount").GetInt32().Should().Be(1);
        doc.RootElement.GetProperty("ErrorCount").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task LogImportAsync_NullReport_ThrowsArgumentNullException()
    {
        await using var dbContext = CreateDbContext();
        var logger = new ProductImportAuditLogger(dbContext);

        var act = () => logger.LogImportAsync(
            actorUserId: 1,
            actorEmail: "admin@example.com",
            companyId: 1,
            fileName: "catalog.xlsx",
            report: null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
