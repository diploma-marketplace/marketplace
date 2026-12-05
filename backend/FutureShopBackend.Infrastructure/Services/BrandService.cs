using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FutureShopBackend.Infrastructure.Services;

/// <summary>
/// Implements catalog brand retrieval and administrator-only brand CRUD with audit logging.
/// </summary>
public sealed class BrandService(
    AppDbContext db,
    ICurrentUserService currentUser) : IBrandService
{
    /// <summary>
    /// Retrieves all brands available in the catalog ordered alphabetically by name.
    /// </summary>
    public async Task<IReadOnlyList<BrandDto>> GetBrandsAsync(CancellationToken cancellationToken = default)
    {
        return await db.Brands
            .AsNoTracking()
            .OrderBy(b => b.Name)
            .Select(b => new BrandDto
            {
                Id = b.Id,
                Name = b.Name,
                Slug = b.Slug,
                LogoUrl = b.LogoUrl
            })
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Retrieves a single brand by its identifier.
    /// </summary>
    public async Task<BrandDto> GetBrandByIdAsync(int brandId, CancellationToken cancellationToken = default)
    {
        var brand = await db.Brands
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == brandId, cancellationToken)
            ?? throw new NotFoundException($"Brand with ID {brandId} was not found.");

        return MapToDto(brand);
    }

    /// <summary>
    /// Creates a new catalog brand (Admin only) and records the action in the audit log.
    /// </summary>
    public async Task<BrandDto> CreateBrandAsync(
        UpsertBrandRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();

        var name = request.Name.Trim();
        var slug = request.Slug.Trim().ToLowerInvariant();
        var logoUrl = string.IsNullOrWhiteSpace(request.LogoUrl) ? null : request.LogoUrl.Trim();

        if (await db.Brands.AnyAsync(b => b.Slug == slug, cancellationToken))
        {
            throw new ConflictException($"Brand with slug '{slug}' already exists.", "BRAND_SLUG_TAKEN");
        }

        var brand = new Brand
        {
            Name = name,
            Slug = slug,
            LogoUrl = logoUrl
        };

        db.Brands.Add(brand);
        await db.SaveChangesAsync(cancellationToken);

        await WriteAuditLogAsync(
            action: "CreateBrand",
            targetId: brand.Id.ToString(),
            details: $"Created brand '{brand.Name}' (slug: '{brand.Slug}').",
            cancellationToken);

        return MapToDto(brand);
    }

    /// <summary>
    /// Updates an existing catalog brand (Admin only) and records the action in the audit log.
    /// </summary>
    public async Task<BrandDto> UpdateBrandAsync(
        int brandId,
        UpsertBrandRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();

        var brand = await db.Brands
            .FirstOrDefaultAsync(b => b.Id == brandId, cancellationToken)
            ?? throw new NotFoundException($"Brand with ID {brandId} was not found.");

        var name = request.Name.Trim();
        var slug = request.Slug.Trim().ToLowerInvariant();
        var logoUrl = string.IsNullOrWhiteSpace(request.LogoUrl) ? null : request.LogoUrl.Trim();

        if (await db.Brands.AnyAsync(b => b.Slug == slug && b.Id != brandId, cancellationToken))
        {
            throw new ConflictException($"Brand with slug '{slug}' already exists.", "BRAND_SLUG_TAKEN");
        }

        var previousName = brand.Name;
        brand.Name = name;
        brand.Slug = slug;
        brand.LogoUrl = logoUrl;

        await WriteAuditLogAsync(
            action: "UpdateBrand",
            targetId: brand.Id.ToString(),
            details: $"Updated brand from '{previousName}' to '{brand.Name}' (slug: '{brand.Slug}').",
            cancellationToken,
            saveImmediately: false);

        await db.SaveChangesAsync(cancellationToken);

        return MapToDto(brand);
    }

    /// <summary>
    /// Deletes a catalog brand (Admin only), detaches it from associated products, and logs the action.
    /// </summary>
    public async Task DeleteBrandAsync(int brandId, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();

        var brand = await db.Brands
            .FirstOrDefaultAsync(b => b.Id == brandId, cancellationToken)
            ?? throw new NotFoundException($"Brand with ID {brandId} was not found.");

        // Explicitly detach products referencing this brand (consistent across both PostgreSQL and InMemory providers)
        var linkedProducts = await db.Products
            .Where(p => p.BrandId == brandId)
            .ToListAsync(cancellationToken);

        foreach (var product in linkedProducts)
        {
            product.BrandId = null;
        }

        var deletedName = brand.Name;
        db.Brands.Remove(brand);

        await WriteAuditLogAsync(
            action: "DeleteBrand",
            targetId: brandId.ToString(),
            details: $"Deleted brand '{deletedName}'.",
            cancellationToken,
            saveImmediately: false);

        await db.SaveChangesAsync(cancellationToken);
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
        string targetId,
        string details,
        CancellationToken cancellationToken,
        bool saveImmediately = true)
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
            TargetEntityType = nameof(Brand),
            TargetEntityId = targetId,
            Details = details,
            OccurredAt = DateTime.UtcNow
        });

        if (saveImmediately)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static BrandDto MapToDto(Brand brand) => new()
    {
        Id = brand.Id,
        Name = brand.Name,
        Slug = brand.Slug,
        LogoUrl = brand.LogoUrl
    };
}
