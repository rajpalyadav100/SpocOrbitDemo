using SpocOrbit.Platform.Application.Models.Auth;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// End-to-end auth use-cases. Returns tokens to the WebApi host, which is responsible
/// for placing them in HttpOnly cookies (an HTTP concern kept out of the application layer).
/// </summary>
public interface IAuthService
{
    Task<AuthResult> RegisterAsync(RegisterRequest request, string? ip, CancellationToken ct = default);
    Task<AuthResult> LoginAsync(LoginRequest request, string? ip, CancellationToken ct = default);
    Task<AuthResult> RefreshAsync(string refreshToken, string? ip, CancellationToken ct = default);
    Task LogoutAsync(string? refreshToken, CancellationToken ct = default);
    /// <summary>UTH-001: issues a reset token and emails the link to an eligible account (Active, or PendingVerification since AUTH-002).
    /// Never reveals whether the email exists and never throws for delivery failures.</summary>
    Task ForgotPasswordAsync(string email, CancellationToken ct = default);

    /// <summary>UTH-001: checks a reset token without consuming it. Throws <c>ValidationException</c> with code RESET_TOKEN_INVALID / EXPIRED / USED.</summary>
    Task<ResetTokenStatus> ValidateResetTokenAsync(string token, CancellationToken ct = default);

    /// <summary>UTH-001: consumes the token and sets the new password atomically (exactly once), then signs the user out everywhere.</summary>
    Task ResetPasswordAsync(string token, string newPassword, CancellationToken ct = default);

    /// <summary>UTH-001: changes the signed-in user's password after verifying the current one. Existing sessions are kept.</summary>
    Task ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken ct = default);

    /// <summary>AUTH-002: consumes a verification token and marks the account verified atomically (exactly once). Returns
    /// <c>verified</c> or <c>alreadyVerified</c>; throws <c>ValidationException</c> with code VERIFY_TOKEN_INVALID / EXPIRED / USED.</summary>
    Task<EmailVerificationResult> VerifyEmailAsync(string token, CancellationToken ct = default);

    /// <summary>AUTH-002: sends a new verification link to a pending account, subject to the per-account cooldown and rolling window.
    /// Silent for unknown, already-verified or throttled accounts so the caller's response never reveals account state.</summary>
    Task ResendVerificationAsync(string email, CancellationToken ct = default);

    /// <summary>AUTH-002: current (database) verification state of the user; false for unknown users. Used by the verified-email access policy.</summary>
    Task<bool> IsEmailVerifiedAsync(Guid userId, CancellationToken ct = default);

    Task<AuthResult> ExternalLoginAsync(ExternalUserInfo info, string? ip, CancellationToken ct = default);
    Task<UserProfile> GetProfileAsync(Guid userId, Guid organizationId, CancellationToken ct = default);

    /// <summary>
    /// Issues a fresh session (access + refresh tokens) for the user scoped to the given
    /// organization. Verifies membership; used when creating or switching workspace.
    /// </summary>
    Task<AuthResult> IssueSessionAsync(Guid userId, Guid organizationId, string? ip, CancellationToken ct = default);
}
