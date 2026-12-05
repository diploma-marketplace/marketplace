using FutureShopBackend.Application.DTO.Admin;
using FutureShopBackend.Application.DTO.Common;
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

        switch (request.TargetType)
        {
            case ReportTargetType.Product:
                {
                    var sellerId = await db.Products
                        .AsNoTracking()
                        .Where(p => p.Id == request.TargetId && !p.IsDeleted)
                        .Select(p => (int?)p.SellerId)
                        .FirstOrDefaultAsync(cancellationToken);

                    if (sellerId is null)
                    {
                        throw new NotFoundException($"Product with ID {request.TargetId} was not found.");
                    }

                    if (sellerId.Value == userId)
                    {
                        throw new BadRequestException("You cannot report your own product.");
                    }

                    break;
                }
            case ReportTargetType.Review:
                {
                    var authorId = await db.Reviews
                        .AsNoTracking()
                        .Where(r => r.Id == request.TargetId)
                        .Select(r => (int?)r.UserId)
                        .FirstOrDefaultAsync(cancellationToken);

                    if (authorId is null)
                    {
                        throw new NotFoundException($"Review with ID {request.TargetId} was not found.");
                    }

                    if (authorId.Value == userId)
                    {
                        throw new BadRequestException("You cannot report your own review.");
                    }

                    break;
                }
            case ReportTargetType.User:
                {
                    if (request.TargetId == userId)
                    {
                        throw new BadRequestException("You cannot report yourself.");
                    }

                    var userExists = await db.Users
                        .AsNoTracking()
                        .AnyAsync(u => u.Id == request.TargetId, cancellationToken);

                    if (!userExists)
                    {
                        throw new NotFoundException($"User with ID {request.TargetId} was not found.");
                    }

                    break;
                }
            default:
                throw new BadRequestException("Unsupported report target type.");
        }

        var duplicateExists = await db.Reports
            .AsNoTracking()
            .AnyAsync(
                r => r.UserId == userId
                     && r.TargetType == request.TargetType
                     && r.TargetId == request.TargetId,
                cancellationToken);

        if (duplicateExists)
        {
            throw new BadRequestException("You have already submitted a report for this target.");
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

    public async Task<PagedResponse<ReportDetailsDto>> GetReportsAsync(
        ReportStatus? status,
        PaginationQuery query,
        CancellationToken cancellationToken = default)
    {
        var baseQuery = db.Reports.AsNoTracking();
        if (status.HasValue)
        {
            baseQuery = baseQuery.Where(r => r.Status == status.Value);
        }

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .OrderByDescending(r => r.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(r => new ReportDetailsDto
            {
                Id = r.Id,
                ReporterId = r.UserId,
                ReporterEmail = r.User.Email ?? string.Empty,
                TargetType = r.TargetType,
                TargetId = r.TargetId,
                Reason = r.Reason,
                Description = r.Comment,
                Status = r.Status,
                CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(r.CreatedAt, DateTimeKind.Utc))
            })
            .ToListAsync(cancellationToken);

        return new PagedResponse<ReportDetailsDto>
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<ReportDetailsDto> UpdateReportStatusAsync(
        int reportId,
        ResolveReportRequest request,
        CancellationToken cancellationToken = default)
    {
        var report = await db.Reports
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Id == reportId, cancellationToken)
            ?? throw new NotFoundException($"Report with ID {reportId} was not found.");

        var previousStatus = report.Status;
        report.Status = request.Status;

        var actorUserId = currentUser.UserId ?? 0;
        var actorEmail = actorUserId > 0
            ? await db.Users
                .AsNoTracking()
                .Where(u => u.Id == actorUserId)
                .Select(u => u.Email)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = actorUserId,
            ActorEmail = actorEmail ?? string.Empty,
            Action = "UpdateReportStatus",
            TargetEntityType = nameof(Report),
            TargetEntityId = report.Id.ToString(),
            Details = $"Status changed from {previousStatus} to {request.Status}. Note: {request.ModeratorNote}",
            OccurredAt = DateTime.UtcNow
        });

        await db.SaveChangesAsync(cancellationToken);

        return new ReportDetailsDto
        {
            Id = report.Id,
            ReporterId = report.UserId,
            ReporterEmail = report.User?.Email ?? string.Empty,
            TargetType = report.TargetType,
            TargetId = report.TargetId,
            Reason = report.Reason,
            Description = report.Comment,
            Status = report.Status,
            ModeratorNote = request.ModeratorNote,
            CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(report.CreatedAt, DateTimeKind.Utc))
        };
    }
}
