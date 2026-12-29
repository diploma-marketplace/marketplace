using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Infrastructure.Auth;
using FutureShopBackend.Infrastructure.Persistence;
using FutureShopBackend.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FutureShopBackend.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructureDI(
            this IServiceCollection services, IConfiguration configuration)
        {
            services.AddDbContext<AppDbContext>(o =>
                o.UseNpgsql(configuration.GetConnectionString("Default"))
                 .UseSnakeCaseNamingConvention());

            services.AddIdentityCore<ApplicationUser>(o =>
                {
                    o.User.RequireUniqueEmail = true;
                    o.Password.RequiredLength = 8;
                    o.Password.RequireDigit = true;
                    o.Password.RequireLowercase = true;
                    o.Password.RequireUppercase = true;
                    o.Password.RequireNonAlphanumeric = true;
                    o.Password.RequiredUniqueChars = 4;
                    o.Lockout.AllowedForNewUsers = true;
                    o.Lockout.MaxFailedAccessAttempts = 5;
                    o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                })
                .AddRoles<ApplicationRole>()
                .AddEntityFrameworkStores<AppDbContext>();

            // Use bcrypt instead of default PBKDF2 (registered after Identity so it overrides the default hasher)
            services.AddScoped<IPasswordHasher<ApplicationUser>, BcryptPasswordHasher>();

            // Redis-backed session ticket store (the session cookie stores only the opaque session key)
            services.AddStackExchangeRedisCache(o =>
                o.Configuration = configuration.GetConnectionString("Redis") ?? "localhost:6379");
            services.AddSingleton<RedisTicketStore>();

            // Current user context accessor for RBAC and resource ownership verification
            services.AddHttpContextAccessor();
            services.AddScoped<ICurrentUserService, CurrentUserService>();
            services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, ProductOwnerAuthorizationHandler>();
            services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, DirectOwnerAuthorizationHandler>();

            // User and public seller profile services
            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<UserService>();
            services.AddScoped<IUserService>(sp => sp.GetRequiredService<UserService>());
            services.AddScoped<ISellerService>(sp => sp.GetRequiredService<UserService>());

            // Catalog, search, filtering, brand, and category services
            services.AddScoped<IPhotoUploadService, PhotoUploadService>();
            services.AddScoped<IBrandService, BrandService>();
            services.AddScoped<CatalogService>();
            services.AddScoped<IProductService>(sp => sp.GetRequiredService<CatalogService>());
            services.AddScoped<ICategoryService>(sp => sp.GetRequiredService<CatalogService>());

            // Shopping cart (grouped by seller), wishlist, order checkout, and sandbox payment services
            services.AddScoped<CommerceService>();
            services.AddScoped<ICartService>(sp => sp.GetRequiredService<CommerceService>());
            services.AddScoped<IWishlistService>(sp => sp.GetRequiredService<CommerceService>());
            services.AddScoped<IOrderService>(sp => sp.GetRequiredService<CommerceService>());
            services.AddScoped<IPaymentService, PaymentService>();

            // Reviews and automatic product/seller rating recalculation service
            services.AddScoped<IReviewService, ReviewService>();

            // Buyer-seller direct messaging conversations
            services.AddScoped<IConversationService, ConversationService>();

            // User complaints, moderation reports, and private platform administration
            services.AddScoped<IReportService, ReportService>();
            services.AddScoped<IAdminService, AdminService>();

            // User notifications, wishlist price-drop alerting, and transactional email delivery
            services.AddSingleton<IPriceDropEmailTemplateRenderer, PriceDropEmailTemplateRenderer>();
            services.AddSingleton<IAuthEmailTemplateRenderer, AuthEmailTemplateRenderer>();
            services.AddScoped<IEmailSender, SmtpEmailSender>();
            services.AddScoped<NotificationService>();
            services.AddScoped<INotificationService>(sp => sp.GetRequiredService<NotificationService>());
            services.AddScoped<IPriceDropNotificationService>(sp => sp.GetRequiredService<NotificationService>());

            // Behavioral event tracking and recommendation scoring
            services.Configure<FutureShopBackend.Application.Behavior.BehaviorTrackingOptions>(
                configuration.GetSection(FutureShopBackend.Application.Behavior.BehaviorTrackingOptions.SectionName));
            services.Configure<FutureShopBackend.Application.Behavior.RecommendationScoringOptions>(
                configuration.GetSection(FutureShopBackend.Application.Behavior.RecommendationScoringOptions.SectionName));
            services.AddScoped<IBehaviorEventService, BehaviorEventService>();
            services.AddScoped<RecommendationScoringService>();
            services.AddScoped<IRecommendationScoringService, CachedRecommendationScoringService>();
            services.AddHostedService<BehaviorEventCleanupService>();

            return services;
        }
    }
}