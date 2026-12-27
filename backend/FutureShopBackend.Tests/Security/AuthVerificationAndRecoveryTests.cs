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
}
