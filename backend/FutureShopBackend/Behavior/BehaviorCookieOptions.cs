using Microsoft.AspNetCore.Http;

namespace FutureShopBackend.Api.Behavior;

/// <summary>
/// Configuration for the anonymous behavioral identifier cookie.
/// Intentionally separated from the authentication session cookie (<c>FutureMarket.Session</c>)
/// so behavioral tracking and auth security attributes never overlap.
/// </summary>
public sealed class BehaviorCookieOptions
{
    public const string SectionName = "BehaviorCookie";

    /// <summary>
    /// Cookie name storing the anonymized behavioral identifier.
    /// </summary>
    public string CookieName { get; set; } = "FutureMarket.AnonId";

    /// <summary>
    /// Cookie name representing the user's privacy/analytics consent choice.
    /// </summary>
    public string ConsentCookieName { get; set; } = "FutureMarket.Consent";

    /// <summary>
    /// Optional HTTP request header alternative for passing consent state from SPA/API clients.
    /// </summary>
    public string ConsentHeaderName { get; set; } = "X-Behavior-Consent";

    /// <summary>
    /// When true, the behavioral cookie is only issued and read if explicit analytics consent is present.
    /// </summary>
    public bool RequireExplicitConsent { get; set; } = true;

    /// <summary>
    /// Lifetime of the anonymous behavioral identifier cookie in days.
    /// </summary>
    public int LifetimeDays { get; set; } = 90;

    /// <summary>
    /// SameSite attribute for the behavioral cookie. Defaults to Lax (unlike auth cookies which use Strict).
    /// </summary>
    public SameSiteMode SameSite { get; set; } = SameSiteMode.Lax;

    /// <summary>
    /// Cookie path scope.
    /// </summary>
    public string Path { get; set; } = "/";
}
