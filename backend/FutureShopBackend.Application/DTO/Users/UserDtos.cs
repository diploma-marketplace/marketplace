using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace FutureShopBackend.Application.DTO.Users;

/// <summary>
/// Social media links associated with a user or seller profile.
/// </summary>
public sealed record SocialLinksDto
{
    /// <summary>Telegram handle or link.</summary>
    [StringLength(200)]
    public string? Telegram { get; init; }

    /// <summary>Instagram profile link.</summary>
    [StringLength(200)]
    public string? Instagram { get; init; }

    /// <summary>Facebook page or profile link.</summary>
    [StringLength(200)]
    public string? Facebook { get; init; }
}

/// <summary>
/// Full private profile response for the currently authenticated user or company.
/// </summary>
public sealed record UserProfileResponse
{
    /// <summary>Unique user identifier.</summary>
    public int Id { get; init; }

    /// <summary>Account email address.</summary>
    public string Email { get; init; } = string.Empty;

    /// <summary>Whether the email address has been verified.</summary>
    public bool IsEmailVerified { get; init; }

    /// <summary>Full name or display nickname.</summary>
    public string FullName { get; init; } = string.Empty;

    /// <summary>Contact phone number.</summary>
    public string? PhoneNumber { get; init; }

    /// <summary>Whether the phone number has been verified.</summary>
    public bool IsPhoneVerified { get; init; }

    /// <summary>Profile avatar URL.</summary>
    public string? AvatarUrl { get; init; }

    /// <summary>Primary RBAC role (User, Company, Admin).</summary>
    public UserRole Role { get; init; }

    /// <summary>Current account status.</summary>
    public AccountStatus AccountStatus { get; init; }

    /// <summary>Seller verification status (for FOP / Company).</summary>
    public VerificationStatus VerificationStatus { get; init; }

    /// <summary>Indicates whether the user is a sole proprietor (FOP).</summary>
    public bool IsSoleProprietor { get; init; }

    /// <summary>Company or store name (for FOP and Company sellers).</summary>
    public string? CompanyName { get; init; }

    /// <summary>EDRPOU or RNOKPP tax code (visible only to account owner and admins).</summary>
    public string? TaxRegistrationCode { get; init; }

    /// <summary>Official legal or return address.</summary>
    public string? Address { get; init; }

    /// <summary>External company website URL.</summary>
    public string? WebsiteUrl { get; init; }

    /// <summary>Social media links.</summary>
    public SocialLinksDto? SocialLinks { get; init; }

    /// <summary>Average seller rating (1.0 - 5.0).</summary>
    public double Rating { get; init; }

    /// <summary>Total number of received reviews.</summary>
    public int ReviewsCount { get; init; }

    /// <summary>Number of currently active product listings.</summary>
    public int ActiveListingsCount { get; init; }

    /// <summary>Maximum allowed active product listings for this account tier.</summary>
    public int MaxActiveListingsLimit { get; init; }

    /// <summary>Preferred UI language (Uk, En).</summary>
    public InterfaceLanguage PreferredLanguage { get; init; }

    /// <summary>Preferred UI theme (Light, Dark, System).</summary>
    public ThemeMode PreferredTheme { get; init; }

    /// <summary>Account creation timestamp in UTC.</summary>
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>
/// Request payload for updating the authenticated user's profile, optional password change, and UI preferences.
/// </summary>
public sealed record UpdateProfileRequest
{
    /// <summary>Full name or display nickname.</summary>
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public required string FullName { get; init; }

    /// <summary>Contact phone number.</summary>
    [Phone]
    [StringLength(32)]
    public string? PhoneNumber { get; init; }

    /// <summary>Avatar image URL.</summary>
    [StringLength(500)]
    public string? AvatarUrl { get; init; }

    /// <summary>Current password (required when NewPassword is provided to change password via profile update).</summary>
    public string? CurrentPassword { get; init; }

    /// <summary>New password (optional; if provided, updates the user's password).</summary>
    [StringLength(128, MinimumLength = 8)]
    public string? NewPassword { get; init; }

    /// <summary>Public store or company display name.</summary>
    [StringLength(200)]
    public string? CompanyName { get; init; }

    /// <summary>Contact or return address.</summary>
    [StringLength(300)]
    public string? Address { get; init; }

    /// <summary>External website URL (for companies).</summary>
    [Url]
    [StringLength(500)]
    public string? WebsiteUrl { get; init; }

    /// <summary>Social media links.</summary>
    public SocialLinksDto? SocialLinks { get; init; }

    /// <summary>Preferred UI localization language.</summary>
    public InterfaceLanguage PreferredLanguage { get; init; } = InterfaceLanguage.Uk;

    /// <summary>Preferred UI color theme.</summary>
    public ThemeMode PreferredTheme { get; init; } = ThemeMode.System;
}

/// <summary>
/// Request payload for changing the authenticated user's password.
/// </summary>
public sealed record ChangePasswordRequest
{
    /// <summary>Current password.</summary>
    [Required]
    public required string CurrentPassword { get; init; }

    /// <summary>New password (minimum 8 characters).</summary>
    [Required]
    [StringLength(128, MinimumLength = 8)]
    public required string NewPassword { get; init; }
}

/// <summary>
/// Request payload for submitting FOP (sole proprietor) or Company verification credentials (EDRPOU / RNOKPP).
/// </summary>
public sealed record SubmitSellerVerificationRequest
{
    /// <summary>Whether the applicant is a sole proprietor (FOP) or a legal entity (Company).</summary>
    public bool IsSoleProprietor { get; init; }

    /// <summary>Registered business or company name.</summary>
    [Required]
    [StringLength(200, MinimumLength = 2)]
    public required string LegalEntityName { get; init; }

    /// <summary>RNOKPP (for FOP, 10 digits) or EDRPOU (for Company, 8 digits) registration number.</summary>
    [Required]
    [RegularExpression(@"^(\d{8}|\d{10})$", ErrorMessage = "Tax identification code must contain 8 digits (EDRPOU) or 10 digits (RNOKPP).")]
    public required string TaxIdentificationCode { get; init; }

    /// <summary>Registered legal address.</summary>
    [Required]
    [StringLength(300, MinimumLength = 5)]
    public required string LegalAddress { get; init; }

    /// <summary>IBAN bank account for payouts.</summary>
    [Required]
    [StringLength(34, MinimumLength = 15)]
    public required string BankIban { get; init; }

    /// <summary>Additional notes or links to registration documents.</summary>
    [StringLength(1000)]
    public string? SupportingDocumentNotes { get; init; }
}

/// <summary>
/// Response describing a seller verification application.
/// </summary>
public sealed record SellerVerificationResponse
{
    /// <summary>Verification request identifier.</summary>
    public int VerificationId { get; init; }

    /// <summary>Applicant user identifier.</summary>
    public int UserId { get; init; }

    /// <summary>Registered legal entity or FOP name.</summary>
    public string LegalEntityName { get; init; } = string.Empty;

    /// <summary>Tax identification code (RNOKPP or EDRPOU).</summary>
    public string TaxIdentificationCode { get; init; } = string.Empty;

    /// <summary>Registered legal address.</summary>
    public string LegalAddress { get; init; } = string.Empty;

    /// <summary>IBAN bank account for payouts.</summary>
    public string BankIban { get; init; } = string.Empty;

    /// <summary>Current moderation status of the verification request.</summary>
    public VerificationStatus Status { get; init; }

    /// <summary>Moderator comment or rejection reason (if applicable).</summary>
    public string? ReviewerComment { get; init; }

    /// <summary>Submission timestamp in UTC.</summary>
    public DateTimeOffset SubmittedAt { get; init; }
}

/// <summary>
/// Public seller profile displayed to buyers on product and seller pages (excludes private tax/banking data).
/// </summary>
public sealed record PublicSellerProfileResponse
{
    /// <summary>Seller identifier.</summary>
    public int Id { get; init; }

    /// <summary>Display name or company title.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Company or FOP business name (if applicable).</summary>
    public string? CompanyName { get; init; }

    /// <summary>Profile avatar or company logo URL.</summary>
    public string? AvatarUrl { get; init; }

    /// <summary>Role of the seller (User, Company, Admin/Marketplace).</summary>
    public UserRole Role { get; init; }

    /// <summary>Type of seller (FOP, Company, Individual, Marketplace).</summary>
    public SellerType SellerType { get; init; }

    /// <summary>Whether the seller is an officially verified FOP or Company.</summary>
    public bool IsVerifiedSeller { get; init; }

    /// <summary>Whether the seller operates as a sole proprietor (FOP).</summary>
    public bool IsSoleProprietor { get; init; }

    /// <summary>Average seller rating (1.0 - 5.0) displayed next to nickname.</summary>
    public double Rating { get; init; }

    /// <summary>Total number of reviews received by the seller.</summary>
    public int ReviewsCount { get; init; }

    /// <summary>Public contact email.</summary>
    public string? ContactEmail { get; init; }

    /// <summary>Public contact phone number.</summary>
    public string? ContactPhone { get; init; }

    /// <summary>External website URL (for Company sellers).</summary>
    public string? WebsiteUrl { get; init; }

    /// <summary>Social media links.</summary>
    public SocialLinksDto? SocialLinks { get; init; }

    /// <summary>Number of active products currently listed by the seller.</summary>
    public int ActiveProductsCount { get; init; }

    /// <summary>Active product listings offered by this seller.</summary>
    public IReadOnlyList<ProductCardDto> Products { get; init; } = [];

    /// <summary>Date when the seller joined the marketplace.</summary>
    public DateTimeOffset JoinedAt { get; init; }
}

/// <summary>
/// Query parameters for seller analytics endpoints.
/// </summary>
public sealed record SellerAnalyticsQuery
{
    /// <summary>Revenue aggregation period (Day, Week, or Month).</summary>
    public AnalyticsPeriod Period { get; init; } = AnalyticsPeriod.Month;

    /// <summary>Maximum number of items returned in top-performing product rankings (1 to 20).</summary>
    [Range(1, 20)]
    public int TopLimit { get; init; } = 5;
}

/// <summary>
/// Basic per-product engagement metrics available to all seller roles (User/FOP, Company, Admin).
/// </summary>
public sealed record SellerProductBasicStatsDto
{
    public int ProductId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? PrimaryImageUrl { get; init; }
    public decimal PriceUah { get; init; }
    public long ViewsCount { get; init; }
    public int WishlistAdditionsCount { get; init; }
}

/// <summary>
/// Extended per-product performance metrics for Company and Admin sellers.
/// </summary>
public sealed record SellerPopularProductDto
{
    public int ProductId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? PrimaryImageUrl { get; init; }
    public decimal PriceUah { get; init; }
    public long ViewsCount { get; init; }
    public int WishlistAdditionsCount { get; init; }
    public int OrdersCount { get; init; }
    public int UnitsSold { get; init; }
    public decimal RevenueUah { get; init; }
    public decimal ConversionRatePercent { get; init; }
}

/// <summary>
/// Single time-series bucket for period revenue charts.
/// </summary>
public sealed record RevenuePeriodPointDto
{
    public DateTimeOffset PeriodStart { get; init; }
    public string Label { get; init; } = string.Empty;
    public decimal RevenueUah { get; init; }
    public int OrdersCount { get; init; }
    public int UnitsSold { get; init; }
}

/// <summary>
/// Revenue breakdown across Day (24h), Week (7d), and Month (30d) windows plus selected-period timeline.
/// </summary>
public sealed record SellerRevenueByPeriodDto
{
    public AnalyticsPeriod SelectedPeriod { get; init; } = AnalyticsPeriod.Month;
    public decimal DayUah { get; init; }
    public decimal WeekUah { get; init; }
    public decimal MonthUah { get; init; }
    public decimal SelectedPeriodRevenueUah { get; init; }
    public int SelectedPeriodOrdersCount { get; init; }
    public int SelectedPeriodUnitsSold { get; init; }
    public IReadOnlyList<RevenuePeriodPointDto> Timeline { get; init; } = [];
}

/// <summary>
/// Role-tiered seller analytics summary.
/// Basic tier (User/FOP) returns real views, wishlist counts, and per-listing engagement only.
/// Extended tier (Company/Admin) additionally includes sales, revenue by period, conversion, and top products.
/// </summary>
public sealed record SellerAnalyticsResponse
{
    /// <summary>Analytics access tier resolved from the caller's server-side role.</summary>
    public SellerAnalyticsTier AnalyticsTier { get; init; } = SellerAnalyticsTier.Basic;

    /// <summary>True when extended analytics (Company/Admin) are populated.</summary>
    public bool IsExtendedAnalytics { get; init; }

    /// <summary>Total active (non-deleted) listings count.</summary>
    public int ActiveListingsCount { get; init; }

    /// <summary>Total real product page views across the seller's listings.</summary>
    public long TotalProductViews { get; init; }

    /// <summary>Total real wishlist additions across the seller's listings.</summary>
    public int TotalWishlistAdditions { get; init; }

    /// <summary>Average seller rating.</summary>
    public double AverageRating { get; init; }

    /// <summary>Per-listing real views and wishlist additions (available to Basic and Extended tiers).</summary>
    public IReadOnlyList<SellerProductBasicStatsDto> ListingStats { get; init; } = [];

    /// <summary>Non-cancelled, non-returned orders count (Extended tier only).</summary>
    public int? CompletedOrdersCount { get; init; }

    /// <summary>Total units sold excluding cancelled and returned orders (Extended tier only).</summary>
    public int? TotalUnitsSold { get; init; }

    /// <summary>Conversion rate percentage: orders / views * 100 (Extended tier only).</summary>
    public decimal? ConversionRatePercent { get; init; }

    /// <summary>All-time gross revenue in UAH excluding cancelled and returned orders (Extended tier only).</summary>
    public decimal? TotalRevenueUah { get; init; }

    /// <summary>Revenue broken down by Day, Week, and Month plus selected-period timeline (Extended tier only).</summary>
    public SellerRevenueByPeriodDto? RevenueByPeriod { get; init; }

    /// <summary>Top seller products ranked by sales volume (Extended tier only).</summary>
    public IReadOnlyList<SellerPopularProductDto>? TopProductsBySales { get; init; }

    /// <summary>Top seller products ranked by product views (Extended tier only).</summary>
    public IReadOnlyList<SellerPopularProductDto>? TopProductsByViews { get; init; }
}
