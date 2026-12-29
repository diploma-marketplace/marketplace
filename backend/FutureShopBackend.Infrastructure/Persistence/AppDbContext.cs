using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System.Text.Json;

namespace FutureShopBackend.Infrastructure.Persistence;

public class AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, int>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<ProductPriceHistory> ProductPriceHistories => Set<ProductPriceHistory>();
    public DbSet<ProductAttribute> Attributes => Set<ProductAttribute>();
    public DbSet<ProductAttributeValue> ProductAttributeValues => Set<ProductAttributeValue>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<WishlistItem> Wishlists => Set<WishlistItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<PlatformSetting> PlatformSettings => Set<PlatformSetting>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<SellerVerificationRequest> SellerVerificationRequests => Set<SellerVerificationRequest>();
    public DbSet<AuthToken> AuthTokens => Set<AuthToken>();
    public DbSet<BehaviorEvent> BehaviorEvents => Set<BehaviorEvent>();

    // Converts an Enum value to a lowercase string representation ("pending", "fop", "new", etc.)
    private static ValueConverter<TEnum, string> Lower<TEnum>() where TEnum : struct, Enum
        => new(v => v.ToString().ToLowerInvariant(), s => Enum.Parse<TEnum>(s, true));

    // Persists List<string> collections as JSON text so PostgreSQL and EF InMemory behave identically.
    private static readonly ValueConverter<List<string>, string> StringListJsonConverter = new(
        v => JsonSerializer.Serialize(v ?? new List<string>(), (JsonSerializerOptions?)null),
        v => string.IsNullOrWhiteSpace(v)
            ? new List<string>()
            : JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>());

    private static readonly ValueComparer<List<string>> StringListValueComparer = new(
        (c1, c2) => (c1 ?? new List<string>()).SequenceEqual(c2 ?? new List<string>()),
        c => (c ?? new List<string>()).Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
        c => (c ?? new List<string>()).ToList());

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b); // Identity tables (asp_net_*), snake_case naming via UseSnakeCaseNamingConvention()

        // ───────── ROLES (+ seed: admin, company, user, guest) ─────────
        b.Entity<ApplicationRole>(e =>
        {
            e.HasData(
                new ApplicationRole { Id = 1, Name = "admin", NormalizedName = "ADMIN", ConcurrencyStamp = "role-admin-v1" },
                new ApplicationRole { Id = 2, Name = "company", NormalizedName = "COMPANY", ConcurrencyStamp = "role-company-v1" },
                new ApplicationRole { Id = 3, Name = "user", NormalizedName = "USER", ConcurrencyStamp = "role-user-v1" },
                new ApplicationRole { Id = 4, Name = "guest", NormalizedName = "GUEST", ConcurrencyStamp = "role-guest-v1" });
        });

        // ───────── USERS ─────────
        b.Entity<ApplicationUser>(e =>
        {
            e.Property(u => u.UserName).IsRequired();
            e.Property(u => u.Email).IsRequired();
            e.Property(u => u.PasswordHash).IsRequired();
            e.Property(u => u.FullName).IsRequired().HasMaxLength(200);
            e.Property(u => u.AvatarUrl).HasMaxLength(500);
            e.Property(u => u.SellerType).HasConversion(Lower<SellerType>()).HasMaxLength(20);
            e.Property(u => u.AccountStatus).HasConversion(Lower<AccountStatus>()).HasMaxLength(30)
                .HasDefaultValue(AccountStatus.Active)
                .HasSentinel(AccountStatus.Active);
            e.Property(u => u.VerificationStatus).HasConversion(Lower<VerificationStatus>()).HasMaxLength(20)
                .HasDefaultValue(VerificationStatus.NotSubmitted);
            e.Property(u => u.CompanyName).HasMaxLength(200);
            e.Property(u => u.TaxIdentificationCode).HasMaxLength(20);
            e.Property(u => u.Address).HasMaxLength(300);
            e.Property(u => u.BankIban).HasMaxLength(34);
            e.Property(u => u.WebsiteUrl).HasMaxLength(500);
            e.Property(u => u.TelegramUrl).HasMaxLength(200);
            e.Property(u => u.InstagramUrl).HasMaxLength(200);
            e.Property(u => u.FacebookUrl).HasMaxLength(200);
            e.Property(u => u.PreferredLanguage).HasConversion(Lower<InterfaceLanguage>()).HasMaxLength(10)
                .HasDefaultValue(InterfaceLanguage.Uk);
            e.Property(u => u.PreferredTheme).HasConversion(Lower<ThemeMode>()).HasMaxLength(20)
                .HasDefaultValue(ThemeMode.System)
                .HasSentinel(ThemeMode.System);
            e.Property(u => u.Rating).HasPrecision(3, 2).HasDefaultValue(0m);
            e.Property(u => u.CreatedAt).HasDefaultValueSql("now()");

            // Unique index on NormalizedEmail (Identity's default index is non-unique)
            e.HasIndex(u => u.NormalizedEmail).IsUnique();

            e.HasOne(u => u.Role).WithMany(r => r.Users)
                .HasForeignKey(u => u.RoleId).OnDelete(DeleteBehavior.Restrict);
        });

        // ───────── CATEGORIES ─────────
        b.Entity<Category>(e =>
        {
            e.ToTable("categories");
            e.Property(c => c.Name).IsRequired().HasMaxLength(150);
            e.Property(c => c.Slug).IsRequired().HasMaxLength(200);
            e.HasIndex(c => c.Slug).IsUnique();

            e.HasOne(c => c.Parent).WithMany(c => c.Children)
                .HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.Restrict);
        });

        // ───────── BRANDS ─────────
        b.Entity<Brand>(e =>
        {
            e.ToTable("brands");
            e.Property(br => br.Name).IsRequired().HasMaxLength(120);
            e.Property(br => br.Slug).IsRequired().HasMaxLength(120);
            e.Property(br => br.LogoUrl).HasMaxLength(500);
            e.HasIndex(br => br.Slug).IsUnique();
        });

        // ───────── PRODUCTS ─────────
        b.Entity<Product>(e =>
        {
            e.ToTable("products", t =>
            {
                t.HasCheckConstraint("ck_products_price_positive", "price > 0");
                t.HasCheckConstraint("ck_products_stock_non_negative", "stock_quantity >= 0");
                t.HasCheckConstraint("ck_products_views_count_non_negative", "views_count >= 0");
            });

            e.Property(p => p.Title).IsRequired().HasMaxLength(300);
            e.Property(p => p.Sku).HasMaxLength(100);
            e.HasIndex(p => p.Sku);
            e.Property(p => p.Description).HasColumnType("text");
            e.Property(p => p.Price).HasPrecision(12, 2);
            e.Property(p => p.Condition).HasConversion(Lower<ProductCondition>()).HasMaxLength(20)
                .HasDefaultValue(ProductCondition.New);
            e.Property(p => p.Status).HasConversion(Lower<ProductStatus>()).HasMaxLength(30)
                .HasDefaultValue(ProductStatus.Active)
                .HasSentinel(ProductStatus.Active);
            e.Property(p => p.IsMarketplace).HasDefaultValue(false);
            e.Property(p => p.Rating).HasPrecision(3, 2).HasDefaultValue(0m);
            e.Property(p => p.ReviewsCount).HasDefaultValue(0);
            e.Property(p => p.ViewsCount).HasDefaultValue(0L);
            e.Property(p => p.IsDeleted).HasDefaultValue(false);
            e.Property(p => p.CreatedAt).HasDefaultValueSql("now()");

            e.HasOne(p => p.Seller).WithMany(u => u.Products)
                .HasForeignKey(p => p.SellerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(p => p.Category).WithMany(c => c.Products)
                .HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(p => p.Brand).WithMany(br => br.Products)
                .HasForeignKey(p => p.BrandId).OnDelete(DeleteBehavior.SetNull);
        });

        // ───────── PRODUCT_IMAGES ─────────
        b.Entity<ProductImage>(e =>
        {
            e.ToTable("product_images");
            e.Property(i => i.FilePath).IsRequired().HasMaxLength(500);
            e.Property(i => i.SortOrder).HasDefaultValue(0);

            e.HasOne(i => i.Product).WithMany(p => p.Images)
                .HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        // ───────── ATTRIBUTES ─────────
        b.Entity<ProductAttribute>(e =>
        {
            e.ToTable("attributes");
            e.Property(a => a.Name).IsRequired().HasMaxLength(150);
            e.Property(a => a.Unit).HasMaxLength(32);
            e.Property(a => a.DataType).HasConversion(Lower<AttributeDataType>()).HasMaxLength(20)
                .HasDefaultValue(AttributeDataType.Text)
                .HasSentinel(AttributeDataType.Text);
            e.Property(a => a.IsRequired).HasDefaultValue(false);
            e.Property(a => a.IsFilterable).HasDefaultValue(true).HasSentinel(true);
            e.Property(a => a.IsComparable).HasDefaultValue(true).HasSentinel(true);
            e.Property(a => a.AllowedValues)
                .HasConversion(StringListJsonConverter, StringListValueComparer)
                .HasColumnType("text")
                .HasDefaultValueSql("'[]'");

            e.HasOne(a => a.Category).WithMany(c => c.Attributes)
                .HasForeignKey(a => a.CategoryId).OnDelete(DeleteBehavior.Cascade);
        });

        // ───────── PRODUCT_ATTRIBUTE_VALUES ─────────
        b.Entity<ProductAttributeValue>(e =>
        {
            e.ToTable("product_attribute_values");
            e.Property(v => v.Value).IsRequired().HasMaxLength(500);
            e.HasIndex(v => new { v.ProductId, v.AttributeId }).IsUnique();

            e.HasOne(v => v.Product).WithMany(p => p.AttributeValues)
                .HasForeignKey(v => v.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(v => v.Attribute).WithMany(a => a.Values)
                .HasForeignKey(v => v.AttributeId).OnDelete(DeleteBehavior.Restrict);
        });

        // ───────── CARTS ─────────
        b.Entity<Cart>(e =>
        {
            e.ToTable("carts");
            e.HasIndex(c => c.UserId).IsUnique();

            e.HasOne(c => c.User).WithOne(u => u.Cart)
                .HasForeignKey<Cart>(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // ───────── CART_ITEMS ─────────
        b.Entity<CartItem>(e =>
        {
            e.ToTable("cart_items", t => t.HasCheckConstraint("ck_cart_items_quantity_positive", "quantity > 0"));
            e.HasIndex(i => new { i.CartId, i.ProductId }).IsUnique();

            e.HasOne(i => i.Cart).WithMany(c => c.Items)
                .HasForeignKey(i => i.CartId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(i => i.Product).WithMany()
                .HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        // ───────── WISHLISTS ─────────
        b.Entity<WishlistItem>(e =>
        {
            e.ToTable("wishlists");
            e.HasIndex(w => new { w.UserId, w.ProductId }).IsUnique();
            e.Property(w => w.PriceAtAddition).HasPrecision(12, 2).HasDefaultValue(0m);
            e.Property(w => w.TrackPriceDrop).HasDefaultValue(true).HasSentinel(true);
            e.Property(w => w.CreatedAt).HasDefaultValueSql("now()");

            e.HasOne(w => w.User).WithMany(u => u.WishlistItems)
                .HasForeignKey(w => w.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(w => w.Product).WithMany()
                .HasForeignKey(w => w.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        // ───────── ORDERS ─────────
        b.Entity<Order>(e =>
        {
            e.ToTable("orders", t => t.HasCheckConstraint("ck_orders_total_price_non_negative", "total_price >= 0"));
            e.Property(o => o.TotalPrice).HasPrecision(12, 2);
            e.Property(o => o.ShippingAddress).IsRequired().HasMaxLength(500);
            e.Property(o => o.PaymentMethod).HasConversion(Lower<PaymentMethod>()).HasMaxLength(30)
                .HasDefaultValue(PaymentMethod.TestCard)
                .HasSentinel(PaymentMethod.TestCard);
            e.Property(o => o.PaymentStatus).HasConversion(Lower<PaymentStatus>()).HasMaxLength(20)
                .HasDefaultValue(PaymentStatus.Pending);
            e.Property(o => o.OrderStatus).HasConversion(Lower<OrderStatus>()).HasMaxLength(20)
                .HasDefaultValue(OrderStatus.Created);
            e.Property(o => o.CreatedAt).HasDefaultValueSql("now()");

            e.HasOne(o => o.User).WithMany(u => u.Orders)
                .HasForeignKey(o => o.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        // ───────── ORDER_ITEMS ─────────
        b.Entity<OrderItem>(e =>
        {
            e.ToTable("order_items", t =>
            {
                t.HasCheckConstraint("ck_order_items_quantity_positive", "quantity > 0");
                t.HasCheckConstraint("ck_order_items_price_positive", "price_at_purchase > 0");
            });
            e.Property(i => i.PriceAtPurchase).HasPrecision(12, 2);
            e.Property(i => i.OrderStatus).HasConversion(Lower<OrderStatus>()).HasMaxLength(20)
                .HasDefaultValue(OrderStatus.Created);
            e.Property(i => i.TrackingNumber).HasMaxLength(100);

            e.HasOne(i => i.Order).WithMany(o => o.Items)
                .HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(i => i.Product).WithMany()
                .HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(i => i.Seller).WithMany(u => u.SoldOrderItems)
                .HasForeignKey(i => i.SellerId).OnDelete(DeleteBehavior.Restrict);
        });

        // ───────── REVIEWS ─────────
        b.Entity<Review>(e =>
        {
            e.ToTable("reviews", t =>
            {
                t.HasCheckConstraint("ck_reviews_rating_range", "rating BETWEEN 1 AND 5");
                t.HasCheckConstraint("ck_reviews_single_target", "num_nonnulls(product_id, seller_id) >= 1");
            });
            e.Property(r => r.Comment).HasColumnType("text");
            e.Property(r => r.Pros).HasMaxLength(500);
            e.Property(r => r.Cons).HasMaxLength(500);
            e.Property(r => r.SellerReply).HasMaxLength(2000);
            e.Property(r => r.CreatedAt).HasDefaultValueSql("now()");

            e.HasOne(r => r.User).WithMany(u => u.WrittenReviews)
                .HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(r => r.Product).WithMany(p => p.Reviews)
                .HasForeignKey(r => r.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(r => r.Seller).WithMany(u => u.ReceivedReviews)
                .HasForeignKey(r => r.SellerId).OnDelete(DeleteBehavior.Restrict);
        });

        // ───────── REPORTS ─────────
        b.Entity<Report>(e =>
        {
            e.ToTable("reports");
            e.Property(r => r.TargetType).HasConversion(Lower<ReportTargetType>()).HasMaxLength(20);
            e.Property(r => r.Reason).IsRequired().HasMaxLength(200);
            e.Property(r => r.Comment).HasColumnType("text");
            e.Property(r => r.ScreenshotUrls)
                .HasConversion(StringListJsonConverter, StringListValueComparer)
                .HasColumnType("text")
                .HasDefaultValueSql("'[]'");
            e.Property(r => r.Status).HasConversion(Lower<ReportStatus>()).HasMaxLength(20)
                .HasDefaultValue(ReportStatus.Pending);
            e.Property(r => r.CreatedAt).HasDefaultValueSql("now()");

            e.HasIndex(r => new { r.TargetType, r.TargetId });

            e.HasOne(r => r.User).WithMany()
                .HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // ───────── AUDIT_LOGS ─────────
        b.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_logs");
            e.Property(a => a.ActorEmail).IsRequired().HasMaxLength(256);
            e.Property(a => a.Action).IsRequired().HasMaxLength(100);
            e.Property(a => a.TargetEntityType).IsRequired().HasMaxLength(100);
            e.Property(a => a.TargetEntityId).IsRequired().HasMaxLength(100);
            e.Property(a => a.Details).HasColumnType("text");
            e.Property(a => a.OccurredAt).HasDefaultValueSql("now()");

            e.HasIndex(a => a.OccurredAt);

            e.HasOne(a => a.ActorUser).WithMany()
                .HasForeignKey(a => a.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        });

        // ───────── PLATFORM_SETTINGS (singleton row Id = 1) ─────────
        b.Entity<PlatformSetting>(e =>
        {
            e.ToTable("platform_settings", t =>
            {
                t.HasCheckConstraint("ck_platform_settings_user_limit_positive", "default_user_active_listings_limit > 0");
                t.HasCheckConstraint("ck_platform_settings_fop_limit_positive", "verified_fop_active_listings_limit > 0");
                t.HasCheckConstraint("ck_platform_settings_commission_range", "commission_percentage >= 0 AND commission_percentage <= 100");
            });

            e.Property(s => s.DefaultUserActiveListingsLimit).HasDefaultValue(20);
            e.Property(s => s.VerifiedFopActiveListingsLimit).HasDefaultValue(200);
            e.Property(s => s.CommissionPercentage).HasPrecision(5, 2).HasDefaultValue(5.0m);
            e.Property(s => s.EnabledDeliveryMethods).IsRequired().HasMaxLength(200);
            e.Property(s => s.EnabledPaymentMethods).IsRequired().HasMaxLength(200);
            e.Property(s => s.UpdatedAt).HasDefaultValueSql("now()");

            e.HasData(new PlatformSetting
            {
                Id = 1,
                DefaultUserActiveListingsLimit = 20,
                VerifiedFopActiveListingsLimit = 200,
                CommissionPercentage = 5.0m,
                EnabledDeliveryMethods = "Courier,PostOffice,Pickup",
                EnabledPaymentMethods = "TestCard,CashOnDelivery",
                UpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            });
        });

        // ───────── PRODUCT_PRICE_HISTORIES ─────────
        b.Entity<ProductPriceHistory>(e =>
        {
            e.ToTable("product_price_histories");
            e.Property(h => h.OldPrice).HasPrecision(12, 2);
            e.Property(h => h.NewPrice).HasPrecision(12, 2);
            e.Property(h => h.ChangedAt).HasDefaultValueSql("now()");

            e.HasIndex(h => new { h.ProductId, h.ChangedAt });

            e.HasOne(h => h.Product).WithMany(p => p.PriceHistories)
                .HasForeignKey(h => h.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        // ───────── NOTIFICATIONS ─────────
        b.Entity<Notification>(e =>
        {
            e.ToTable("notifications");
            e.Property(n => n.Title).IsRequired().HasMaxLength(200);
            e.Property(n => n.Message).IsRequired().HasMaxLength(1000);
            e.Property(n => n.Type).IsRequired().HasMaxLength(50);
            e.Property(n => n.RelatedEntityType).HasMaxLength(50);
            e.Property(n => n.EventKey).HasMaxLength(120);
            e.Property(n => n.IsRead).HasDefaultValue(false);
            e.Property(n => n.CreatedAt).HasDefaultValueSql("now()");

            e.HasIndex(n => n.UserId);
            e.HasIndex(n => new { n.UserId, n.IsRead });
            e.HasIndex(n => new { n.UserId, n.EventKey })
                .IsUnique()
                .HasFilter("event_key IS NOT NULL");

            e.HasOne(n => n.User).WithMany()
                .HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // ───────── CONVERSATIONS ─────────
        b.Entity<Conversation>(e =>
        {
            e.ToTable("conversations");
            e.Property(c => c.CreatedAt).HasDefaultValueSql("now()");
            e.Property(c => c.LastMessageAt).HasDefaultValueSql("now()");

            e.HasIndex(c => new { c.ProductId, c.BuyerId, c.SellerId }).IsUnique();
            e.HasIndex(c => c.BuyerId);
            e.HasIndex(c => c.SellerId);

            e.HasOne(c => c.Product).WithMany()
                .HasForeignKey(c => c.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.Buyer).WithMany()
                .HasForeignKey(c => c.BuyerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.Seller).WithMany()
                .HasForeignKey(c => c.SellerId).OnDelete(DeleteBehavior.Restrict);
        });

        // ───────── MESSAGES ─────────
        b.Entity<Message>(e =>
        {
            e.ToTable("messages");
            e.Property(m => m.Content).IsRequired().HasMaxLength(2000);
            e.Property(m => m.IsRead).HasDefaultValue(false);
            e.Property(m => m.CreatedAt).HasDefaultValueSql("now()");

            e.HasIndex(m => new { m.ConversationId, m.CreatedAt });
            e.HasIndex(m => new { m.ConversationId, m.IsRead });

            e.HasOne(m => m.Conversation).WithMany(c => c.Messages)
                .HasForeignKey(m => m.ConversationId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(m => m.Sender).WithMany()
                .HasForeignKey(m => m.SenderId).OnDelete(DeleteBehavior.Restrict);
        });

        // ───────── SELLER VERIFICATION REQUESTS ─────────
        b.Entity<SellerVerificationRequest>(e =>
        {
            e.ToTable("seller_verification_requests");
            e.Property(v => v.SellerType).HasConversion(Lower<SellerType>()).HasMaxLength(20);
            e.Property(v => v.LegalEntityName).IsRequired().HasMaxLength(200);
            e.Property(v => v.TaxIdentificationCode).IsRequired().HasMaxLength(20);
            e.Property(v => v.LegalAddress).IsRequired().HasMaxLength(300);
            e.Property(v => v.BankIban).IsRequired().HasMaxLength(34);
            e.Property(v => v.Status).HasConversion(Lower<VerificationStatus>()).HasMaxLength(20)
                .HasDefaultValue(VerificationStatus.Pending)
                .HasSentinel(VerificationStatus.Pending);
            e.Property(v => v.ReviewerComment).HasMaxLength(1000);
            e.Property(v => v.SubmittedAt).HasDefaultValueSql("now()");

            e.HasIndex(v => new { v.UserId, v.SubmittedAt });
            e.HasIndex(v => v.Status);

            e.HasOne(v => v.User).WithMany(u => u.VerificationRequests)
                .HasForeignKey(v => v.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(v => v.ReviewedByUser).WithMany()
                .HasForeignKey(v => v.ReviewedByUserId).OnDelete(DeleteBehavior.SetNull);
        });

        // ───────── PAYMENT TRANSACTIONS (SANDBOX ONLY) ─────────
        b.Entity<PaymentTransaction>(e =>
        {
            e.ToTable("payment_transactions", t =>
            {
                t.HasCheckConstraint("ck_payment_transactions_amount_positive", "amount > 0");
                t.HasCheckConstraint("ck_payment_transactions_sandbox_only", "is_sandbox = true");
            });

            e.Property(p => p.Amount).HasPrecision(12, 2);
            e.Property(p => p.PaymentMethod).HasConversion(Lower<PaymentMethod>()).HasMaxLength(30)
                .HasDefaultValue(PaymentMethod.TestCard)
                .HasSentinel(PaymentMethod.TestCard);
            e.Property(p => p.Status).HasConversion(Lower<PaymentStatus>()).HasMaxLength(20)
                .HasDefaultValue(PaymentStatus.Pending)
                .HasSentinel(PaymentStatus.Pending);
            e.Property(p => p.IsSandbox).HasDefaultValue(true).HasSentinel(true);
            e.Property(p => p.SandboxTransactionReference).IsRequired().HasMaxLength(64);
            e.Property(p => p.SandboxToken).HasMaxLength(128);
            e.Property(p => p.FailureReason).HasMaxLength(300);
            e.Property(p => p.CreatedAt).HasDefaultValueSql("now()");

            e.HasIndex(p => p.SandboxTransactionReference).IsUnique();
            e.HasIndex(p => new { p.OrderId, p.CreatedAt });
            e.HasIndex(p => new { p.UserId, p.CreatedAt });

            e.HasOne(p => p.Order).WithMany(o => o.PaymentTransactions)
                .HasForeignKey(p => p.OrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(p => p.User).WithMany()
                .HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        // ───────── AUTH TOKENS (HASHED ONE-TIME TOKENS WITH TTL) ─────────
        b.Entity<AuthToken>(e =>
        {
            e.ToTable("auth_tokens", t =>
                t.HasCheckConstraint("ck_auth_tokens_expires_after_created", "expires_at > created_at"));

            e.Property(t => t.Purpose).HasConversion(Lower<AuthTokenPurpose>()).HasMaxLength(32);
            e.Property(t => t.TokenHash).IsRequired().HasMaxLength(64);
            e.Property(t => t.Status).HasConversion(Lower<AuthTokenStatus>()).HasMaxLength(20)
                .HasDefaultValue(AuthTokenStatus.Active)
                .HasSentinel(AuthTokenStatus.Active);
            e.Property(t => t.CreatedAt).HasDefaultValueSql("now()");
            e.Property(t => t.RequestedFromIp).HasMaxLength(64);

            e.HasIndex(t => t.TokenHash).IsUnique();
            e.HasIndex(t => new { t.UserId, t.Purpose, t.Status });
            e.HasIndex(t => t.ExpiresAt);

            e.HasOne(t => t.User).WithMany()
                .HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // ───────── BEHAVIOR EVENTS (RECOMMENDATION SIGNALS) ─────────
        b.Entity<BehaviorEvent>(e =>
        {
            e.ToTable("behavior_events");

            e.Property(ev => ev.AnonymousId).HasMaxLength(32);
            e.Property(ev => ev.EventType).HasConversion(Lower<BehaviorEventType>()).HasMaxLength(30);
            e.Property(ev => ev.SearchQuery).HasMaxLength(200);
            e.Property(ev => ev.FiltersJson).HasMaxLength(2000);
            e.Property(ev => ev.Source).HasMaxLength(50);
            e.Property(ev => ev.CreatedAt).HasDefaultValueSql("now()");

            e.HasIndex(ev => new { ev.AnonymousId, ev.CreatedAt });
            e.HasIndex(ev => new { ev.UserId, ev.CreatedAt });
            e.HasIndex(ev => new { ev.ProductId, ev.EventType, ev.CreatedAt });
            e.HasIndex(ev => ev.CreatedAt);

            e.HasOne(ev => ev.User).WithMany()
                .HasForeignKey(ev => ev.UserId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(ev => ev.Product).WithMany()
                .HasForeignKey(ev => ev.ProductId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(ev => ev.Category).WithMany()
                .HasForeignKey(ev => ev.CategoryId).OnDelete(DeleteBehavior.SetNull);
        });
    }
}
