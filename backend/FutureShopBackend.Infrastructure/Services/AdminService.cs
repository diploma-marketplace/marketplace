using FutureShopBackend.Application.DTO.Admin;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.DTO.Users;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FutureShopBackend.Infrastructure.Services;

/// <summary>
/// Implements private platform administration services: user management, seller verification review,
/// report moderation, platform settings, live analytics, and immutable audit log queries.
/// </summary>
public sealed class AdminService(
    AppDbContext db,
    ICurrentUserService currentUser,
    IReportService reportService) : IAdminService
{
    private const int SingletonSettingsId = 1;

    /// <summary>
    /// Retrieves a paginated list of user and company accounts with optional search, role, and status filters.
    /// </summary>
    public async Task<PagedResponse<AdminUserSummaryDto>> GetUsersAsync(
        AdminUserFilterQuery query,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var usersQuery = db.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            usersQuery = usersQuery.Where(u =>
                (u.Email != null && u.Email.ToLower().Contains(term)) ||
                u.FullName.ToLower().Contains(term) ||
                (u.CompanyName != null && u.CompanyName.ToLower().Contains(term)));
        }

        if (query.Role.HasValue)
        {
            var roleId = MapRoleToId(query.Role.Value);
            usersQuery = usersQuery.Where(u => u.RoleId == roleId);
        }

        if (query.Status.HasValue)
        {
            var now = DateTimeOffset.UtcNow;
            usersQuery = query.Status.Value switch
            {
                AccountStatus.Active => usersQuery.Where(u =>
                    (u.AccountStatus == AccountStatus.Active && (!u.LockoutEnabled || u.LockoutEnd == null || u.LockoutEnd <= now)) ||
                    (u.AccountStatus == AccountStatus.TemporarilyBlocked && (u.LockoutEnd == null || u.LockoutEnd <= now))),
                AccountStatus.TemporarilyBlocked => usersQuery.Where(u =>
                    u.AccountStatus == AccountStatus.TemporarilyBlocked && u.LockoutEnd != null && u.LockoutEnd > now),
                AccountStatus.PermanentlyBlocked => usersQuery.Where(u =>
                    u.AccountStatus == AccountStatus.PermanentlyBlocked),
                AccountStatus.Deactivated => usersQuery.Where(u =>
                    u.AccountStatus == AccountStatus.Deactivated),
                _ => usersQuery
            };
        }

        var totalCount = await usersQuery.CountAsync(cancellationToken);

        var rawUsers = await usersQuery
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new
            {
                User = u,
                ActiveListingsCount = db.Products.Count(p => p.SellerId == u.Id && !p.IsDeleted)
            })
            .ToListAsync(cancellationToken);

        var items = rawUsers
            .Select(x => MapToAdminUserSummary(x.User, x.ActiveListingsCount))
            .ToList();

        return new PagedResponse<AdminUserSummaryDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    /// <summary>
    /// Updates the lifecycle status (Active, TemporarilyBlocked, PermanentlyBlocked, Deactivated) of a user account.
    /// </summary>
    public async Task<AdminUserSummaryDto> UpdateUserStatusAsync(
        int userId,
        UpdateUserStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException($"User with ID {userId} was not found.");

        if (user.Id == currentUser.UserId && request.Status != AccountStatus.Active)
        {
            throw new BadRequestException("Administrators cannot block or deactivate their own account.", "SELF_ACTION_FORBIDDEN");
        }

        user.AccountStatus = request.Status;

        switch (request.Status)
        {
            case AccountStatus.Active:
                user.LockoutEnd = null;
                break;
            case AccountStatus.TemporarilyBlocked:
                user.LockoutEnabled = true;
                user.LockoutEnd = DateTimeOffset.UtcNow.AddDays(30);
                break;
            case AccountStatus.PermanentlyBlocked:
            case AccountStatus.Deactivated:
                user.LockoutEnabled = true;
                user.LockoutEnd = DateTimeOffset.MaxValue;
                break;
            default:
                break;
        }

        await WriteAuditLogAsync(
            action: "UpdateUserStatus",
            targetEntityType: nameof(ApplicationUser),
            targetEntityId: user.Id.ToString(),
            details: $"Status changed to {request.Status}. Reason: {request.Reason.Trim()}",
            cancellationToken);

        await db.SaveChangesAsync(cancellationToken);

        var activeListingsCount = await db.Products.CountAsync(p => p.SellerId == user.Id && !p.IsDeleted, cancellationToken);
        return MapToAdminUserSummary(user, activeListingsCount);
    }

    /// <summary>
    /// Changes the primary RBAC role of a user account and records the change in the audit log.
    /// </summary>
    public async Task<AdminUserSummaryDto> UpdateUserRoleAsync(
        int userId,
        UpdateUserRoleRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException($"User with ID {userId} was not found.");

        if (user.Id == currentUser.UserId && request.Role != UserRole.Admin)
        {
            throw new BadRequestException("Administrators cannot revoke their own Admin role.", "SELF_ACTION_FORBIDDEN");
        }

        var previousRole = MapIdToRole(user.RoleId);
        user.RoleId = MapRoleToId(request.Role);

        if (request.Role == UserRole.Company)
        {
            user.SellerType = SellerType.Company;
        }
        else if (request.Role == UserRole.Admin)
        {
            user.SellerType = SellerType.Marketplace;
        }

        await WriteAuditLogAsync(
            action: "UpdateUserRole",
            targetEntityType: nameof(ApplicationUser),
            targetEntityId: user.Id.ToString(),
            details: $"Role changed from {previousRole} to {request.Role}. Reason: {request.Reason.Trim()}",
            cancellationToken);

        await db.SaveChangesAsync(cancellationToken);

        var activeListingsCount = await db.Products.CountAsync(p => p.SellerId == user.Id && !p.IsDeleted, cancellationToken);
        return MapToAdminUserSummary(user, activeListingsCount);
    }

    /// <summary>
    /// Deactivates a user account and soft-deletes all its active product listings (recorded in the audit log).
    /// </summary>
    public async Task DeleteUserAsync(int userId, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException($"User with ID {userId} was not found.");

        if (user.Id == currentUser.UserId)
        {
            throw new BadRequestException("Administrators cannot delete their own account.", "SELF_ACTION_FORBIDDEN");
        }

        user.AccountStatus = AccountStatus.Deactivated;
        user.LockoutEnabled = true;
        user.LockoutEnd = DateTimeOffset.MaxValue;

        var activeProducts = await db.Products
            .Where(p => p.SellerId == userId && !p.IsDeleted)
            .ToListAsync(cancellationToken);

        foreach (var product in activeProducts)
        {
            product.IsDeleted = true;
        }

        await WriteAuditLogAsync(
            action: "DeleteUser",
            targetEntityType: nameof(ApplicationUser),
            targetEntityId: user.Id.ToString(),
            details: $"Deactivated account '{user.Email}' and archived {activeProducts.Count} active listings.",
            cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Retrieves FOP and Company seller verification applications.
    /// </summary>
    public async Task<PagedResponse<SellerVerificationResponse>> GetVerificationsAsync(
        VerificationStatus? status,
        PaginationQuery query,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var verificationsQuery = db.Users
            .AsNoTracking()
            .Where(u => u.VerificationStatus != VerificationStatus.NotSubmitted);

        if (status.HasValue)
        {
            verificationsQuery = verificationsQuery.Where(u => u.VerificationStatus == status.Value);
        }

        var totalCount = await verificationsQuery.CountAsync(cancellationToken);

        var items = await verificationsQuery
            .OrderByDescending(u => u.VerificationSubmittedAt ?? u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new SellerVerificationResponse
            {
                VerificationId = u.Id,
                UserId = u.Id,
                LegalEntityName = u.CompanyName ?? u.FullName,
                TaxIdentificationCode = u.TaxIdentificationCode ?? string.Empty,
                Status = u.VerificationStatus,
                SubmittedAt = new DateTimeOffset(DateTime.SpecifyKind(u.VerificationSubmittedAt ?? u.CreatedAt, DateTimeKind.Utc))
            })
            .ToListAsync(cancellationToken);

        return new PagedResponse<SellerVerificationResponse>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    /// <summary>
    /// Approves or rejects a FOP or Company seller verification application and records the decision in the audit log.
    /// </summary>
    public async Task<SellerVerificationResponse> ReviewVerificationAsync(
        int verificationId,
        ReviewVerificationRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();

        if (request.Status is not (VerificationStatus.Approved or VerificationStatus.Rejected))
        {
            throw new BadRequestException("Verification review status must be Approved or Rejected.", "INVALID_VERIFICATION_STATUS");
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == verificationId, cancellationToken)
            ?? throw new NotFoundException($"Verification request with ID {verificationId} was not found.");

        var previousStatus = user.VerificationStatus;
        user.VerificationStatus = request.Status;

        await WriteAuditLogAsync(
            action: "ReviewVerification",
            targetEntityType: nameof(ApplicationUser),
            targetEntityId: user.Id.ToString(),
            details: $"Verification changed from {previousStatus} to {request.Status}. Comment: {request.ReviewerComment}",
            cancellationToken);

        await db.SaveChangesAsync(cancellationToken);

        return new SellerVerificationResponse
        {
            VerificationId = user.Id,
            UserId = user.Id,
            LegalEntityName = user.CompanyName ?? user.FullName,
            TaxIdentificationCode = user.TaxIdentificationCode ?? string.Empty,
            Status = user.VerificationStatus,
            ReviewerComment = request.ReviewerComment,
            SubmittedAt = new DateTimeOffset(DateTime.SpecifyKind(user.VerificationSubmittedAt ?? user.CreatedAt, DateTimeKind.Utc))
        };
    }

    /// <summary>
    /// Retrieves user complaints and abuse reports for moderation.
    /// </summary>
    public Task<PagedResponse<ReportDetailsDto>> GetReportsAsync(
        ReportStatus? status,
        PaginationQuery query,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        return reportService.GetReportsAsync(status, query, cancellationToken);
    }

    /// <summary>
    /// Resolves or dismisses a user complaint/report (recorded in audit log).
    /// </summary>
    public Task<ReportDetailsDto> ResolveReportAsync(
        int reportId,
        ResolveReportRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        return reportService.UpdateReportStatusAsync(reportId, request, cancellationToken);
    }

    /// <summary>
    /// Retrieves current platform-wide configuration settings from persistent storage.
    /// </summary>
    public async Task<PlatformSettingsDto> GetPlatformSettingsAsync(CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var entity = await GetOrCreatePlatformSettingsAsync(cancellationToken);
        return MapToPlatformSettingsDto(entity);
    }

    /// <summary>
    /// Updates platform-wide configuration settings in persistent storage and records the change in the audit log.
    /// </summary>
    public async Task<PlatformSettingsDto> UpdatePlatformSettingsAsync(
        PlatformSettingsDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();

        var entity = await GetOrCreatePlatformSettingsAsync(cancellationToken);
        entity.DefaultUserActiveListingsLimit = request.DefaultUserActiveListingsLimit;
        entity.VerifiedFopActiveListingsLimit = request.VerifiedFopActiveListingsLimit;
        entity.CommissionPercentage = request.CommissionPercentage;
        entity.EnabledDeliveryMethods = SerializeEnumList(request.EnabledDeliveryMethods);
        entity.EnabledPaymentMethods = SerializeEnumList(request.EnabledPaymentMethods);
        entity.UpdatedAt = DateTime.UtcNow;

        await WriteAuditLogAsync(
            action: "UpdatePlatformSettings",
            targetEntityType: nameof(PlatformSetting),
            targetEntityId: entity.Id.ToString(),
            details: $"Updated limits (user={request.DefaultUserActiveListingsLimit}, fop={request.VerifiedFopActiveListingsLimit}) and commission={request.CommissionPercentage}%.",
            cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        return MapToPlatformSettingsDto(entity);
    }

    /// <summary>
    /// Retrieves live platform-wide statistics, GMV, and moderation queue metrics.
    /// </summary>
    public async Task<PlatformAnalyticsResponse> GetPlatformAnalyticsAsync(CancellationToken cancellationToken = default)
    {
        EnsureAdmin();

        var totalUsersCount = await db.Users.AsNoTracking().CountAsync(cancellationToken);
        var totalVerifiedCompaniesCount = await db.Users
            .AsNoTracking()
            .CountAsync(u => u.RoleId == 2 && u.VerificationStatus == VerificationStatus.Approved, cancellationToken);
        var totalActiveProductsCount = await db.Products
            .AsNoTracking()
            .CountAsync(p => !p.IsDeleted, cancellationToken);
        var totalOrdersCount = await db.Orders
            .AsNoTracking()
            .CountAsync(o => o.OrderStatus != OrderStatus.Cancelled && o.OrderStatus != OrderStatus.Returned, cancellationToken);
        var gmv = await db.Orders
            .AsNoTracking()
            .Where(o => o.OrderStatus != OrderStatus.Cancelled && o.OrderStatus != OrderStatus.Returned)
            .SumAsync(o => (decimal?)o.TotalPrice, cancellationToken) ?? 0m;
        var pendingVerificationsCount = await db.Users
            .AsNoTracking()
            .CountAsync(u => u.VerificationStatus == VerificationStatus.Pending, cancellationToken);
        var pendingReportsCount = await db.Reports
            .AsNoTracking()
            .CountAsync(r => r.Status == ReportStatus.Pending || r.Status == ReportStatus.InReview, cancellationToken);

        var settings = await db.PlatformSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == SingletonSettingsId, cancellationToken);
        var commissionPercent = settings?.CommissionPercentage ?? 5.0m;

        return new PlatformAnalyticsResponse
        {
            TotalUsersCount = totalUsersCount,
            TotalVerifiedCompaniesCount = totalVerifiedCompaniesCount,
            TotalActiveProductsCount = totalActiveProductsCount,
            TotalOrdersCount = totalOrdersCount,
            GrossMerchandiseVolumeUah = gmv,
            PlatformCommissionRevenueUah = Math.Round(gmv * (commissionPercent / 100m), 2),
            PendingVerificationsCount = pendingVerificationsCount,
            PendingReportsCount = pendingReportsCount
        };
    }

    /// <summary>
    /// Retrieves paginated entries from the immutable administrative audit log.
    /// </summary>
    public async Task<PagedResponse<AuditLogEntryDto>> GetAuditLogsAsync(
        PaginationQuery query,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var logsQuery = db.AuditLogs.AsNoTracking();
        var totalCount = await logsQuery.CountAsync(cancellationToken);

        var items = await logsQuery
            .OrderByDescending(a => a.OccurredAt)
            .ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AuditLogEntryDto
            {
                Id = a.Id,
                ActorUserId = a.ActorUserId,
                ActorEmail = a.ActorEmail,
                Action = a.Action,
                TargetEntityType = a.TargetEntityType,
                TargetEntityId = a.TargetEntityId,
                Details = a.Details,
                OccurredAt = new DateTimeOffset(DateTime.SpecifyKind(a.OccurredAt, DateTimeKind.Utc))
            })
            .ToListAsync(cancellationToken);

        return new PagedResponse<AuditLogEntryDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    private void EnsureAdmin()
    {
        if (!currentUser.IsAuthenticated)
        {
            throw new UnauthorizedException();
        }

        if (!currentUser.IsAdmin)
        {
            throw new ForbiddenException("Platform administrator privileges are required.", "ADMIN_ROLE_REQUIRED");
        }
    }

    private async Task WriteAuditLogAsync(
        string action,
        string targetEntityType,
        string targetEntityId,
        string details,
        CancellationToken cancellationToken)
    {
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
            Action = action,
            TargetEntityType = targetEntityType,
            TargetEntityId = targetEntityId,
            Details = details,
            OccurredAt = DateTime.UtcNow
        });
    }

    private static AdminUserSummaryDto MapToAdminUserSummary(ApplicationUser user, int activeListingsCount) => new()
    {
        Id = user.Id,
        Email = user.Email ?? string.Empty,
        FullName = user.FullName,
        CompanyName = user.CompanyName,
        Role = MapIdToRole(user.RoleId),
        AccountStatus = ResolveAccountStatus(user),
        VerificationStatus = user.VerificationStatus,
        ActiveListingsCount = activeListingsCount,
        CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(user.CreatedAt, DateTimeKind.Utc))
    };

    private static UserRole MapIdToRole(int roleId) => roleId switch
    {
        1 => UserRole.Admin,
        2 => UserRole.Company,
        4 => UserRole.Guest,
        _ => UserRole.User
    };

    private static int MapRoleToId(UserRole role) => role switch
    {
        UserRole.Admin => 1,
        UserRole.Company => 2,
        UserRole.Guest => 4,
        _ => 3
    };

    private static AccountStatus ResolveAccountStatus(ApplicationUser user)
    {
        if (user.AccountStatus == AccountStatus.TemporarilyBlocked)
        {
            return user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow
                ? AccountStatus.TemporarilyBlocked
                : AccountStatus.Active;
        }

        if (user.AccountStatus != AccountStatus.Active)
        {
            return user.AccountStatus;
        }

        if (user.LockoutEnabled && user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow)
        {
            return user.LockoutEnd.Value >= DateTimeOffset.MaxValue.AddYears(-1)
                ? AccountStatus.PermanentlyBlocked
                : AccountStatus.TemporarilyBlocked;
        }

        return AccountStatus.Active;
    }

    private async Task<PlatformSetting> GetOrCreatePlatformSettingsAsync(CancellationToken cancellationToken)
    {
        var entity = await db.PlatformSettings
            .FirstOrDefaultAsync(s => s.Id == SingletonSettingsId, cancellationToken);

        if (entity is null)
        {
            entity = new PlatformSetting
            {
                Id = SingletonSettingsId,
                DefaultUserActiveListingsLimit = CatalogService.DefaultUserListingLimit,
                VerifiedFopActiveListingsLimit = CatalogService.VerifiedFopListingLimit,
                CommissionPercentage = 5.0m,
                EnabledDeliveryMethods = "Courier,PostOffice,Pickup",
                EnabledPaymentMethods = "TestCard,CashOnDelivery",
                UpdatedAt = DateTime.UtcNow
            };
            db.PlatformSettings.Add(entity);
            await db.SaveChangesAsync(cancellationToken);
        }

        return entity;
    }

    private static PlatformSettingsDto MapToPlatformSettingsDto(PlatformSetting entity) => new()
    {
        DefaultUserActiveListingsLimit = entity.DefaultUserActiveListingsLimit,
        VerifiedFopActiveListingsLimit = entity.VerifiedFopActiveListingsLimit,
        CommissionPercentage = entity.CommissionPercentage,
        EnabledDeliveryMethods = ParseEnumList<DeliveryMethod>(entity.EnabledDeliveryMethods),
        EnabledPaymentMethods = ParseEnumList<PaymentMethod>(entity.EnabledPaymentMethods)
    };

    private static string SerializeEnumList<TEnum>(IReadOnlyList<TEnum>? values) where TEnum : struct, Enum
        => values is { Count: > 0 }
            ? string.Join(',', values.Distinct().Select(v => v.ToString()))
            : string.Empty;

    private static IReadOnlyList<TEnum> ParseEnumList<TEnum>(string? raw) where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        var result = new List<TEnum>();
        foreach (var token in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Enum.TryParse<TEnum>(token, ignoreCase: true, out var parsed) && !result.Contains(parsed))
            {
                result.Add(parsed);
            }
        }

        return result;
    }
}
