using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Infrastructure.Auth;
using FutureShopBackend.Infrastructure.Payments;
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

            services.AddIdentityCore<ApplicationUser>(o => o.User.RequireUniqueEmail = true)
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

            // Shopping cart (grouped by seller), wishlist, and order checkout services
            services.AddScoped<CommerceService>();
            services.AddScoped<ICartService>(sp => sp.GetRequiredService<CommerceService>());
            services.AddScoped<IWishlistService>(sp => sp.GetRequiredService<CommerceService>());
            services.AddScoped<IOrderService>(sp => sp.GetRequiredService<CommerceService>());
            // Stripe payment gateway (isolated in Infrastructure) and order payment service
            services.Configure<StripeOptions>(configuration.GetSection(StripeOptions.SectionName));
            services.AddScoped<IPaymentGateway, StripePaymentGateway>();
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
            services.AddScoped<IEmailSender, SmtpEmailSender>();
            services.AddScoped<NotificationService>();
            services.AddScoped<INotificationService>(sp => sp.GetRequiredService<NotificationService>());
            services.AddScoped<IPriceDropNotificationService>(sp => sp.GetRequiredService<NotificationService>());

            return services;
        }
    }
}