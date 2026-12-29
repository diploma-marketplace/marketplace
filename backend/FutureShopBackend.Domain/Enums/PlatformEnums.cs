namespace FutureShopBackend.Domain.Enums;

/// <summary>
/// Entity type targeted by a user complaint or moderation report.
/// </summary>
public enum ReportTargetType
{
    Product,
    Review,
    User
}

/// <summary>
/// Moderation status of a submitted report.
/// </summary>
public enum ReportStatus
{
    Pending,
    InReview,
    Resolved,
    Dismissed
}

/// <summary>
/// Supported UI localization languages.
/// </summary>
public enum InterfaceLanguage
{
    Uk,
    En
}

/// <summary>
/// Supported UI color themes.
/// </summary>
public enum ThemeMode
{
    Light,
    Dark,
    System
}

/// <summary>
/// Reporting period for seller revenue analytics.
/// </summary>
public enum AnalyticsPeriod
{
    Day,
    Week,
    Month
}

/// <summary>
/// Seller analytics access tier based on role (Basic for User/FOP, Extended for Company/Admin).
/// </summary>
public enum SellerAnalyticsTier
{
    Basic,
    Extended
}

/// <summary>
/// Purpose of a single-use cryptographic authentication token stored as a hash in the database.
/// </summary>
public enum AuthTokenPurpose
{
    EmailVerification,
    PasswordReset
}

/// <summary>
/// Lifecycle status of a single-use authentication token.
/// </summary>
public enum AuthTokenStatus
{
    Active,
    Used,
    Revoked
}
