using FutureShopBackend.Api.Auth;
using FutureShopBackend.Api.Behavior;
using FutureShopBackend.Application.DTO.Auth;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;

namespace FutureShopBackend.Api.Controllers;

/// <summary>
/// Manages user and company registration, session cookie authentication, email verification, and password recovery.
/// </summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
[ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
public class AuthController(
    IAuthService authService,
    IBehaviorEventService behaviorEventService) : ControllerBase
{
    /// <summary>
    /// Registers a new user (buyer / private seller / FOP) or company account, dispatches a verification email, and establishes a session cookie.
    /// </summary>
    /// <param name="request">Registration credentials, role selection, and optional company details.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [EnableRateLimiting("auth-token")]
    [HttpPost("register")]
    [ProducesResponseType(typeof(AuthSessionResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AuthSessionResponse>> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var session = await authService.RegisterAsync(request, cancellationToken);
        await SessionCookieHelper.SignInAsync(HttpContext, session, rememberMe: false);
        await MergeAnonymousBehaviorAsync(session.UserId, cancellationToken);
        return CreatedAtAction(nameof(GetCurrentSession), session);
    }

    /// <summary>
    /// Authenticates a user or company by email and password and issues an HTTP-only Session Cookie.
    /// </summary>
    /// <param name="request">Login credentials.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [EnableRateLimiting("auth-login")]
    [HttpPost("login")]
    [ProducesResponseType(typeof(AuthSessionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AuthSessionResponse>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var session = await authService.LoginAsync(request, cancellationToken);
        await SessionCookieHelper.SignInAsync(HttpContext, session, request.RememberMe);
        await MergeAnonymousBehaviorAsync(session.UserId, cancellationToken);
        return Ok(session);
    }

    /// <summary>
    /// Terminates the active session and clears the authentication cookie.
    /// </summary>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [Authorize]
    [HttpPost("logout")]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<MessageResponse>> Logout(CancellationToken cancellationToken)
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Ok(new MessageResponse { Message = "Logged out." });
    }

    /// <summary>
    /// Returns the currently authenticated user's session, role, email verification state, and UI preferences.
    /// </summary>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(typeof(AuthSessionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthSessionResponse>> GetCurrentSession(CancellationToken cancellationToken)
    {
        var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(idClaim, out var userId))
            return Unauthorized();

        var session = await authService.GetCurrentSessionAsync(userId, cancellationToken);
        return Ok(session);
    }

    /// <summary>
    /// Requests or resends an email verification message with anti-enumeration protection (always returns identical 200 response).
    /// </summary>
    /// <param name="request">Target email address.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [EnableRateLimiting("auth-email")]
    [HttpPost("request-email-verification")]
    [HttpPost("resend-verification")]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<MessageResponse>> RequestEmailVerification(
        [FromBody] RequestEmailVerificationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.RequestEmailVerificationAsync(request, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Confirms an account email address using a single-use cryptographic token with TTL.
    /// </summary>
    /// <param name="request">Email address and one-time verification token.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [EnableRateLimiting("auth-token")]
    [HttpPost("verify-email")]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<MessageResponse>> ConfirmEmail(
        [FromBody] ConfirmEmailRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.ConfirmEmailAsync(request, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Confirms an email address using a one-time verification token (supports authenticated or email-specified requests).
    /// </summary>
    /// <param name="request">Verification channel and one-time token.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [EnableRateLimiting("auth-token")]
    [HttpPost("verify-contact")]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<MessageResponse>> VerifyContact(
        [FromBody] VerifyContactRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.VerifyContactAsync(request, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Initiates password recovery by invalidating previous active reset tokens and sending a new hashed one-time reset token.
    /// Always returns an identical 200 response to prevent user enumeration.
    /// </summary>
    /// <param name="request">Account email address.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [EnableRateLimiting("auth-email")]
    [HttpPost("forgot-password")]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<MessageResponse>> ForgotPassword(
        [FromBody] ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.ForgotPasswordAsync(request, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Resets the user's password using a valid single-use recovery token and revokes all active sessions/cookies.
    /// </summary>
    /// <param name="request">Email, reset token, and new password.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [EnableRateLimiting("auth-token")]
    [HttpPost("reset-password")]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<MessageResponse>> ResetPassword(
        [FromBody] ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.ResetPasswordAsync(request, cancellationToken);

        // Immediately clear the caller's session cookie if they were signed in when resetting the password.
        if (User?.Identity?.IsAuthenticated == true)
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }

        return Ok(result);
    }

    private async Task MergeAnonymousBehaviorAsync(int userId, CancellationToken cancellationToken)
    {
        var anonymousId = BehaviorCookieHelper.GetAnonymousId(HttpContext);
        if (!string.IsNullOrEmpty(anonymousId))
        {
            await behaviorEventService.MergeAnonymousEventsAsync(anonymousId, userId, cancellationToken);
        }
    }
}
