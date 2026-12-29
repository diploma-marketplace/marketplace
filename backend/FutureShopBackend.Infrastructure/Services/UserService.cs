using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.DTO.Users;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Application.Validation;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FutureShopBackend.Infrastructure.Services;

/// <summary>
/// Implements private user profile management, password updates, FOP/Company verification submission,
/// seller analytics, and public seller profile queries without exposing private account data.
/// </summary>
public sealed class UserService(
    AppDbContext db,
    UserManager<ApplicationUser> userManager,
    ICurrentUserService currentUser) : IUserService, ISellerService
{
    /// <summary>
    /// Retrieves the full private profile of the currently authenticated user or company.
    /// </summary>
    public async Task<UserProfileResponse> GetMyProfileAsync(CancellationToken cancellationToken = default)
    {
        var userId = ServiceHelpers.RequireAuthenticatedUserId(currentUser);
        currentUser.EnsureOwner(userId);

        // Project user profile and aggregated counts in a single database query to avoid N+1 roundtrips.
        var profileData = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                User = u,
                ReviewsCount = db.Reviews.Count(r =>
                    r.SellerId == u.Id || (r.Product != null && r.Product.SellerId == u.Id)),
                ActiveListingsCount = db.Products.Count(p =>
                    p.SellerId == u.Id && !p.IsDeleted)
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new UnauthorizedException();

        var user = profileData.User;
        var role = ServiceHelpers.MapIdToRole(user.RoleId);
        var (defaultUserLimit, verifiedFopLimit) = await ServiceHelpers.GetListingLimitsAsync(db, cancellationToken);

        return new UserProfileResponse
        {
            Id = user.Id,
            Email = user.Email ?? string.Empty,
            IsEmailVerified = user.EmailConfirmed,
            FullName = user.FullName,
            PhoneNumber = user.PhoneNumber,
            IsPhoneVerified = user.PhoneNumberConfirmed,
            AvatarUrl = user.AvatarUrl,
            Role = role,
            AccountStatus = ServiceHelpers.ResolveAccountStatus(user),
            VerificationStatus = user.VerificationStatus,
            IsSoleProprietor = user.SellerType == SellerType.FOP,
            CompanyName = user.CompanyName,
            TaxRegistrationCode = user.TaxIdentificationCode,
            Address = user.Address,
            WebsiteUrl = user.WebsiteUrl,
            SocialLinks = BuildSocialLinks(user.TelegramUrl, user.InstagramUrl, user.FacebookUrl),
            Rating = (double)user.Rating,
            ReviewsCount = profileData.ReviewsCount,
            ActiveListingsCount = profileData.ActiveListingsCount,
            MaxActiveListingsLimit = ResolveListingLimit(role, user.SellerType, user.VerificationStatus, defaultUserLimit, verifiedFopLimit),
            PreferredLanguage = user.PreferredLanguage,
            PreferredTheme = user.PreferredTheme,
            CreatedAt = ToUtcOffset(user.CreatedAt)
        };
    }

    /// <summary>
    /// Updates the authenticated user's profile details (full name, phone, avatar, password, company info, social links, and UI preferences).
    /// </summary>
    public async Task<UserProfileResponse> UpdateMyProfileAsync(
        UpdateProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();
        currentUser.EnsureOwner(userId);

        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new UnauthorizedException();

        // Support changing the password directly through PUT /api/profile/me when NewPassword is supplied.
        if (!string.IsNullOrWhiteSpace(request.NewPassword))
        {
            if (string.IsNullOrWhiteSpace(request.CurrentPassword))
            {
                throw new BadRequestException(
                    "Current password is required when setting a new password.",
                    "CURRENT_PASSWORD_REQUIRED");
            }

            var complexityErrors = AuthSecurityHelpers.ValidatePasswordComplexity(request.NewPassword);
            if (complexityErrors.Count > 0)
            {
                throw new BadRequestException(
                    "Password does not meet security requirements.",
                    "VALIDATION_ERROR",
                    new Dictionary<string, string[]> { ["password"] = complexityErrors.ToArray() });
            }

            var passwordResult = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
            if (!passwordResult.Succeeded)
            {
                throw new BadRequestException(
                    "Password update failed.",
                    "VALIDATION_ERROR",
                    new Dictionary<string, string[]>
                    {
                        ["password"] = passwordResult.Errors.Select(e => e.Description).ToArray()
                    });
            }

            // Rotate security stamp so all other active sessions for this user are revoked immediately.
            await userManager.UpdateSecurityStampAsync(user);
        }

        user.FullName = request.FullName.Trim();
        user.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
        user.AvatarUrl = string.IsNullOrWhiteSpace(request.AvatarUrl) ? null : request.AvatarUrl.Trim();

        if (request.CompanyName is not null)
        {
            user.CompanyName = string.IsNullOrWhiteSpace(request.CompanyName) ? null : request.CompanyName.Trim();
        }

        if (request.Address is not null)
        {
            user.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        }

        if (request.WebsiteUrl is not null)
        {
            user.WebsiteUrl = string.IsNullOrWhiteSpace(request.WebsiteUrl) ? null : request.WebsiteUrl.Trim();
        }

        if (request.SocialLinks is not null)
        {
            user.TelegramUrl = string.IsNullOrWhiteSpace(request.SocialLinks.Telegram) ? null : request.SocialLinks.Telegram.Trim();
            user.InstagramUrl = string.IsNullOrWhiteSpace(request.SocialLinks.Instagram) ? null : request.SocialLinks.Instagram.Trim();
            user.FacebookUrl = string.IsNullOrWhiteSpace(request.SocialLinks.Facebook) ? null : request.SocialLinks.Facebook.Trim();
        }

        user.PreferredLanguage = request.PreferredLanguage;
        user.PreferredTheme = request.PreferredTheme;

        var updateResult = await userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            throw new BadRequestException(
                "Failed to update user profile.",
                "PROFILE_UPDATE_FAILED",
                new Dictionary<string, string[]>
                {
                    ["profile"] = updateResult.Errors.Select(e => e.Description).ToArray()
                });
        }

        return await GetMyProfileAsync(cancellationToken);
    }

    /// <summary>
    /// Changes the password of the currently authenticated user account.
    /// </summary>
    public async Task<MessageResponse> ChangePasswordAsync(
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();
        currentUser.EnsureOwner(userId);

        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new UnauthorizedException();

        var complexityErrors = AuthSecurityHelpers.ValidatePasswordComplexity(request.NewPassword);
        if (complexityErrors.Count > 0)
        {
            throw new BadRequestException(
                "Password does not meet security requirements.",
                "VALIDATION_ERROR",
                new Dictionary<string, string[]> { ["newPassword"] = complexityErrors.ToArray() });
        }

        var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            throw new BadRequestException(
                "Password change failed.",
                "VALIDATION_ERROR",
                new Dictionary<string, string[]>
                {
                    ["password"] = result.Errors.Select(e => e.Description).ToArray()
                });
        }

        // Rotate security stamp so all other active sessions are invalidated immediately.
        await userManager.UpdateSecurityStampAsync(user);

        return new MessageResponse { Message = "Password changed successfully." };
    }

    /// <summary>
    /// Submits EDRPOU (for Company) or RNOKPP (for FOP) verification data for moderator review.
    /// </summary>
    public async Task<SellerVerificationResponse> SubmitVerificationAsync(
        SubmitSellerVerificationRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();
        currentUser.EnsureOwner(userId);

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new UnauthorizedException();

        ServiceHelpers.EnsureEmailConfirmed(user);

        if (user.VerificationStatus == VerificationStatus.Pending)
        {
            throw new ConflictException(
                "Verification request is already pending review.",
                "VERIFICATION_ALREADY_PENDING");
        }

        // Determine whether the seller is registering as a FOP (sole proprietor) or Company.
        // Accounts with RoleId 2 are Company accounts; accounts with RoleId 3 verify as FOP.
        var sellerType = user.RoleId == 2
            ? SellerType.Company
            : SellerType.FOP;

        var taxCode = request.TaxIdentificationCode.Trim();
        if (sellerType == SellerType.FOP)
        {
            if (!TaxCodeValidator.IsValidRnokpp(taxCode))
            {
                throw new BadRequestException(
                    "RNOKPP for FOP must be a valid 10-digit code.",
                    "INVALID_TAX_CODE");
            }
        }
        else if (!TaxCodeValidator.IsValidEdrpou(taxCode))
        {
            throw new BadRequestException(
                "EDRPOU for Company must be a valid 8-digit code.",
                "INVALID_TAX_CODE");
        }

        if (string.IsNullOrWhiteSpace(request.LegalEntityName))
        {
            throw new BadRequestException(
                "Legal entity or FOP name is required.",
                "LEGAL_ENTITY_NAME_REQUIRED");
        }

        if (string.IsNullOrWhiteSpace(request.LegalAddress))
        {
            throw new BadRequestException(
                "Legal address is required.",
                "LEGAL_ADDRESS_REQUIRED");
        }

        if (string.IsNullOrWhiteSpace(request.BankIban))
        {
            throw new BadRequestException(
                "IBAN bank account is required.",
                "BANK_IBAN_REQUIRED");
        }

        var submittedAt = DateTime.UtcNow;
        var legalEntityName = request.LegalEntityName.Trim();
        var legalAddress = request.LegalAddress.Trim();
        var bankIban = request.BankIban.Replace(" ", string.Empty).Trim().ToUpperInvariant();

        user.SellerType = sellerType;
        user.TaxIdentificationCode = taxCode;
        user.CompanyName = legalEntityName;
        user.Address = legalAddress;
        user.BankIban = bankIban;

        user.VerificationStatus = VerificationStatus.Pending;
        user.VerificationSubmittedAt = submittedAt;

        var verificationRequest = new SellerVerificationRequest
        {
            UserId = user.Id,
            SellerType = sellerType,
            LegalEntityName = legalEntityName,
            TaxIdentificationCode = taxCode,
            LegalAddress = legalAddress,
            BankIban = bankIban,
            Status = VerificationStatus.Pending,
            SubmittedAt = submittedAt
        };
        db.SellerVerificationRequests.Add(verificationRequest);

        await db.SaveChangesAsync(cancellationToken);

        return new SellerVerificationResponse
        {
            VerificationId = verificationRequest.Id,
            UserId = user.Id,
            LegalEntityName = legalEntityName,
            TaxIdentificationCode = taxCode,
            LegalAddress = legalAddress,
            BankIban = bankIban,
            Status = verificationRequest.Status,
            SubmittedAt = ToUtcOffset(verificationRequest.SubmittedAt)
        };
    }

    /// <summary>
    /// Retrieves the public profile of a seller (excludes private data such as tax codes, IBAN, and personal addresses).
    /// </summary>
    public async Task<PublicSellerProfileResponse> GetSellerProfileAsync(
        int sellerId,
        CancellationToken cancellationToken = default)
    {
        if (sellerId <= 0)
        {
            throw new BadRequestException("Seller ID must be a positive integer.", "INVALID_SELLER_ID");
        }

        // Load public seller metadata and counts in a single projection query without N+1.
        var sellerData = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == sellerId)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.CompanyName,
                u.AvatarUrl,
                u.RoleId,
                u.SellerType,
                u.VerificationStatus,
                u.Rating,
                u.Email,
                u.PhoneNumber,
                u.WebsiteUrl,
                u.TelegramUrl,
                u.InstagramUrl,
                u.FacebookUrl,
                u.CreatedAt,
                ReviewsCount = db.Reviews.Count(r =>
                    r.SellerId == u.Id || (r.Product != null && r.Product.SellerId == u.Id)),
                ActiveProductsCount = db.Products.Count(p =>
                    p.SellerId == u.Id && !p.IsDeleted)
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Seller with ID {sellerId} was not found.");

        var role = ServiceHelpers.MapIdToRole(sellerData.RoleId);
        var resolvedSellerType = ServiceHelpers.ResolveSellerType(sellerData.RoleId == 1, sellerData.RoleId, sellerData.SellerType);
        var isVerified = sellerData.VerificationStatus == VerificationStatus.Approved || sellerData.RoleId == 1;
        var displayName = ServiceHelpers.ResolveSellerDisplayName(sellerData.RoleId == 1, sellerData.RoleId, sellerData.CompanyName, sellerData.FullName);

        // Fetch active products listed by this seller in a single query with primary image and category name.
        var rawProducts = await db.Products
            .AsNoTracking()
            .Where(p => p.SellerId == sellerId && !p.IsDeleted)
            .OrderByDescending(p => p.CreatedAt)
            .Take(20)
            .Select(p => new
            {
                p.Id,
                p.Title,
                PrimaryImageUrl = p.Images
                    .OrderBy(i => i.SortOrder)
                    .Select(i => i.FilePath)
                    .FirstOrDefault(),
                p.Price,
                p.Condition,
                p.IsMarketplace,
                p.StockQuantity,
                p.Rating,
                p.ReviewsCount,
                p.CategoryId,
                CategoryName = p.Category.Name
            })
            .ToListAsync(cancellationToken);

        var sellerProducts = rawProducts.Select(p => new ProductCardDto
        {
            Id = p.Id,
            Title = p.Title,
            Slug = ServiceHelpers.GenerateSlug(p.Title, p.Id),
            PrimaryImageUrl = p.PrimaryImageUrl,
            PriceUah = p.Price,
            Condition = p.Condition,
            IsMarketplace = p.IsMarketplace || sellerData.RoleId == 1,
            IsInStock = p.StockQuantity > 0,
            StockQuantity = p.StockQuantity,
            Rating = (double)p.Rating,
            ReviewsCount = p.ReviewsCount,
            CategoryId = p.CategoryId,
            CategoryName = p.CategoryName,
            Seller = new ProductSellerSummaryDto
            {
                Id = sellerData.Id,
                DisplayName = displayName,
                SellerType = resolvedSellerType,
                IsVerifiedSeller = isVerified,
                Rating = (double)sellerData.Rating,
                ReviewsCount = sellerData.ReviewsCount
            }
        }).ToList();

        return new PublicSellerProfileResponse
        {
            Id = sellerData.Id,
            DisplayName = displayName,
            CompanyName = sellerData.CompanyName,
            AvatarUrl = sellerData.AvatarUrl,
            Role = role,
            SellerType = resolvedSellerType,
            IsVerifiedSeller = isVerified,
            IsSoleProprietor = sellerData.SellerType == SellerType.FOP,
            Rating = (double)sellerData.Rating,
            ReviewsCount = sellerData.ReviewsCount,
            ContactEmail = sellerData.Email,
            ContactPhone = sellerData.PhoneNumber,
            WebsiteUrl = sellerData.WebsiteUrl,
            SocialLinks = BuildSocialLinks(sellerData.TelegramUrl, sellerData.InstagramUrl, sellerData.FacebookUrl),
            ActiveProductsCount = sellerData.ActiveProductsCount,
            Products = sellerProducts,
            JoinedAt = ToUtcOffset(sellerData.CreatedAt)
        };
    }

    /// <summary>
    /// Retrieves real seller analytics scoped strictly to the caller's role.
    /// User/FOP accounts receive Basic listing statistics (real views and wishlist counts per listing).
    /// Company and Admin accounts additionally receive Extended analytics (sales, revenue by period, conversion, and popular products).
    /// </summary>
    public async Task<SellerAnalyticsResponse> GetMySellerAnalyticsAsync(
        AnalyticsPeriod period = AnalyticsPeriod.Month,
        int topLimit = 5,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();
        currentUser.EnsureOwner(userId);

        var clampedTopLimit = Math.Clamp(topLimit, 1, 20);

        var seller = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.Id, u.RoleId, u.Rating })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new UnauthorizedException();

        var sellerProducts = await db.Products
            .AsNoTracking()
            .Where(p => p.SellerId == userId && !p.IsDeleted)
            .Select(p => new
            {
                p.Id,
                p.Title,
                PrimaryImageUrl = p.Images
                    .OrderBy(i => i.SortOrder)
                    .Select(i => i.FilePath)
                    .FirstOrDefault(),
                p.Price,
                p.ViewsCount,
                WishlistAdditionsCount = db.Wishlists.Count(w => w.ProductId == p.Id)
            })
            .ToListAsync(cancellationToken);

        var activeListingsCount = sellerProducts.Count;
        var totalProductViews = sellerProducts.Sum(p => p.ViewsCount);
        var totalWishlistAdditions = sellerProducts.Sum(p => p.WishlistAdditionsCount);

        var listingStats = sellerProducts
            .OrderByDescending(p => p.ViewsCount)
            .ThenByDescending(p => p.WishlistAdditionsCount)
            .ThenBy(p => p.Id)
            .Select(p => new SellerProductBasicStatsDto
            {
                ProductId = p.Id,
                Title = p.Title,
                PrimaryImageUrl = p.PrimaryImageUrl,
                PriceUah = p.Price,
                ViewsCount = p.ViewsCount,
                WishlistAdditionsCount = p.WishlistAdditionsCount
            })
            .ToList();

        // Extended analytics are strictly restricted to Company (RoleId 2) and Admin (RoleId 1) sellers.
        var isExtended = seller.RoleId is 1 or 2;
        if (!isExtended)
        {
            return new SellerAnalyticsResponse
            {
                AnalyticsTier = SellerAnalyticsTier.Basic,
                IsExtendedAnalytics = false,
                ActiveListingsCount = activeListingsCount,
                TotalProductViews = totalProductViews,
                TotalWishlistAdditions = totalWishlistAdditions,
                AverageRating = (double)seller.Rating,
                ListingStats = listingStats
            };
        }

        // Exclude cancelled and returned orders at both OrderItem and Order level.
        var validSales = await db.OrderItems
            .AsNoTracking()
            .Where(oi => oi.SellerId == userId
                && oi.OrderStatus != OrderStatus.Cancelled
                && oi.OrderStatus != OrderStatus.Returned
                && oi.Order.OrderStatus != OrderStatus.Cancelled
                && oi.Order.OrderStatus != OrderStatus.Returned)
            .Select(oi => new SellerSaleRecord(
                oi.OrderId,
                oi.ProductId,
                oi.Quantity,
                oi.PriceAtPurchase,
                oi.Order.CreatedAt))
            .ToListAsync(cancellationToken);

        var totalOrdersCount = validSales.Select(s => s.OrderId).Distinct().Count();
        var totalUnitsSold = validSales.Sum(s => s.Quantity);
        var totalRevenueUah = validSales.Sum(s => s.PriceAtPurchase * s.Quantity);
        var conversionRatePercent = totalProductViews > 0
            ? Math.Round((decimal)totalOrdersCount / totalProductViews * 100m, 2)
            : 0m;

        var nowUtc = DateTime.UtcNow;
        var revenueByPeriod = BuildRevenueByPeriod(validSales, period, nowUtc);

        var salesByProductId = validSales
            .GroupBy(s => s.ProductId)
            .ToDictionary(
                g => g.Key,
                g => (
                    OrdersCount: g.Select(x => x.OrderId).Distinct().Count(),
                    UnitsSold: g.Sum(x => x.Quantity),
                    RevenueUah: g.Sum(x => x.PriceAtPurchase * x.Quantity)));

        var productPerformance = sellerProducts
            .Select(p =>
            {
                salesByProductId.TryGetValue(p.Id, out var perf);
                var productConversion = p.ViewsCount > 0
                    ? Math.Round((decimal)perf.OrdersCount / p.ViewsCount * 100m, 2)
                    : 0m;

                return new SellerPopularProductDto
                {
                    ProductId = p.Id,
                    Title = p.Title,
                    PrimaryImageUrl = p.PrimaryImageUrl,
                    PriceUah = p.Price,
                    ViewsCount = p.ViewsCount,
                    WishlistAdditionsCount = p.WishlistAdditionsCount,
                    OrdersCount = perf.OrdersCount,
                    UnitsSold = perf.UnitsSold,
                    RevenueUah = perf.RevenueUah,
                    ConversionRatePercent = productConversion
                };
            })
            .ToList();

        var topProductsBySales = productPerformance
            .OrderByDescending(p => p.UnitsSold)
            .ThenByDescending(p => p.OrdersCount)
            .ThenByDescending(p => p.RevenueUah)
            .ThenByDescending(p => p.ViewsCount)
            .ThenBy(p => p.ProductId)
            .Take(clampedTopLimit)
            .ToList();

        var topProductsByViews = productPerformance
            .OrderByDescending(p => p.ViewsCount)
            .ThenByDescending(p => p.WishlistAdditionsCount)
            .ThenByDescending(p => p.UnitsSold)
            .ThenBy(p => p.ProductId)
            .Take(clampedTopLimit)
            .ToList();

        return new SellerAnalyticsResponse
        {
            AnalyticsTier = SellerAnalyticsTier.Extended,
            IsExtendedAnalytics = true,
            ActiveListingsCount = activeListingsCount,
            TotalProductViews = totalProductViews,
            TotalWishlistAdditions = totalWishlistAdditions,
            AverageRating = (double)seller.Rating,
            ListingStats = listingStats,
            CompletedOrdersCount = totalOrdersCount,
            TotalUnitsSold = totalUnitsSold,
            ConversionRatePercent = conversionRatePercent,
            TotalRevenueUah = totalRevenueUah,
            RevenueByPeriod = revenueByPeriod,
            TopProductsBySales = topProductsBySales,
            TopProductsByViews = topProductsByViews
        };
    }

    /// <summary>
    /// Retrieves extended seller analytics strictly for Company and Admin accounts.
    /// Returns 403 Forbidden for User/FOP accounts.
    /// </summary>
    public async Task<SellerAnalyticsResponse> GetMyExtendedSellerAnalyticsAsync(
        AnalyticsPeriod period = AnalyticsPeriod.Month,
        int topLimit = 5,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();
        var roleId = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.RoleId)
            .FirstOrDefaultAsync(cancellationToken);

        if (roleId == 0)
        {
            throw new UnauthorizedException();
        }

        if (roleId is not (1 or 2))
        {
            throw new ForbiddenException(
                "Extended seller analytics are available only for Company accounts.",
                "EXTENDED_ANALYTICS_COMPANY_ONLY");
        }

        return await GetMySellerAnalyticsAsync(period, topLimit, cancellationToken);
    }

    private sealed record SellerSaleRecord(
        int OrderId,
        int ProductId,
        int Quantity,
        decimal PriceAtPurchase,
        DateTime OrderCreatedAt);

    private static SellerRevenueByPeriodDto BuildRevenueByPeriod(
        IReadOnlyList<SellerSaleRecord> validSales,
        AnalyticsPeriod selectedPeriod,
        DateTime nowUtc)
    {
        var dayCutoff = nowUtc.AddDays(-1);
        var weekCutoff = nowUtc.AddDays(-7);
        var monthCutoff = nowUtc.AddDays(-30);

        var daySales = validSales.Where(s => s.OrderCreatedAt >= dayCutoff).ToList();
        var weekSales = validSales.Where(s => s.OrderCreatedAt >= weekCutoff).ToList();
        var monthSales = validSales.Where(s => s.OrderCreatedAt >= monthCutoff).ToList();

        var dayRevenue = daySales.Sum(s => s.PriceAtPurchase * s.Quantity);
        var weekRevenue = weekSales.Sum(s => s.PriceAtPurchase * s.Quantity);
        var monthRevenue = monthSales.Sum(s => s.PriceAtPurchase * s.Quantity);

        var selectedSales = selectedPeriod switch
        {
            AnalyticsPeriod.Day => daySales,
            AnalyticsPeriod.Week => weekSales,
            _ => monthSales
        };

        var timeline = selectedPeriod == AnalyticsPeriod.Day
            ? selectedSales
                .GroupBy(s => new DateTime(s.OrderCreatedAt.Year, s.OrderCreatedAt.Month, s.OrderCreatedAt.Day, s.OrderCreatedAt.Hour, 0, 0, DateTimeKind.Utc))
                .OrderBy(g => g.Key)
                .Select(g => new RevenuePeriodPointDto
                {
                    PeriodStart = new DateTimeOffset(g.Key, TimeSpan.Zero),
                    Label = g.Key.ToString("yyyy-MM-dd HH:00"),
                    RevenueUah = g.Sum(x => x.PriceAtPurchase * x.Quantity),
                    OrdersCount = g.Select(x => x.OrderId).Distinct().Count(),
                    UnitsSold = g.Sum(x => x.Quantity)
                })
                .ToList()
            : selectedSales
                .GroupBy(s => new DateTime(s.OrderCreatedAt.Year, s.OrderCreatedAt.Month, s.OrderCreatedAt.Day, 0, 0, 0, DateTimeKind.Utc))
                .OrderBy(g => g.Key)
                .Select(g => new RevenuePeriodPointDto
                {
                    PeriodStart = new DateTimeOffset(g.Key, TimeSpan.Zero),
                    Label = g.Key.ToString("yyyy-MM-dd"),
                    RevenueUah = g.Sum(x => x.PriceAtPurchase * x.Quantity),
                    OrdersCount = g.Select(x => x.OrderId).Distinct().Count(),
                    UnitsSold = g.Sum(x => x.Quantity)
                })
                .ToList();

        return new SellerRevenueByPeriodDto
        {
            SelectedPeriod = selectedPeriod,
            DayUah = dayRevenue,
            WeekUah = weekRevenue,
            MonthUah = monthRevenue,
            SelectedPeriodRevenueUah = selectedSales.Sum(s => s.PriceAtPurchase * s.Quantity),
            SelectedPeriodOrdersCount = selectedSales.Select(s => s.OrderId).Distinct().Count(),
            SelectedPeriodUnitsSold = selectedSales.Sum(s => s.Quantity),
            Timeline = timeline
        };
    }

    /// <summary>
    /// Deactivates the currently authenticated account and soft-deletes its active product listings.
    /// </summary>
    public async Task DeactivateMyAccountAsync(CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();
        currentUser.EnsureOwner(userId);

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new UnauthorizedException();

        user.AccountStatus = AccountStatus.Deactivated;
        user.LockoutEnabled = true;
        user.LockoutEnd = DateTimeOffset.MaxValue;
        user.SecurityStamp = Guid.NewGuid().ToString("N");

        var activeProducts = await db.Products
            .Where(p => p.SellerId == userId && !p.IsDeleted)
            .ToListAsync(cancellationToken);

        foreach (var product in activeProducts)
        {
            product.IsDeleted = true;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private int RequireAuthenticatedUserId() => ServiceHelpers.RequireAuthenticatedUserId(currentUser);

    private static int ResolveListingLimit(
        UserRole role,
        SellerType? sellerType,
        VerificationStatus verificationStatus,
        int defaultUserLimit,
        int verifiedFopLimit)
    {
        if (role is UserRole.Admin or UserRole.Company)
        {
            return ServiceHelpers.CompanyListingLimit;
        }

        if (sellerType == SellerType.FOP && verificationStatus == VerificationStatus.Approved)
        {
            return verifiedFopLimit;
        }

        return defaultUserLimit;
    }

    private static SocialLinksDto? BuildSocialLinks(string? telegram, string? instagram, string? facebook)
    {
        if (string.IsNullOrWhiteSpace(telegram) &&
            string.IsNullOrWhiteSpace(instagram) &&
            string.IsNullOrWhiteSpace(facebook))
        {
            return null;
        }

        return new SocialLinksDto
        {
            Telegram = telegram,
            Instagram = instagram,
            Facebook = facebook
        };
    }

    private static DateTimeOffset ToUtcOffset(DateTime dateTime) =>
        new(DateTime.SpecifyKind(dateTime, DateTimeKind.Utc));
}
