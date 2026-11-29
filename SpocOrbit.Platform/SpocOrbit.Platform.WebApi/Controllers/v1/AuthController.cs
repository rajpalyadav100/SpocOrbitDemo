using System.Security.Claims;
using Asp.Versioning;
using MediatR;
using SpocOrbit.Platform.Application.Commands.ChangePassword;
using SpocOrbit.Platform.Application.Commands.ForgotPassword;
using SpocOrbit.Platform.Application.Commands.ResendVerification;
using SpocOrbit.Platform.Application.Commands.ResetPassword;
using SpocOrbit.Platform.Application.Commands.VerifyEmail;
using SpocOrbit.Platform.Application.Models.Auth;
using SpocOrbit.Platform.Application.Queries.ValidateResetToken;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.WebApi.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _auth;
    private readonly IExternalAuthProviderResolver _providers;
    private readonly AuthCookieWriter _cookies;
    private readonly ISender _mediator;

    public AuthController(IAuthService auth, IExternalAuthProviderResolver providers, AuthCookieWriter cookies, ISender mediator)
    {
        _auth = auth;
        _providers = providers;
        _cookies = cookies;
        _mediator = mediator;
    }

    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    // ---------- Email + password ----------

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var result = await _auth.RegisterAsync(request, Ip, ct);
        _cookies.WriteTokens(Response, result.Tokens);
        // AUTH-002: the account starts unverified and a verification link has been emailed; the user is signed in as pending.
        return Ok(ApiResponse<UserProfile>.Ok(result.User, "Account created. Please check your email to verify your address."));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var result = await _auth.LoginAsync(request, Ip, ct);
        _cookies.WriteTokens(Response, result.Tokens);
        return Ok(ApiResponse<UserProfile>.Ok(result.User, "Signed in."));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<IActionResult> Refresh(CancellationToken ct)
    {
        var refresh = _cookies.ReadRefresh(Request) ?? throw new UnauthorizedException("No refresh token.");
        var result = await _auth.RefreshAsync(refresh, Ip, ct);
        _cookies.WriteTokens(Response, result.Tokens);
        return Ok(ApiResponse<UserProfile>.Ok(result.User, "Session refreshed."));
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await _auth.LogoutAsync(_cookies.ReadRefresh(Request), ct);
        _cookies.Clear(Response);
        return Ok(ApiResponse<object?>.Ok(null, "Signed out."));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var orgId = Guid.Parse(User.FindFirst(ClaimConstants.OrganizationId)!.Value);
        var profile = await _auth.GetProfileAsync(userId, orgId, ct);
        return Ok(ApiResponse<UserProfile>.Ok(profile));
    }

    // ---------- Password management (UTH-001) ----------

    /// <summary>UTH-001: requests a reset link. Always returns the same 200 body, whether or not the account exists.
    /// 422 for a malformed email, 429 when the per-IP limit is exceeded.</summary>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting("password-reset")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken ct) =>
        Ok(await _mediator.Send(request, ct));

    /// <summary>UTH-001: checks a reset token without consuming it. 200 with <c>payload.status = "valid"</c> when usable; 422 with
    /// <c>errors.code</c> = AUTH.RESET_TOKEN_INVALID | AUTH.RESET_TOKEN_EXPIRED | AUTH.RESET_TOKEN_USED otherwise.</summary>
    [HttpGet("reset-password/validate")]
    [AllowAnonymous]
    [EnableRateLimiting("password-reset")]
    [ProducesResponseType(typeof(ApiResponse<ResetTokenStatus>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ValidateResetToken([FromQuery] string? token, CancellationToken ct) =>
        Ok(await _mediator.Send(new ValidateResetTokenRequest { Token = token ?? string.Empty }, ct));

    /// <summary>UTH-001: sets a new password with a reset token (consumed exactly once) and signs the user out of every session.
    /// 422 for policy/confirmation failures or an invalid/expired/used token (<c>errors.code</c> as for validate).</summary>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting("password-reset")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken ct) =>
        Ok(await _mediator.Send(request, ct));

    /// <summary>UTH-001: changes the signed-in user's password; the account comes only from the authenticated principal.
    /// Existing sessions stay active. 401 when not signed in; 422 for policy/confirmation failures or
    /// <c>errors.code</c> = AUTH.CURRENT_PASSWORD_INCORRECT | AUTH.PASSWORD_NOT_SET.</summary>
    [HttpPost("change-password")]
    [Authorize]
    [EnableRateLimiting("password-change")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct) =>
        Ok(await _mediator.Send(request, ct));

    // ---------- Email verification (AUTH-002) ----------

    /// <summary>AUTH-002: consumes the token from a verification link (exactly once) and marks the account verified.
    /// 200 with <c>payload.status</c> = "verified" | "alreadyVerified"; 422 for a malformed token or <c>errors.code</c> =
    /// AUTH.VERIFY_TOKEN_INVALID | AUTH.VERIFY_TOKEN_EXPIRED | AUTH.VERIFY_TOKEN_USED; 429 when the per-IP limit is exceeded.</summary>
    [HttpPost("verify-email")]
    [AllowAnonymous]
    [EnableRateLimiting("email-verification")]
    [ProducesResponseType(typeof(ApiResponse<EmailVerificationResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailRequest request, CancellationToken ct) =>
        Ok(await _mediator.Send(request, ct));

    /// <summary>AUTH-002: requests a new verification link. Always returns the same 200 body, whether or not the account exists or is verified;
    /// a per-account 60-second cooldown and rolling limit apply silently. 422 for a malformed email, 429 (with Retry-After) when the per-IP limit is exceeded.</summary>
    [HttpPost("resend-verification")]
    [AllowAnonymous]
    [EnableRateLimiting("email-verification")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ResendVerification([FromBody] ResendVerificationRequest request, CancellationToken ct) =>
        Ok(await _mediator.Send(request, ct));

    // ---------- OAuth (Google / GitHub / Microsoft) ----------

    [HttpGet("external/{provider}/start")]
    [AllowAnonymous]
    public IActionResult ExternalStart(string provider)
    {
        var authProvider = _providers.Resolve(provider)
            ?? throw new NotFoundException("Auth provider", provider);

        var state = Guid.NewGuid().ToString("N");
        _cookies.WriteOAuthState(Response, state);

        var redirectUri = $"{_cookies.Options.ApiBaseUrl}/api/v1/auth/external/{provider}/callback";
        return Redirect(authProvider.BuildAuthorizationUrl(state, redirectUri));
    }

    [HttpGet("external/{provider}/callback")]
    [AllowAnonymous]
    public async Task<IActionResult> ExternalCallback(string provider, [FromQuery] string? code, [FromQuery] string? state, CancellationToken ct)
    {
        var frontend = _cookies.Options.FrontendUrl.TrimEnd('/');

        // Verify the CSRF state and the presence of an auth code.
        var expectedState = _cookies.ReadOAuthState(Request);
        _cookies.ClearOAuthState(Response);
        if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(state) || state != expectedState)
        {
            return Redirect($"{frontend}/login?error=oauth_state");
        }

        var authProvider = _providers.Resolve(provider);
        if (authProvider is null)
        {
            return Redirect($"{frontend}/login?error=oauth_provider");
        }

        try
        {
            var redirectUri = $"{_cookies.Options.ApiBaseUrl}/api/v1/auth/external/{provider}/callback";
            var info = await authProvider.ExchangeCodeAsync(code, redirectUri, ct);
            var result = await _auth.ExternalLoginAsync(info, Ip, ct);
            _cookies.WriteTokens(Response, result.Tokens);
            return Redirect($"{frontend}/");
        }
        catch (Exception)
        {
            return Redirect($"{frontend}/login?error=oauth_failed");
        }
    }
}
