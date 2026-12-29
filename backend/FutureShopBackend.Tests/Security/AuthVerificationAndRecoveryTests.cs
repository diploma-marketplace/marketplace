using FluentAssertions;
using FutureShopBackend.Application.DTO.Auth;
using FutureShopBackend.Application.DTO.Catalog;
using FutureShopBackend.Application.DTO.Commerce;
using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.DTO.Users;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Application.Validation;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Auth;
using FutureShopBackend.Infrastructure.Persistence;
using FutureShopBackend.Infrastructure.Services;
using FutureShopBackend.Tests.TestHelpers;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using System.Text.RegularExpressions;

namespace FutureShopBackend.Tests.Security;

/// <summary>
/// Unit tests for secure email verification, anti-enumeration protection, hashed single-use tokens with TTL,
/// unverified-user action blocking, password recovery (forgot/reset), bcrypt hashing, and SecurityStamp rotation.
/// </summary>
public class AuthVerificationAndRecoveryTests
{
    private sealed class CapturingEmailSender : IEmailSender
    {
        public List<EmailMessage> Sent { get; } = [];

        public Task SendEmailAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            Sent.Add(message);
            return Task.CompletedTask;
        }
    }

    private static Mock<UserManager<ApplicationUser>> CreateUserManagerMock(AppDbContext db)
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        var mgr = new Mock<UserManager<ApplicationUser>>(
            store.Object, null!, new BcryptPasswordHasher(), null!, null!, null!, null!, null!, null!);

        mgr.Setup(m => m.FindByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((string email) =>
                db.Users.FirstOrDefault(u => u.Email != null && u.Email.ToLower() == email.ToLower()));

        mgr.Setup(m => m.FindByIdAsync(It.IsAny<string>()))
            .ReturnsAsync((string id) => int.TryParse(id, out var parsed) ? db.Users.FirstOrDefault(u => u.Id == parsed) : null);

        mgr.Setup(m => m.UpdateAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync((ApplicationUser u) =>
            {
                db.Users.Update(u);
                db.SaveChanges();
                return IdentityResult.Success;
            });

        mgr.Setup(m => m.CreateAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()))
            .ReturnsAsync((ApplicationUser u, string password) =>
            {
                u.PasswordHash = mgr.Object.PasswordHasher.HashPassword(u, password);
                u.SecurityStamp = Guid.NewGuid().ToString("N");
                db.Users.Add(u);
                db.SaveChanges();
                return IdentityResult.Success;
            });

        return mgr;
    }

    private static string ExtractTokenFromEmail(string plainTextBody)
    {
        var match = Regex.Match(plainTextBody, @"token:\s*([A-Za-z0-9\-_]+)");
        match.Success.Should().BeTrue("the rendered auth email should include the raw one-time token");
        return match.Groups[1].Value;
    }

    [Fact]
    public async Task EmailVerification_AntiEnumeration_HashedStorage_SingleUse_AndResendRevocation()
    {
        using var db = TestDbContextFactory.Create(nameof(EmailVerification_AntiEnumeration_HashedStorage_SingleUse_AndResendRevocation));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var unverified = new ApplicationUser
        {
            Id = 50,
            UserName = "newbuyer@test.ua",
            Email = "newbuyer@test.ua",
            EmailConfirmed = false,
            PasswordHash = "hash",
            SecurityStamp = "initial-stamp",
            FullName = "New Buyer",
            RoleId = 3,
            CreatedAt = DateTime.UtcNow
        };
        db.Users.Add(unverified);
        await db.SaveChangesAsync();

        var emailSender = new CapturingEmailSender();
        var renderer = new AuthEmailTemplateRenderer();
        var userManagerMock = CreateUserManagerMock(db);
        var currentUserMock = new Mock<ICurrentUserService>();

        var service = new AuthService(userManagerMock.Object, currentUserMock.Object, db, emailSender, renderer);

        // 1. Anti-enumeration: non-existent email and existing unverified email return the EXACT same response
        var missingResp = await service.RequestEmailVerificationAsync(new RequestEmailVerificationRequest { Email = "ghost@test.ua" });
        var existingResp = await service.RequestEmailVerificationAsync(new RequestEmailVerificationRequest { Email = "newbuyer@test.ua" });

        missingResp.Message.Should().Be(existingResp.Message);
        emailSender.Sent.Should().HaveCount(1);
        emailSender.Sent[0].ToEmail.Should().Be("newbuyer@test.ua");

        var token1 = ExtractTokenFromEmail(emailSender.Sent[0].TextBody);
        var storedToken1 = await db.AuthTokens.SingleAsync(t => t.UserId == 50);

        // Raw token must NEVER be stored in DB — only its 64-char SHA-256 hash
        storedToken1.TokenHash.Should().NotBe(token1);
        storedToken1.TokenHash.Should().Be(AuthSecurityHelpers.HashToken(token1));
        storedToken1.TokenHash.Should().HaveLength(64);
        storedToken1.Status.Should().Be(AuthTokenStatus.Active);
        storedToken1.ExpiresAt.Should().BeAfter(storedToken1.CreatedAt);

        // 2. Resending revokes the previous active token and issues a fresh one
        await service.RequestEmailVerificationAsync(new RequestEmailVerificationRequest { Email = "newbuyer@test.ua" });
        emailSender.Sent.Should().HaveCount(2);
        var token2 = ExtractTokenFromEmail(emailSender.Sent[1].TextBody);
        token2.Should().NotBe(token1);

        (await db.AuthTokens.AsNoTracking().SingleAsync(t => t.Id == storedToken1.Id)).Status.Should().Be(AuthTokenStatus.Revoked);

        // Revoked token1 is rejected
        await FluentActions.Invoking(() => service.ConfirmEmailAsync(new ConfirmEmailRequest
        {
            Email = "newbuyer@test.ua",
            Token = token1
        })).Should().ThrowAsync<BadRequestException>().Where(ex => ex.Code == "INVALID_OR_EXPIRED_TOKEN");

        // 3. Valid token2 confirms email and marks token as Used
        var confirmed = await service.ConfirmEmailAsync(new ConfirmEmailRequest
        {
            Email = "newbuyer@test.ua",
            Token = token2
        });
        confirmed.Message.Should().Contain("confirmed");

        (await db.Users.AsNoTracking().SingleAsync(u => u.Id == 50)).EmailConfirmed.Should().BeTrue();

        // 4. Reusing token2 is strictly rejected
        await FluentActions.Invoking(() => service.ConfirmEmailAsync(new ConfirmEmailRequest
        {
            Email = "newbuyer@test.ua",
            Token = token2
        })).Should().ThrowAsync<BadRequestException>().Where(ex => ex.Code == "INVALID_OR_EXPIRED_TOKEN");
    }

    [Fact]
    public async Task UnverifiedUser_IsBlockedFromSensitiveActions_UntilEmailIsConfirmed()
    {
        using var db = TestDbContextFactory.Create(nameof(UnverifiedUser_IsBlockedFromSensitiveActions_UntilEmailIsConfirmed));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var unverifiedUser = new ApplicationUser
        {
            Id = 51,
            UserName = "unverified@test.ua",
            Email = "unverified@test.ua",
            EmailConfirmed = false,
            PasswordHash = "hash",
            SecurityStamp = "stamp-51",
            FullName = "Unverified User",
            RoleId = 3,
            CreatedAt = DateTime.UtcNow
        };
        db.Users.Add(unverifiedUser);
        db.Products.Add(new Product
        {
            Id = 990,
            SellerId = 30,
            CategoryId = 1,
            Title = "Item",
            Price = 1000m,
            StockQuantity = 5,
            CreatedAt = DateTime.UtcNow
        });
        db.Carts.Add(new Cart
        {
            UserId = 51,
            Items = [new CartItem { ProductId = 990, Quantity = 1 }]
        });
        await db.SaveChangesAsync();

        var currentUserMock = new Mock<ICurrentUserService>();
        currentUserMock.Setup(c => c.IsAuthenticated).Returns(true);
        currentUserMock.Setup(c => c.UserId).Returns(51);
        currentUserMock.Setup(c => c.IsAdmin).Returns(false);

        var catalog = new CatalogService(db, currentUserMock.Object, new Mock<IPhotoUploadService>().Object);
        var commerce = new CommerceService(db, currentUserMock.Object);
        var payment = new PaymentService(db, currentUserMock.Object);
        var userService = new UserService(db, CreateUserManagerMock(db).Object, currentUserMock.Object);

        // Creating a product is blocked (403 EMAIL_NOT_VERIFIED)
        await FluentActions.Invoking(() => catalog.CreateProductAsync(new UpsertProductRequest
        {
            Title = "Blocked Product",
            Description = "Should be blocked before email confirmation.",
            CategoryId = 1,
            PriceUah = 500m,
            Condition = ProductCondition.New,
            StockQuantity = 1,
            ImageUrls = ["https://example.com/a.png"]
        })).Should().ThrowAsync<ForbiddenException>().Where(ex => ex.Code == "EMAIL_NOT_VERIFIED");

        // Placing an order is blocked (403 EMAIL_NOT_VERIFIED)
        await FluentActions.Invoking(() => commerce.CreateOrdersFromCartAsync(new CreateOrderRequest
        {
            PaymentMethod = PaymentMethod.TestCard,
            Shipping = new ShippingDetailsDto
            {
                RecipientFullName = "Unverified User",
                RecipientPhone = "+380991112233",
                DeliveryMethod = DeliveryMethod.Courier,
                City = "Kyiv",
                AddressOrBranch = "Main 1"
            }
        })).Should().ThrowAsync<ForbiddenException>().Where(ex => ex.Code == "EMAIL_NOT_VERIFIED");

        // Initiating payment is blocked (403 EMAIL_NOT_VERIFIED)
        await FluentActions.Invoking(() => payment.InitiateTestPaymentAsync(new InitiateTestPaymentRequest { OrderId = 1 }))
            .Should().ThrowAsync<ForbiddenException>().Where(ex => ex.Code == "EMAIL_NOT_VERIFIED");

        // Submitting seller verification is blocked (403 EMAIL_NOT_VERIFIED)
        await FluentActions.Invoking(() => userService.SubmitVerificationAsync(new SubmitSellerVerificationRequest
        {
            IsSoleProprietor = true,
            LegalEntityName = "FOP Test",
            TaxIdentificationCode = "1234567899",
            LegalAddress = "Kyiv Main 1",
            BankIban = "UA213223130000026007233566001"
        })).Should().ThrowAsync<ForbiddenException>().Where(ex => ex.Code == "EMAIL_NOT_VERIFIED");
    }

    [Fact]
    public async Task PasswordRecovery_InvalidatesPreviousTokens_HashesWithBcrypt_RotatesSecurityStamp_AndBlocksReuseAndExpiredTokens()
    {
        using var db = TestDbContextFactory.Create(nameof(PasswordRecovery_InvalidatesPreviousTokens_HashesWithBcrypt_RotatesSecurityStamp_AndBlocksReuseAndExpiredTokens));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var hasher = new BcryptPasswordHasher();
        var user = new ApplicationUser
        {
            Id = 52,
            UserName = "recover@test.ua",
            Email = "recover@test.ua",
            EmailConfirmed = true,
            SecurityStamp = "old-session-stamp-123",
            FullName = "Recover <script>User</script>",
            RoleId = 3,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = hasher.HashPassword(user, "OldPassword!1");
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var emailSender = new CapturingEmailSender();
        var renderer = new AuthEmailTemplateRenderer();
        var userManagerMock = CreateUserManagerMock(db);
        var currentUserMock = new Mock<ICurrentUserService>();

        var service = new AuthService(userManagerMock.Object, currentUserMock.Object, db, emailSender, renderer);

        // Anti-enumeration check
        var ghostResp = await service.ForgotPasswordAsync(new ForgotPasswordRequest { Email = "nobody@test.ua" });
        var firstResp = await service.ForgotPasswordAsync(new ForgotPasswordRequest { Email = "recover@test.ua" });
        ghostResp.Message.Should().Be(firstResp.Message);

        emailSender.Sent.Should().HaveCount(1);
        // HTML template must escape user name against XSS
        emailSender.Sent[0].HtmlBody.Should().NotContain("<script>");
        var resetToken1 = ExtractTokenFromEmail(emailSender.Sent[0].TextBody);

        // Requesting a second reset invalidates resetToken1
        await service.ForgotPasswordAsync(new ForgotPasswordRequest { Email = "recover@test.ua" });
        emailSender.Sent.Should().HaveCount(2);
        var resetToken2 = ExtractTokenFromEmail(emailSender.Sent[1].TextBody);

        // Old resetToken1 is rejected
        await FluentActions.Invoking(() => service.ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = "recover@test.ua",
            ResetToken = resetToken1,
            NewPassword = "StrongNewPass!2026"
        })).Should().ThrowAsync<BadRequestException>().Where(ex => ex.Code == "INVALID_OR_EXPIRED_TOKEN");

        // Weak password is rejected WITHOUT consuming resetToken2
        await FluentActions.Invoking(() => service.ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = "recover@test.ua",
            ResetToken = resetToken2,
            NewPassword = "weakpassword"
        })).Should().ThrowAsync<BadRequestException>().Where(ex => ex.Code == "VALIDATION_ERROR");

        // Valid strong password succeeds, hashes via bcrypt, and rotates SecurityStamp
        await service.ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = "recover@test.ua",
            ResetToken = resetToken2,
            NewPassword = "StrongNewPass!2026"
        });

        var updatedUser = await db.Users.AsNoTracking().SingleAsync(u => u.Id == 52);
        updatedUser.SecurityStamp.Should().NotBe("old-session-stamp-123");
        updatedUser.SecurityStamp.Should().NotBeNullOrWhiteSpace();
        hasher.VerifyHashedPassword(updatedUser, updatedUser.PasswordHash!, "StrongNewPass!2026")
            .Should().Be(PasswordVerificationResult.Success);
        hasher.VerifyHashedPassword(updatedUser, updatedUser.PasswordHash!, "OldPassword!1")
            .Should().Be(PasswordVerificationResult.Failed);

        // Reusing resetToken2 is strictly forbidden
        await FluentActions.Invoking(() => service.ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = "recover@test.ua",
            ResetToken = resetToken2,
            NewPassword = "AnotherStrong!2026"
        })).Should().ThrowAsync<BadRequestException>().Where(ex => ex.Code == "INVALID_OR_EXPIRED_TOKEN");

        // Expired token is rejected
        var expiredRaw = AuthSecurityHelpers.GenerateSecureToken();
        db.AuthTokens.Add(new AuthToken
        {
            UserId = 52,
            Purpose = AuthTokenPurpose.PasswordReset,
            TokenHash = AuthSecurityHelpers.HashToken(expiredRaw),
            Status = AuthTokenStatus.Active,
            CreatedAt = DateTime.UtcNow.AddHours(-2),
            ExpiresAt = DateTime.UtcNow.AddMinutes(-5)
        });
        await db.SaveChangesAsync();

        await FluentActions.Invoking(() => service.ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = "recover@test.ua",
            ResetToken = expiredRaw,
            NewPassword = "ExpiredAttempt!2026"
        })).Should().ThrowAsync<BadRequestException>().Where(ex => ex.Code == "INVALID_OR_EXPIRED_TOKEN");
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
        }
    }

    private sealed class ThrowingEmailSender : IEmailSender
    {
        public Task SendEmailAsync(EmailMessage message, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Simulated SMTP outage.");
    }

    [Fact]
    public async Task SmtpEmailSender_DoesNotLogPii_AndRejectsHeaderInjection()
    {
        var config = new ConfigurationBuilder().Build();
        var logger = new CapturingLogger<SmtpEmailSender>();
        var sender = new SmtpEmailSender(config, logger);

        await sender.SendEmailAsync(new EmailMessage
        {
            ToEmail = "private-user@test.ua",
            ToName = "Private User",
            Subject = "Sensitive Reset Subject",
            HtmlBody = "<p>Body</p>",
            TextBody = "Body"
        });

        logger.Messages.Should().ContainSingle();
        logger.Messages[0].Should().NotContain("private-user@test.ua");
        logger.Messages[0].Should().NotContain("Sensitive Reset Subject");

        await FluentActions.Invoking(() => sender.SendEmailAsync(new EmailMessage
        {
            ToEmail = "victim@test.ua\r\nBcc: attacker@evil.ua",
            ToName = "Attacker",
            Subject = "Test",
            HtmlBody = "<p>Body</p>",
            TextBody = "Body"
        })).Should().ThrowAsync<ArgumentException>();
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    [InlineData("https://user:pass@futuremarket.ua")]
    [InlineData("https://futuremarket.ua?redirect=evil")]
    [InlineData("https://futuremarket.ua#frag")]
    public void AuthEmailTemplateRenderer_RejectsUnsafeFrontendBaseUrls(string unsafeUrl)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["App:FrontendBaseUrl"] = unsafeUrl })
            .Build();
        var renderer = new AuthEmailTemplateRenderer(config);

        FluentActions.Invoking(() =>
            renderer.RenderEmailVerification("Alice", "alice@test.ua", "token-1234567890abcdef", TimeSpan.FromHours(24)))
            .Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public async Task LoginAsync_UnknownEmail_PerformsDummyHashVerification_ToMitigateTimingEnumeration()
    {
        using var db = TestDbContextFactory.Create(nameof(LoginAsync_UnknownEmail_PerformsDummyHashVerification_ToMitigateTimingEnumeration));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var verifyCalls = 0;
        var innerHasher = new BcryptPasswordHasher();
        var spyHasher = new Mock<IPasswordHasher<ApplicationUser>>();
        spyHasher.Setup(h => h.VerifyHashedPassword(It.IsAny<ApplicationUser>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns((ApplicationUser u, string hashed, string provided) =>
            {
                verifyCalls++;
                return innerHasher.VerifyHashedPassword(u, hashed, provided);
            });

        var store = new Mock<IUserStore<ApplicationUser>>();
        var userManagerMock = new Mock<UserManager<ApplicationUser>>(
            store.Object, null!, spyHasher.Object, null!, null!, null!, null!, null!, null!);
        userManagerMock.Setup(m => m.FindByEmailAsync(It.IsAny<string>())).ReturnsAsync((ApplicationUser?)null);

        var service = new AuthService(
            userManagerMock.Object,
            new Mock<ICurrentUserService>().Object,
            db,
            new CapturingEmailSender(),
            new AuthEmailTemplateRenderer());

        await FluentActions.Invoking(() => service.LoginAsync(new LoginRequest
        {
            Email = "does-not-exist@test.ua",
            Password = "AnyPassword!1"
        })).Should().ThrowAsync<UnauthorizedException>().Where(ex => ex.Code == "INVALID_CREDENTIALS");

        verifyCalls.Should().Be(1, "unknown emails must still perform constant-work password verification");
    }

    [Fact]
    public async Task TemporarilyBlockedUser_CannotTriggerAuthEmailsOrConsumeTokens()
    {
        using var db = TestDbContextFactory.Create(nameof(TemporarilyBlockedUser_CannotTriggerAuthEmailsOrConsumeTokens));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var blocked = new ApplicationUser
        {
            Id = 53,
            UserName = "suspended@test.ua",
            Email = "suspended@test.ua",
            EmailConfirmed = false,
            PasswordHash = "hash",
            SecurityStamp = "stamp-53",
            FullName = "Suspended User",
            RoleId = 3,
            AccountStatus = AccountStatus.TemporarilyBlocked,
            LockoutEnabled = true,
            LockoutEnd = DateTimeOffset.UtcNow.AddHours(2),
            CreatedAt = DateTime.UtcNow
        };
        db.Users.Add(blocked);

        var rawToken = AuthSecurityHelpers.GenerateSecureToken();
        db.AuthTokens.Add(new AuthToken
        {
            UserId = 53,
            Purpose = AuthTokenPurpose.PasswordReset,
            TokenHash = AuthSecurityHelpers.HashToken(rawToken),
            Status = AuthTokenStatus.Active,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddMinutes(30)
        });
        await db.SaveChangesAsync();

        var emailSender = new CapturingEmailSender();
        var service = new AuthService(
            CreateUserManagerMock(db).Object,
            new Mock<ICurrentUserService>().Object,
            db,
            emailSender,
            new AuthEmailTemplateRenderer());

        var verifyResp = await service.RequestEmailVerificationAsync(new RequestEmailVerificationRequest { Email = "suspended@test.ua" });
        var forgotResp = await service.ForgotPasswordAsync(new ForgotPasswordRequest { Email = "suspended@test.ua" });

        verifyResp.Message.Should().Be(AuthService.GenericVerificationSentMessage);
        forgotResp.Message.Should().Be(AuthService.GenericPasswordResetSentMessage);
        emailSender.Sent.Should().BeEmpty();

        await FluentActions.Invoking(() => service.ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = "suspended@test.ua",
            ResetToken = rawToken,
            NewPassword = "NewStrongPass!2026"
        })).Should().ThrowAsync<BadRequestException>().Where(ex => ex.Code == "INVALID_OR_EXPIRED_TOKEN");
    }

    [Fact]
    public async Task AuthService_EmailDeliveryFailureLog_DoesNotExposePurposeOrEmail()
    {
        using var db = TestDbContextFactory.Create(nameof(AuthService_EmailDeliveryFailureLog_DoesNotExposePurposeOrEmail));
        await TestDbContextFactory.SeedTestDataAsync(db);

        db.Users.Add(new ApplicationUser
        {
            Id = 54,
            UserName = "logcheck@test.ua",
            Email = "logcheck@test.ua",
            EmailConfirmed = true,
            PasswordHash = "hash",
            SecurityStamp = "stamp-54",
            FullName = "Log Check",
            RoleId = 3,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var logger = new CapturingLogger<AuthService>();
        var service = new AuthService(
            CreateUserManagerMock(db).Object,
            new Mock<ICurrentUserService>().Object,
            db,
            new ThrowingEmailSender(),
            new AuthEmailTemplateRenderer(),
            logger: logger);

        await service.ForgotPasswordAsync(new ForgotPasswordRequest { Email = "logcheck@test.ua" });

        logger.Messages.Should().ContainSingle();
        logger.Messages[0].Should().NotContain("PasswordReset");
        logger.Messages[0].Should().NotContain("EmailVerification");
        logger.Messages[0].Should().NotContain("logcheck@test.ua");
    }
}
