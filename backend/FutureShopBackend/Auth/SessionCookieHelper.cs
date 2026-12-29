using FutureShopBackend.Application.DTO.Auth;
using FutureShopBackend.Application.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;

namespace FutureShopBackend.Api.Auth;

/// <summary>
/// Centralizes HTTP-only Session Cookie issuance and rotation, embedding the user's Identity SecurityStamp
/// so password resets and password changes immediately revoke old sessions across all devices.
/// </summary>
public static class SessionCookieHelper
{
    public const string SecurityStampClaimType = "security_stamp";
    public const string SessionCookieName = "FutureMarket.Session";
    private static readonly TimeSpan RememberMeLifetime = TimeSpan.FromDays(14);

    public static async Task SignInAsync(
        HttpContext httpContext,
        AuthSessionResponse session,
        bool rememberMe,
        bool evictExistingSession = true)
    {
        // Evict any prior Redis session ticket before issuing a new cookie to prevent session fixation and orphaned tickets.
        if (evictExistingSession &&
            (httpContext.User?.Identity?.IsAuthenticated == true ||
             httpContext.Request.Cookies.ContainsKey(SessionCookieName)))
        {
            await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, session.UserId.ToString()),
            new(ClaimTypes.Email, session.Email),
            new(ClaimTypes.Name, session.FullName),
            new(ClaimTypes.Role, session.Role.ToString()),
            new(ClaimTypes.Role, session.Role.ToString().ToLowerInvariant()),
            new(SecurityStampClaimType, session.SecurityStamp)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

        var expires = rememberMe
            ? DateTimeOffset.UtcNow.Add(RememberMeLifetime)
            : session.ExpiresAt;

        var props = new AuthenticationProperties
        {
            IsPersistent = rememberMe,
            AllowRefresh = !rememberMe,
            ExpiresUtc = expires
        };

        var userAgent = httpContext.Request.Headers.UserAgent.ToString();
        props.Items["ip"] = httpContext.Connection.RemoteIpAddress?.ToString();
        props.Items["user_agent"] = userAgent.Length > 256 ? userAgent[..256] : userAgent;
        props.Items["created_at"] = DateTimeOffset.UtcNow.ToString("O");

        await httpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            props);
    }

    /// <summary>
    /// Evicts the current Redis session ticket and issues a fresh Session Cookie carrying the rotated SecurityStamp.
    /// </summary>
    public static async Task RotateCurrentSessionAsync(
        HttpContext httpContext,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        var idClaim = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(idClaim, out var userId))
        {
            return;
        }

        var existingAuth = await httpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        var rememberMe = existingAuth.Properties?.IsPersistent == true;

        // Explicitly remove the old Redis ticket before issuing a rotated session key.
        await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        var freshSession = await authService.GetCurrentSessionAsync(userId, cancellationToken);
        await SignInAsync(httpContext, freshSession, rememberMe, evictExistingSession: false);
    }
}
