using Microsoft.AspNetCore.Http;
using System.Text.RegularExpressions;

namespace FutureShopBackend.Api.Behavior;

/// <summary>
/// Centralizes server-side issuance, validation, consent checking, and deletion
/// of the anonymous behavioral identifier cookie.
/// </summary>
public static partial class BehaviorCookieHelper
{
    public const string HttpContextItemKey = "Behavior.AnonymousId";
    private const int AnonymousIdLength = 32;
    private const int MaxConsentValueLength = 32;

    private static readonly HashSet<string> GrantedConsentValues = new(StringComparer.OrdinalIgnoreCase)
    {
        "accepted",
        "granted",
        "analytics",
        "all",
        "true",
        "1"
    };

    private static readonly HashSet<string> DeniedConsentValues = new(StringComparer.OrdinalIgnoreCase)
    {
        "denied",
        "rejected",
        "declined",
        "necessary",
        "false",
        "0"
    };

    [GeneratedRegex("^[a-f0-9]{32}$", RegexOptions.CultureInvariant)]
    private static partial Regex AnonymousIdPattern();

    /// <summary>
    /// Generates a new anonymized 128-bit hexadecimal identifier containing no PII.
    /// </summary>
    public static string GenerateAnonymousId() => Guid.NewGuid().ToString("N");

    /// <summary>
    /// Strictly validates an anonymous identifier read from a cookie.
    /// Rejects empty values, unexpected lengths, uppercase chars, and any injection characters.
    /// </summary>
    public static bool TryValidateAnonymousId(string? rawValue, out string normalizedId)
    {
        if (string.IsNullOrEmpty(rawValue) || rawValue.Length != AnonymousIdLength || !AnonymousIdPattern().IsMatch(rawValue))
        {
            normalizedId = string.Empty;
            return false;
        }

        normalizedId = rawValue;
        return true;
    }

    /// <summary>
    /// Strictly validates a consent token from a cookie or header against length limits,
    /// control characters (CRLF/null), and cookie/header delimiters.
    /// </summary>
    private static bool TryNormalizeConsentValue(string? rawValue, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return false;
        }

        var trimmed = rawValue.Trim();
        if (trimmed.Length == 0 || trimmed.Length > MaxConsentValueLength)
        {
            return false;
        }

        foreach (var ch in trimmed)
        {
            if (char.IsControl(ch) || ch is ';' or ',' or '=' or '"' or '\'' or '\\')
            {
                return false;
            }
        }

        normalized = trimmed;
        return true;
    }

    /// <summary>
    /// Determines whether the request carries valid analytics/behavioral consent.
    /// Checks the consent cookie first, then falls back to the configured consent header.
    /// Rejects malformed, overly long, injected, or ambiguous multi-value headers.
    /// </summary>
    public static bool HasAnalyticsConsent(HttpContext httpContext, BehaviorCookieOptions options)
    {
        if (!options.RequireExplicitConsent)
        {
            return true;
        }

        if (httpContext.Request.Cookies.TryGetValue(options.ConsentCookieName, out var cookieConsent) &&
            TryNormalizeConsentValue(cookieConsent, out var normalizedCookieConsent))
        {
            if (GrantedConsentValues.Contains(normalizedCookieConsent))
            {
                return true;
            }

            if (DeniedConsentValues.Contains(normalizedCookieConsent))
            {
                return false;
            }
        }

        if (!string.IsNullOrWhiteSpace(options.ConsentHeaderName) &&
            httpContext.Request.Headers.TryGetValue(options.ConsentHeaderName, out var headerValues) &&
            headerValues.Count == 1 &&
            TryNormalizeConsentValue(headerValues[0], out var normalizedHeaderConsent))
        {
            if (GrantedConsentValues.Contains(normalizedHeaderConsent))
            {
                return true;
            }

            if (DeniedConsentValues.Contains(normalizedHeaderConsent))
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>
    /// Builds cookie security attributes distinct from the essential Strict authentication session cookie.
    /// Always sets HttpOnly=true and IsEssential=false; sets Secure=true over HTTPS and in non-development environments.
    /// </summary>
    public static CookieOptions BuildCookieOptions(
        HttpContext httpContext,
        BehaviorCookieOptions options,
        bool isDevelopment)
    {
        var lifetimeDays = options.LifetimeDays > 0 ? options.LifetimeDays : 90;

        return new CookieOptions
        {
            HttpOnly = true,
            Secure = !isDevelopment || httpContext.Request.IsHttps,
            SameSite = options.SameSite,
            IsEssential = false,
            Path = string.IsNullOrWhiteSpace(options.Path) ? "/" : options.Path,
            Expires = DateTimeOffset.UtcNow.AddDays(lifetimeDays)
        };
    }

    /// <summary>
    /// Resolves the current valid anonymous identifier when consent is granted,
    /// issuing a fresh cookie if missing or invalid. Removes any existing behavioral cookie
    /// when consent is absent or revoked.
    /// </summary>
    public static string? ResolveAndApply(
        HttpContext httpContext,
        BehaviorCookieOptions options,
        bool isDevelopment)
    {
        if (!HasAnalyticsConsent(httpContext, options))
        {
            if (httpContext.Request.Cookies.ContainsKey(options.CookieName))
            {
                DeleteAnonymousIdCookie(httpContext, options, isDevelopment);
            }

            httpContext.Items.Remove(HttpContextItemKey);
            return null;
        }

        if (httpContext.Request.Cookies.TryGetValue(options.CookieName, out var existingRaw) &&
            TryValidateAnonymousId(existingRaw, out var existingId))
        {
            httpContext.Items[HttpContextItemKey] = existingId;
            return existingId;
        }

        var newId = IssueAnonymousIdCookie(httpContext, options, isDevelopment);
        httpContext.Items[HttpContextItemKey] = newId;
        return newId;
    }

    /// <summary>
    /// Generates and appends a new behavioral identifier cookie to the HTTP response.
    /// </summary>
    public static string IssueAnonymousIdCookie(
        HttpContext httpContext,
        BehaviorCookieOptions options,
        bool isDevelopment)
    {
        var newId = GenerateAnonymousId();
        var cookieOptions = BuildCookieOptions(httpContext, options, isDevelopment);
        httpContext.Response.Cookies.Append(options.CookieName, newId, cookieOptions);
        return newId;
    }

    /// <summary>
    /// Removes the behavioral identifier cookie from the client.
    /// </summary>
    public static void DeleteAnonymousIdCookie(
        HttpContext httpContext,
        BehaviorCookieOptions options,
        bool isDevelopment)
    {
        var deleteOptions = BuildCookieOptions(httpContext, options, isDevelopment);
        deleteOptions.Expires = DateTimeOffset.UnixEpoch;
        httpContext.Response.Cookies.Delete(options.CookieName, deleteOptions);
    }

    /// <summary>
    /// Reads the validated anonymous identifier stored in the current request context, if available.
    /// </summary>
    public static string? GetAnonymousId(HttpContext httpContext)
    {
        return httpContext.Items.TryGetValue(HttpContextItemKey, out var value)
            ? value as string
            : null;
    }
}
