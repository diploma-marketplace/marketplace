using FutureShopBackend.Api;
using FutureShopBackend.Api.Middleware;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Domain.Constants;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Auth;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using System.Security.Claims;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddOpenApi();
builder.Services.AddAppDI(builder.Configuration);

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("172.30.0.0/24"));
});

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("RequireAdmin", policy => policy.RequireRole(AppRoles.Admin, "Admin"));
    options.AddPolicy("RequireCompany", policy => policy.RequireRole(AppRoles.Company, "Company"));
    options.AddPolicy("RequireUser", policy => policy.RequireRole(AppRoles.User, "User"));
    options.AddPolicy("RequireSeller", policy => policy.RequireRole(AppRoles.Admin, "Admin", AppRoles.Company, "Company", AppRoles.User, "User"));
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
                .Select(u => new { u.AccountStatus, u.LockoutEnabled, u.LockoutEnd, u.RoleId })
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
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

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