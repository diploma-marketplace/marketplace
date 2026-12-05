using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FutureShopBackend.Infrastructure.Services;

/// <summary>
/// Implements user complaint and moderation report submission.
/// </summary>
public sealed class ReportService(
    AppDbContext db,
    ICurrentUserService currentUser) : IReportService
{
    public async Task<ReportDetailsDto> CreateReportAsync(
        CreateReportRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId
            ?? throw new UnauthorizedException("Authentication is required to submit a report.");

        var reason = request.Reason?.Trim() ?? string.Empty;
        if (reason.Length < 3 || reason.Length > 150)
        {
            throw new BadRequestException("Reason must be between 3 and 150 characters.");
        }

        var comment = string.IsNullOrWhiteSpace(request.Description)
            ? null
            : request.Description.Trim();

        if (comment is { Length: > 2000 })
        {
            throw new BadRequestException("Comment cannot exceed 2000 characters.");
        }

        var targetExists = request.TargetType switch
        {
            ReportTargetType.Product => await db.Products
                .AsNoTracking()
                .AnyAsync(p => p.Id == request.TargetId && !p.IsDeleted, cancellationToken),
            ReportTargetType.Review => await db.Reviews
                .AsNoTracking()
                .AnyAsync(r => r.Id == request.TargetId, cancellationToken),
            ReportTargetType.User => await db.Users
                .AsNoTracking()
                .AnyAsync(u => u.Id == request.TargetId, cancellationToken),
            _ => throw new BadRequestException("Unsupported report target type.")
        };

        if (!targetExists)
        {
            throw new NotFoundException($"{request.TargetType} with ID {request.TargetId} was not found.");
        }

        var report = new Report
        {
            UserId = userId,
            TargetType = request.TargetType,
            TargetId = request.TargetId,
            Reason = reason,
            Comment = comment,
            Status = ReportStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        db.Reports.Add(report);
        await db.SaveChangesAsync(cancellationToken);

        var reporterEmail = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.Email)
            .FirstOrDefaultAsync(cancellationToken);

        return new ReportDetailsDto
        {
            Id = report.Id,
            ReporterId = report.UserId,
            ReporterEmail = reporterEmail ?? string.Empty,
            TargetType = report.TargetType,
            TargetId = report.TargetId,
            Reason = report.Reason,
            Description = report.Comment,
            Status = report.Status,
            CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(report.CreatedAt, DateTimeKind.Utc))
        };
    }
}
