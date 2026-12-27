using FutureShopBackend.Application.DTO.Auth;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Application.Validation;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FutureShopBackend.Infrastructure.Services;

/// <summary>
/// Handles account registration, authentication, email verification, and password recovery.
/// One-time verification and reset tokens are generated with a CSPRNG, bounded by TTL, and persisted only as SHA-256 hashes.
/// </summary>
public sealed class AuthService(
    UserManager<ApplicationUser> users,
    ICurrentUserService currentUser,
    AppDbContext db,
    IEmailSender emailSender,
    IAuthEmailTemplateRenderer emailTemplateRenderer,
    IHttpContextAccessor? httpContextAccessor = null,
    ILogger<AuthService>? logger = null) : IAuthService
{
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan RememberMeLifetime = TimeSpan.FromDays(14);
    public static readonly TimeSpan EmailVerificationTtl = TimeSpan.FromHours(24);
    public static readonly TimeSpan PasswordResetTtl = TimeSpan.FromMinutes(30);
    private const int MaxAuthEmailsPer15Minutes = 5;

    public const string GenericVerificationSentMessage =
        "If an account with that email exists and is not yet verified, a verification email has been sent.";

    public const string GenericPasswordResetSentMessage =
        "If an account with that email exists, password reset instructions have been sent.";

    public async Task<AuthSessionResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        if (request.Role == UserRole.Admin)
            throw new ForbiddenException("Admin accounts cannot be self-registered.");
        if (request.Role == UserRole.Guest)
            throw new BadRequestException("Guest accounts cannot be registered.", "INVALID_ROLE");
        if (request.Role == UserRole.Company && request.CompanyDetails is null)
            throw new BadRequestException("Company details are required for company accounts.", "VALIDATION_ERROR");

        var complexityErrors = AuthSecurityHelpers.ValidatePasswordComplexity(request.Password);
        if (complexityErrors.Count > 0)
        {
            throw new BadRequestException(
                "Password does not meet security requirements.",
                "VALIDATION_ERROR",
                new Dictionary<string, string[]> { ["password"] = complexityErrors.ToArray() });
        }

        string? normalizedEdrpou = null;
        if (request.Role == UserRole.Company && request.CompanyDetails is not null)
        {
            normalizedEdrpou = request.CompanyDetails.EdrpouCode.Trim();
            if (!TaxCodeValidator.IsValidEdrpou(normalizedEdrpou))
            {
                throw new BadRequestException(
                    "EDRPOU for Company must be a valid 8-digit code.",
                    "INVALID_TAX_CODE");
            }
        }

        var normalizedEmail = request.Email.Trim();
        var user = new ApplicationUser
        {
            UserName = normalizedEmail,
            Email = normalizedEmail,
            EmailConfirmed = false,
            PhoneNumber = request.PhoneNumber,
            FullName = request.FullName,
            RoleId = ServiceHelpers.MapRoleToId(request.Role),
            SellerType = request.Role == UserRole.Company ? SellerType.Company : null,
            CompanyName = request.CompanyDetails?.CompanyName,
            TaxIdentificationCode = normalizedEdrpou,
            Address = request.CompanyDetails?.LegalAddress,
            WebsiteUrl = request.CompanyDetails?.WebsiteUrl,
            VerificationStatus = request.Role == UserRole.Company && request.CompanyDetails is not null
                ? VerificationStatus.Pending
                : VerificationStatus.NotSubmitted,
            VerificationSubmittedAt = request.Role == UserRole.Company && request.CompanyDetails is not null
                ? DateTime.UtcNow
                : null,
            CreatedAt = DateTime.UtcNow
        };

        var result = await users.CreateAsync(user, request.Password);

        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
                throw new ConflictException("An account with this email already exists.", "EMAIL_TAKEN");

            throw new BadRequestException(
                "Registration failed.", "VALIDATION_ERROR",
                new Dictionary<string, string[]> { ["password"] = result.Errors.Select(e => e.Description).ToArray() });
        }

        // Automatically issue and send the initial email verification token without blocking registration on mail failure.
        await IssueAndSendTokenAsync(user, AuthTokenPurpose.EmailVerification, EmailVerificationTtl, swallowEmailFailure: true, ct);

        var expires = DateTimeOffset.UtcNow.Add(SessionLifetime);
        return ToResponse(user, request.Role, expires);
    }

    public async Task<AuthSessionResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());

        // Return an identical error for unknown email and invalid password to prevent user enumeration.
        if (user is null)
            throw new UnauthorizedException("Invalid email or password.", "INVALID_CREDENTIALS");

        if (user.AccountStatus == AccountStatus.Deactivated)
            throw new ForbiddenException("Account has been deactivated.", "ACCOUNT_DEACTIVATED");

        if (user.AccountStatus == AccountStatus.PermanentlyBlocked)
            throw new ForbiddenException("Account is permanently blocked.", "ACCOUNT_BLOCKED");

        if ((user.AccountStatus == AccountStatus.TemporarilyBlocked && user.LockoutEnd > DateTimeOffset.UtcNow) ||
            await users.IsLockedOutAsync(user))
            throw new ForbiddenException("Account is temporarily blocked.", "ACCOUNT_BLOCKED");

        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            await users.AccessFailedAsync(user);
            throw new UnauthorizedException("Invalid email or password.", "INVALID_CREDENTIALS");
        }

        if (await users.GetAccessFailedCountAsync(user) > 0)
            await users.ResetAccessFailedCountAsync(user);

        var role = ServiceHelpers.MapIdToRole(user.RoleId);
        var expires = DateTimeOffset.UtcNow.Add(request.RememberMe ? RememberMeLifetime : SessionLifetime);

        return ToResponse(user, role, expires);
    }

    public async Task<AuthSessionResponse> GetCurrentSessionAsync(int userId, CancellationToken ct = default)
    {
        // The requested account must belong to the authenticated server-side session.
        // The owner id is never trusted from a request body or route.
        currentUser.EnsureOwner(userId);

        var user = await users.FindByIdAsync(userId.ToString())
            ?? throw new UnauthorizedException();

        var role = ServiceHelpers.MapIdToRole(user.RoleId);
        return ToResponse(user, role, DateTimeOffset.UtcNow.Add(SessionLifetime));
    }

    public async Task<MessageResponse> RequestEmailVerificationAsync(
        RequestEmailVerificationRequest request,
        CancellationToken ct = default)
    {
        var email = request.Email.Trim();
        var user = await users.FindByEmailAsync(email);

        // Return identical 200 response for non-existent, blocked, or already-verified accounts to prevent enumeration.
        if (user is null || user.EmailConfirmed || IsAccountDisabled(user))
        {
            return new MessageResponse { Message = GenericVerificationSentMessage };
        }

        if (await IsAccountEmailRateLimitedAsync(user.Id, AuthTokenPurpose.EmailVerification, ct))
        {
            logger?.LogWarning("Suppressed email verification resend for user #{UserId} due to per-account rate cap.", user.Id);
            return new MessageResponse { Message = GenericVerificationSentMessage };
        }

        await IssueAndSendTokenAsync(user, AuthTokenPurpose.EmailVerification, EmailVerificationTtl, swallowEmailFailure: true, ct);
        return new MessageResponse { Message = GenericVerificationSentMessage };
    }

    public async Task<MessageResponse> ConfirmEmailAsync(
        ConfirmEmailRequest request,
        CancellationToken ct = default)
    {
        var email = request.Email.Trim();
        var user = await users.FindByEmailAsync(email);
        if (user is null || IsAccountDisabled(user))
        {
            throw new BadRequestException("The verification token is invalid or has expired.", "INVALID_OR_EXPIRED_TOKEN");
        }

        var nowUtc = DateTime.UtcNow;
        var matchingToken = await FindActiveValidTokenAsync(user.Id, AuthTokenPurpose.EmailVerification, request.Token, nowUtc, ct)
            ?? throw new BadRequestException("The verification token is invalid or has expired.", "INVALID_OR_EXPIRED_TOKEN");

        matchingToken.Status = AuthTokenStatus.Used;
        matchingToken.ConsumedAt = nowUtc;

        await RevokeOtherActiveTokensAsync(user.Id, AuthTokenPurpose.EmailVerification, matchingToken.Id, nowUtc, ct);

        user.EmailConfirmed = true;
        var updateResult = await users.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            throw new BadRequestException("Failed to confirm email address.", "EMAIL_CONFIRMATION_FAILED");
        }

        await db.SaveChangesAsync(ct);

        return new MessageResponse { Message = "Email address confirmed successfully." };
    }

    public async Task<MessageResponse> VerifyContactAsync(VerifyContactRequest request, CancellationToken ct = default)
    {
        var channel = request.Channel.Trim().ToLowerInvariant();
        if (channel != "email")
        {
            throw new BadRequestException("Only the 'email' verification channel is currently supported.", "UNSUPPORTED_CHANNEL");
        }

        var email = request.Email?.Trim();
        if (string.IsNullOrWhiteSpace(email))
        {
            if (!currentUser.IsAuthenticated || currentUser.UserId is null)
            {
                throw new UnauthorizedException("Authentication or an email address is required to confirm email verification.");
            }

            var authenticatedUser = await users.FindByIdAsync(currentUser.UserId.Value.ToString())
                ?? throw new UnauthorizedException();
            email = authenticatedUser.Email;
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            throw new BadRequestException("Email address is required.", "VALIDATION_ERROR");
        }

        return await ConfirmEmailAsync(new ConfirmEmailRequest
        {
            Email = email,
            Token = request.Code
        }, ct);
    }

    public async Task<MessageResponse> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim();
        var user = await users.FindByEmailAsync(email);

        // Return an identical 200 response regardless of account existence to prevent user enumeration.
        if (user is null || IsAccountDisabled(user))
        {
            return new MessageResponse { Message = GenericPasswordResetSentMessage };
        }

        if (await IsAccountEmailRateLimitedAsync(user.Id, AuthTokenPurpose.PasswordReset, ct))
        {
            logger?.LogWarning("Suppressed password reset email for user #{UserId} due to per-account rate cap.", user.Id);
            return new MessageResponse { Message = GenericPasswordResetSentMessage };
        }

        await IssueAndSendTokenAsync(user, AuthTokenPurpose.PasswordReset, PasswordResetTtl, swallowEmailFailure: true, ct);
        return new MessageResponse { Message = GenericPasswordResetSentMessage };
    }

    public async Task<MessageResponse> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        // Validate password complexity before consuming the one-time token.
        var complexityErrors = AuthSecurityHelpers.ValidatePasswordComplexity(request.NewPassword);
        if (complexityErrors.Count > 0)
        {
            throw new BadRequestException(
                "Password does not meet security requirements.",
                "VALIDATION_ERROR",
                new Dictionary<string, string[]> { ["newPassword"] = complexityErrors.ToArray() });
        }

        var email = request.Email.Trim();
        var user = await users.FindByEmailAsync(email);
        if (user is null || IsAccountDisabled(user))
        {
            throw new BadRequestException("The password reset token is invalid or has expired.", "INVALID_OR_EXPIRED_TOKEN");
        }

        // Also run configured ASP.NET Core Identity password validators when present.
        foreach (var validator in users.PasswordValidators)
        {
            var validationResult = await validator.ValidateAsync(users, user, request.NewPassword);
            if (!validationResult.Succeeded)
            {
                throw new BadRequestException(
                    "Password does not meet security requirements.",
                    "VALIDATION_ERROR",
                    new Dictionary<string, string[]>
                    {
                        ["newPassword"] = validationResult.Errors.Select(e => e.Description).ToArray()
                    });
            }
        }

        var nowUtc = DateTime.UtcNow;
        var matchingToken = await FindActiveValidTokenAsync(user.Id, AuthTokenPurpose.PasswordReset, request.ResetToken, nowUtc, ct)
            ?? throw new BadRequestException("The password reset token is invalid or has expired.", "INVALID_OR_EXPIRED_TOKEN");

        // Hash the new password via ASP.NET Core Identity's configured IPasswordHasher (BcryptPasswordHasher)
        // and rotate SecurityStamp to immediately invalidate all active Session Cookies across all devices.
        user.PasswordHash = users.PasswordHasher.HashPassword(user, request.NewPassword);
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        user.AccessFailedCount = 0;
        if (user.AccountStatus == AccountStatus.Active)
        {
            user.LockoutEnd = null;
        }

        var updateResult = await users.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            throw new BadRequestException(
                "Password reset failed.",
                "PASSWORD_RESET_FAILED",
                new Dictionary<string, string[]>
                {
                    ["newPassword"] = updateResult.Errors.Select(e => e.Description).ToArray()
                });
        }

        // Mark token consumed (single-use) and revoke any remaining active reset tokens for this account.
        matchingToken.Status = AuthTokenStatus.Used;
        matchingToken.ConsumedAt = nowUtc;
        await RevokeOtherActiveTokensAsync(user.Id, AuthTokenPurpose.PasswordReset, matchingToken.Id, nowUtc, ct);

        await db.SaveChangesAsync(ct);

        return new MessageResponse { Message = "Password has been reset successfully. Please sign in with your new password." };
    }

    // ─────────────────────── Private Helpers ───────────────────────

    private async Task IssueAndSendTokenAsync(
        ApplicationUser user,
        AuthTokenPurpose purpose,
        TimeSpan ttl,
        bool swallowEmailFailure,
        CancellationToken ct)
    {
        var nowUtc = DateTime.UtcNow;

        // Invalidate all prior active tokens of the same purpose before issuing a new one.
        var existingActiveTokens = await db.AuthTokens
            .Where(t => t.UserId == user.Id && t.Purpose == purpose && t.Status == AuthTokenStatus.Active)
            .ToListAsync(ct);

        foreach (var staleToken in existingActiveTokens)
        {
            staleToken.Status = AuthTokenStatus.Revoked;
            staleToken.RevokedAt = nowUtc;
        }

        var rawToken = AuthSecurityHelpers.GenerateSecureToken();
        var tokenHash = AuthSecurityHelpers.HashToken(rawToken);
        var clientIp = httpContextAccessor?.HttpContext?.Connection.RemoteIpAddress?.ToString();

        var tokenEntity = new AuthToken
        {
            UserId = user.Id,
            Purpose = purpose,
            TokenHash = tokenHash,
            Status = AuthTokenStatus.Active,
            CreatedAt = nowUtc,
            ExpiresAt = nowUtc.Add(ttl),
            RequestedFromIp = clientIp is { Length: > 64 } ? clientIp[..64] : clientIp
        };

        db.AuthTokens.Add(tokenEntity);
        await db.SaveChangesAsync(ct);

        if (string.IsNullOrWhiteSpace(user.Email))
        {
            return;
        }

        try
        {
            var rendered = purpose == AuthTokenPurpose.EmailVerification
                ? emailTemplateRenderer.RenderEmailVerification(user.FullName, user.Email, rawToken, ttl)
                : emailTemplateRenderer.RenderPasswordReset(user.FullName, user.Email, rawToken, ttl);

            await emailSender.SendEmailAsync(new EmailMessage
            {
                ToEmail = user.Email,
                ToName = user.FullName,
                Subject = rendered.Subject,
                HtmlBody = rendered.HtmlBody,
                TextBody = rendered.PlainTextBody
            }, ct);
        }
        catch (Exception ex) when (swallowEmailFailure)
        {
            logger?.LogError(ex, "Failed to send {Purpose} email to user #{UserId}.", purpose, user.Id);
        }
    }

    private async Task<AuthToken?> FindActiveValidTokenAsync(
        int userId,
        AuthTokenPurpose purpose,
        string rawToken,
        DateTime nowUtc,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return null;
        }

        var candidateHash = AuthSecurityHelpers.HashToken(rawToken);
        var token = await db.AuthTokens
            .FirstOrDefaultAsync(
                t => t.UserId == userId
                    && t.Purpose == purpose
                    && t.Status == AuthTokenStatus.Active
                    && t.TokenHash == candidateHash,
                ct);

        if (token is null || token.ExpiresAt <= nowUtc)
        {
            return null;
        }

        // Verify SHA-256 hash bytes in constant time as an extra defense against timing side channels.
        return AuthSecurityHelpers.VerifyTokenHash(rawToken, token.TokenHash) ? token : null;
    }

    private async Task RevokeOtherActiveTokensAsync(
        int userId,
        AuthTokenPurpose purpose,
        int excludeTokenId,
        DateTime nowUtc,
        CancellationToken ct)
    {
        var others = await db.AuthTokens
            .Where(t => t.UserId == userId && t.Purpose == purpose && t.Status == AuthTokenStatus.Active && t.Id != excludeTokenId)
            .ToListAsync(ct);

        foreach (var other in others)
        {
            other.Status = AuthTokenStatus.Revoked;
            other.RevokedAt = nowUtc;
        }
    }

    private async Task<bool> IsAccountEmailRateLimitedAsync(int userId, AuthTokenPurpose purpose, CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow.AddMinutes(-15);
        var recentCount = await db.AuthTokens
            .AsNoTracking()
            .CountAsync(t => t.UserId == userId && t.Purpose == purpose && t.CreatedAt >= cutoff, ct);

        return recentCount >= MaxAuthEmailsPer15Minutes;
    }

    private static bool IsAccountDisabled(ApplicationUser user)
        => user.AccountStatus is AccountStatus.PermanentlyBlocked or AccountStatus.Deactivated;

    private static AuthSessionResponse ToResponse(ApplicationUser user, UserRole role, DateTimeOffset expiresAt) => new()
    {
        UserId = user.Id,
        Email = user.Email ?? string.Empty,
        FullName = user.FullName,
        AvatarUrl = user.AvatarUrl,
        Role = role,
        EmailConfirmed = user.EmailConfirmed,
        AccountStatus = ServiceHelpers.ResolveAccountStatus(user),
        VerificationStatus = user.VerificationStatus,
        PreferredLanguage = user.PreferredLanguage,
        PreferredTheme = user.PreferredTheme,
        ExpiresAt = expiresAt,
        SecurityStamp = user.SecurityStamp ?? string.Empty
    };
}
