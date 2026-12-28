using FutureShopBackend.Api.Behavior;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace FutureShopBackend.Tests.Security;

public class BehaviorCookieHelperTests
{
    [Fact]
    public void TryValidateAnonymousId_AcceptsValidLowercase32Hex()
    {
        var id = BehaviorCookieHelper.GenerateAnonymousId();

        var isValid = BehaviorCookieHelper.TryValidateAnonymousId(id, out var normalized);

        Assert.True(isValid);
        Assert.Equal(id, normalized);
        Assert.Equal(32, normalized.Length);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("short")]
    [InlineData("ABCDEF0123456789ABCDEF0123456789")]
    [InlineData("0123456789abcdef0123456789abcdez")]
    [InlineData("0123456789abcdef; Path=/; HttpOnly")]
    [InlineData("0123456789abcdef0123456789abcdef00")]
    public void TryValidateAnonymousId_RejectsInvalidValues(string? rawValue)
    {
        var isValid = BehaviorCookieHelper.TryValidateAnonymousId(rawValue, out var normalized);

        Assert.False(isValid);
        Assert.Equal(string.Empty, normalized);
    }

    [Fact]
    public void ResolveAndApply_WithoutConsent_DoesNotIssueCookie()
    {
        var context = new DefaultHttpContext();
        var options = new BehaviorCookieOptions { RequireExplicitConsent = true };

        var id = BehaviorCookieHelper.ResolveAndApply(context, options, isDevelopment: false);

        Assert.Null(id);
        Assert.Null(BehaviorCookieHelper.GetAnonymousId(context));
        Assert.False(context.Response.Headers.ContainsKey("Set-Cookie"));
    }

    [Fact]
    public void ResolveAndApply_WhenConsentRevoked_DeletesExistingCookie()
    {
        var context = new DefaultHttpContext();
        var existingId = BehaviorCookieHelper.GenerateAnonymousId();
        context.Request.Headers.Cookie = $"FutureMarket.AnonId={existingId}; FutureMarket.Consent=denied";
        var options = new BehaviorCookieOptions { RequireExplicitConsent = true };

        var id = BehaviorCookieHelper.ResolveAndApply(context, options, isDevelopment: false);

        Assert.Null(id);
        Assert.Null(BehaviorCookieHelper.GetAnonymousId(context));
        var setCookie = context.Response.Headers.SetCookie.ToString();
        Assert.Contains("FutureMarket.AnonId=", setCookie);
        Assert.Contains("expires=Thu, 01 Jan 1970", setCookie);
    }

    [Fact]
    public void ResolveAndApply_WithConsentAndNoCookie_IssuesSecureHttpOnlyLaxCookie()
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "https";
        context.Request.Headers.Cookie = "FutureMarket.Consent=accepted";
        var options = new BehaviorCookieOptions
        {
            RequireExplicitConsent = true,
            LifetimeDays = 90,
            SameSite = SameSiteMode.Lax
        };

        var id = BehaviorCookieHelper.ResolveAndApply(context, options, isDevelopment: true);

        Assert.NotNull(id);
        Assert.True(BehaviorCookieHelper.TryValidateAnonymousId(id, out _));
        Assert.Equal(id, BehaviorCookieHelper.GetAnonymousId(context));

        var setCookie = context.Response.Headers.SetCookie.ToString();
        Assert.Contains($"FutureMarket.AnonId={id}", setCookie);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", setCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ResolveAndApply_WithValidExistingCookie_ReusesIdWithoutResettingCookie()
    {
        var context = new DefaultHttpContext();
        var existingId = BehaviorCookieHelper.GenerateAnonymousId();
        context.Request.Headers.Cookie = $"FutureMarket.Consent=accepted; FutureMarket.AnonId={existingId}";
        var options = new BehaviorCookieOptions { RequireExplicitConsent = true };

        var id = BehaviorCookieHelper.ResolveAndApply(context, options, isDevelopment: true);

        Assert.Equal(existingId, id);
        Assert.Equal(existingId, BehaviorCookieHelper.GetAnonymousId(context));
        Assert.False(context.Response.Headers.ContainsKey("Set-Cookie"));
    }

    [Fact]
    public void ResolveAndApply_WithTamperedCookie_ReissuesNewValidCookie()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = "FutureMarket.Consent=accepted; FutureMarket.AnonId=tampered-value";
        var options = new BehaviorCookieOptions { RequireExplicitConsent = true };

        var id = BehaviorCookieHelper.ResolveAndApply(context, options, isDevelopment: false);

        Assert.NotNull(id);
        Assert.NotEqual("tampered-value", id);
        Assert.True(BehaviorCookieHelper.TryValidateAnonymousId(id, out _));
        var setCookie = context.Response.Headers.SetCookie.ToString();
        Assert.Contains($"FutureMarket.AnonId={id}", setCookie);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BuildCookieOptions_DevelopmentHttp_AllowsNonSecureAndNonEssential()
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "http";
        var options = new BehaviorCookieOptions { LifetimeDays = 30 };

        var cookieOptions = BehaviorCookieHelper.BuildCookieOptions(context, options, isDevelopment: true);

        Assert.True(cookieOptions.HttpOnly);
        Assert.False(cookieOptions.Secure);
        Assert.False(cookieOptions.IsEssential);
        Assert.Equal(SameSiteMode.Lax, cookieOptions.SameSite);
    }

    [Fact]
    public void BuildCookieOptions_ProductionHttp_ForcesSecure()
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "http";
        var options = new BehaviorCookieOptions { LifetimeDays = 30 };

        var cookieOptions = BehaviorCookieHelper.BuildCookieOptions(context, options, isDevelopment: false);

        Assert.True(cookieOptions.HttpOnly);
        Assert.True(cookieOptions.Secure);
        Assert.False(cookieOptions.IsEssential);
        Assert.Equal(SameSiteMode.Lax, cookieOptions.SameSite);
    }

    [Theory]
    [InlineData("accepted\r\nX-Injected: 1")]
    [InlineData("accepted; Path=/")]
    [InlineData("accepted,denied")]
    [InlineData("accepted=1")]
    [InlineData("accepted\"")]
    public void HasAnalyticsConsent_RejectsInjectedHeaderValues(string rawHeaderValue)
    {
        var context = new DefaultHttpContext();
        var options = new BehaviorCookieOptions { RequireExplicitConsent = true };
        context.Request.Headers[options.ConsentHeaderName] = rawHeaderValue;

        Assert.False(BehaviorCookieHelper.HasAnalyticsConsent(context, options));
    }

    [Fact]
    public void HasAnalyticsConsent_RejectsMultipleConsentHeaders()
    {
        var context = new DefaultHttpContext();
        var options = new BehaviorCookieOptions { RequireExplicitConsent = true };
        context.Request.Headers[options.ConsentHeaderName] = new[] { "accepted", "denied" };

        Assert.False(BehaviorCookieHelper.HasAnalyticsConsent(context, options));
    }

    [Fact]
    public void HasAnalyticsConsent_WithValidHeader_ReturnsTrue()
    {
        var context = new DefaultHttpContext();
        var options = new BehaviorCookieOptions { RequireExplicitConsent = true };
        context.Request.Headers[options.ConsentHeaderName] = "accepted";

        Assert.True(BehaviorCookieHelper.HasAnalyticsConsent(context, options));
    }
}
