using FutureShopBackend.Api;
using FutureShopBackend.Api.Auth;
using FutureShopBackend.Api.Behavior;
using FutureShopBackend.Api.Hubs;
using FutureShopBackend.Api.Middleware;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Auth;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddOpenApi();
builder.Services.AddAppDI(builder.Configuration);

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("172.30.0.0/24"));
});

builder.Services.AddAuthorization();
builder.Services.Configure<BehaviorCookieOptions>(
    builder.Configuration.GetSection(BehaviorCookieOptions.SectionName));

// Rate limiting for authentication endpoints (brute-force and email-spam protection, partitioned per client IP).
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, ct) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString();
        }

        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/json";
        var error = new ApiErrorResponse
        {
            Status = StatusCodes.Status429TooManyRequests,
            Code = "RATE_LIMIT_EXCEEDED",
            Message = "Too many requests. Please try again later.",
            TraceId = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier,
            Timestamp = DateTimeOffset.UtcNow
        };
        await context.HttpContext.Response.WriteAsync(
            JsonSerializer.Serialize(error, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
            ct);
    };

    var loginLimit = builder.Configuration.GetValue("RateLimiting:Auth:LoginPermitLimit", 10);
    var loginWindowSeconds = builder.Configuration.GetValue("RateLimiting:Auth:LoginWindowSeconds", 60);
    var emailLimit = builder.Configuration.GetValue("RateLimiting:Auth:EmailPermitLimit", 5);
    var emailWindowSeconds = builder.Configuration.GetValue("RateLimiting:Auth:EmailWindowSeconds", 60);
    var tokenLimit = builder.Configuration.GetValue("RateLimiting:Auth:TokenPermitLimit", 10);
    var tokenWindowSeconds = builder.Configuration.GetValue("RateLimiting:Auth:TokenWindowSeconds", 60);
    var behaviorIngestLimit = builder.Configuration.GetValue("RateLimiting:Behavior:IngestPermitLimit", 60);
    var behaviorIngestWindowSeconds = builder.Configuration.GetValue("RateLimiting:Behavior:IngestWindowSeconds", 60);

    static string ResolveClientPartitionKey(HttpContext ctx)
        => ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    options.AddPolicy("auth-login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ResolveClientPartitionKey(ctx),
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, loginLimit),
            Window = TimeSpan.FromSeconds(Math.Max(1, loginWindowSeconds)),
            QueueLimit = 0,
            AutoReplenishment = true
        }));

    options.AddPolicy("auth-email", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ResolveClientPartitionKey(ctx),
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, emailLimit),
            Window = TimeSpan.FromSeconds(Math.Max(1, emailWindowSeconds)),
            QueueLimit = 0,
            AutoReplenishment = true
        }));

    options.AddPolicy("auth-token", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ResolveClientPartitionKey(ctx),
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, tokenLimit),
            Window = TimeSpan.FromSeconds(Math.Max(1, tokenWindowSeconds)),
            QueueLimit = 0,
            AutoReplenishment = true
        }));

    options.AddPolicy("behavior-ingest", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ResolveClientPartitionKey(ctx),
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, behaviorIngestLimit),
            Window = TimeSpan.FromSeconds(Math.Max(1, behaviorIngestWindowSeconds)),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie();
// Сесія зберігається в Redis (RedisTicketStore); у cookie лише ключ сесії
builder.Services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
    .Configure<RedisTicketStore>((options, store) =>
    {
        options.SessionStore = store;
        options.Cookie.Name = "FutureMarket.Session";
        options.Cookie.HttpOnly = true;                           // недоступна з JS
        // лише HTTPS; локально в Docker API слухає http://localhost, тому там дозволяємо http
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        options.SlidingExpiration = true;
        // Validate active sessions against the database so blocked/deactivated users or role changes take effect immediately
        options.Events.OnValidatePrincipal = async ctx =>
        {
            var idClaim = ctx.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idClaim, out var userId))
            {
                ctx.RejectPrincipal();
                await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return;
            }

            var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var userState = await db.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.AccountStatus, u.LockoutEnabled, u.LockoutEnd, u.RoleId, u.SecurityStamp })
                .FirstOrDefaultAsync(ctx.HttpContext.RequestAborted);

            var now = DateTimeOffset.UtcNow;
            var isBlockedOrDeactivated = userState is null ||
                userState.AccountStatus is AccountStatus.PermanentlyBlocked or AccountStatus.Deactivated ||
                (userState.AccountStatus == AccountStatus.TemporarilyBlocked && userState.LockoutEnd > now) ||
                (userState.LockoutEnabled && userState.LockoutEnd > now);

            if (isBlockedOrDeactivated)
            {
                ctx.RejectPrincipal();
                await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return;
            }

            // Revoke the session immediately if the user's SecurityStamp changed (e.g. password reset or password change).
            var cookieStamp = ctx.Principal?.FindFirstValue(SessionCookieHelper.SecurityStampClaimType);
            if (!string.IsNullOrEmpty(userState!.SecurityStamp) &&
                !string.Equals(cookieStamp, userState.SecurityStamp, StringComparison.Ordinal))
            {
                ctx.RejectPrincipal();
                await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return;
            }

            var expectedRole = userState!.RoleId switch
            {
                1 => UserRole.Admin.ToString(),
                2 => UserRole.Company.ToString(),
                4 => UserRole.Guest.ToString(),
                _ => UserRole.User.ToString()
            };

            var hasCurrentRole = ctx.Principal!.FindAll(ClaimTypes.Role)
                .Any(c => string.Equals(c.Value, expectedRole, StringComparison.OrdinalIgnoreCase));

            if (!hasCurrentRole)
            {
                ctx.RejectPrincipal();
                await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
        // замість редіректу 401/403 повертаємо уніфікований JSON ApiErrorResponse
        options.Events.OnRedirectToLogin = async ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            ctx.Response.ContentType = "application/json";
            var error = new ApiErrorResponse
            {
                Status = StatusCodes.Status401Unauthorized,
                Code = "UNAUTHORIZED",
                Message = "Authentication is required to access this resource.",
                TraceId = Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier,
                Timestamp = DateTimeOffset.UtcNow
            };
            await ctx.Response.WriteAsync(JsonSerializer.Serialize(error, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        };
        options.Events.OnRedirectToAccessDenied = async ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            ctx.Response.ContentType = "application/json";
            var error = new ApiErrorResponse
            {
                Status = StatusCodes.Status403Forbidden,
                Code = "FORBIDDEN",
                Message = "You do not have permission to access this resource.",
                TraceId = Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier,
                Timestamp = DateTimeOffset.UtcNow
            };
            await ctx.Response.WriteAsync(JsonSerializer.Serialize(error, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        };
    });

var app = builder.Build();

app.UseForwardedHeaders();

// Configure the HTTP request pipeline.
app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Future Market API v1");
    options.RoutePrefix = "swagger";
    options.DocumentTitle = "Future Market — API Contract (Swagger UI)";
    options.DisplayRequestDuration();
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseStaticFiles();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<BehaviorCookieMiddleware>();
app.MapControllers();
app.MapHub<ChatHub>("/hubs/chat");

app.MapGet("/api/health", async (AppDbContext db, CancellationToken ct) =>
{
    try
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(3));
        var dbOk = await db.Database.CanConnectAsync(cts.Token);
        return dbOk
            ? Results.Ok(new { status = "healthy", database = "up" })
            : Results.Json(new { status = "unhealthy", database = "down" }, statusCode: 503);
    }
    catch (Exception)
    {
        return Results.Json(new { status = "unhealthy", database = "down" }, statusCode: 503);
    }
})
.WithTags("Health")
.WithSummary("Перевірка стану бекенду та бази даних")
.Produces(StatusCodes.Status200OK)
.Produces(StatusCodes.Status503ServiceUnavailable);

app.Run();