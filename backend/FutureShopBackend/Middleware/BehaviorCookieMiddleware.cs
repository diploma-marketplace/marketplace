using Microsoft.Extensions.Options;

namespace FutureShopBackend.Api.Middleware;

using FutureShopBackend.Api.Behavior;

/// <summary>
/// Resolves and validates the anonymous behavioral cookie on each request
/// in accordance with the privacy/consent policy.
/// </summary>
public sealed class BehaviorCookieMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IHostEnvironment _environment;

    public BehaviorCookieMiddleware(RequestDelegate next, IHostEnvironment environment)
    {
        _next = next;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context, IOptions<BehaviorCookieOptions> options)
    {
        BehaviorCookieHelper.ResolveAndApply(context, options.Value, _environment.IsDevelopment());
        await _next(context);
    }
}
