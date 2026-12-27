using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FutureShopBackend.Infrastructure.Services;

/// <summary>
/// Shared internal helpers for role mapping, account status resolution, seller display/slug formatting,
/// listing quotas, authorization guards, and audit logging across infrastructure services.
/// </summary>
internal static class ServiceHelpers
{
    public const int SingletonPlatformSettingsId = 1;
    public const int DefaultUserListingLimit = 20;
    public const int VerifiedFopListingLimit = 200;
    public const int CompanyListingLimit = 10000;

    public static int RequireAuthenticatedUserId(ICurrentUserService currentUser)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is null)
        {
            throw new UnauthorizedException();
        }

        return currentUser.UserId.Value;
    }

    public static void EnsureAdmin(ICurrentUserService currentUser)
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

    /// <summary>
    /// Blocks sensitive account actions until the user has confirmed their email address.
    /// Platform administrators are exempt.
    /// </summary>
    public static void EnsureEmailConfirmed(ApplicationUser user)
    {
        if (user.RoleId != 1 && !user.EmailConfirmed)
        {
            throw new ForbiddenException(
                "Please confirm your email address before performing this action.",
                "EMAIL_NOT_VERIFIED");
        }
    }

    public static UserRole MapIdToRole(int roleId) => roleId switch
    {
        1 => UserRole.Admin,
        2 => UserRole.Company,
        4 => UserRole.Guest,
        _ => UserRole.User
    };

    public static int MapRoleToId(UserRole role) => role switch
    {
        UserRole.Admin => 1,
        UserRole.Company => 2,
        UserRole.Guest => 4,
        _ => 3
    };

    public static AccountStatus ResolveAccountStatus(ApplicationUser user)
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

    public static string ResolveSellerDisplayName(
        bool isMarketplace,
        int sellerRoleId,
        string? companyName,
        string fullName)
    {
        if (isMarketplace || sellerRoleId == 1)
        {
            return !string.IsNullOrWhiteSpace(companyName) ? companyName : "Future Market";
        }

        return !string.IsNullOrWhiteSpace(companyName) ? companyName : fullName;
    }

    public static SellerType ResolveSellerType(bool isMarketplace, int sellerRoleId, SellerType? sellerType)
    {
        if (isMarketplace || sellerRoleId == 1)
        {
            return SellerType.Marketplace;
        }

        if (sellerType.HasValue)
        {
            return sellerType.Value;
        }

        return sellerRoleId == 2 ? SellerType.Company : SellerType.Individual;
    }

    public static string GenerateSlug(string title, int id)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return $"product-{id}";
        }

        var normalized = new string(title
            .Trim()
            .ToLowerInvariant()
            .Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')
            .ToArray());

        while (normalized.Contains("--", StringComparison.Ordinal))
        {
            normalized = normalized.Replace("--", "-", StringComparison.Ordinal);
        }

        return $"{normalized.Trim('-')}-{id}";
    }

    public static async Task<(int DefaultUserLimit, int VerifiedFopLimit)> GetListingLimitsAsync(
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var settings = await db.PlatformSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == SingletonPlatformSettingsId, cancellationToken);

        return settings is not null
            ? (settings.DefaultUserActiveListingsLimit, settings.VerifiedFopActiveListingsLimit)
            : (DefaultUserListingLimit, VerifiedFopListingLimit);
    }

    public static async Task WriteAuditLogAsync(
        AppDbContext db,
        ICurrentUserService currentUser,
        string action,
        string targetEntityType,
        string targetEntityId,
        string details,
        CancellationToken cancellationToken,
        bool saveImmediately = false)
    {
        var actorUserId = currentUser.UserId ?? 0;
        if (actorUserId <= 0)
        {
            return;
        }

        var actorEmail = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == actorUserId)
            .Select(u => u.Email)
            .FirstOrDefaultAsync(cancellationToken);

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

        if (saveImmediately)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
