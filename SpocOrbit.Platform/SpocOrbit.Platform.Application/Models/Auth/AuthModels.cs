using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Models.Auth;

/// <summary>What the registration form submits.</summary>
public sealed record RegisterRequest(string DisplayName, string Email, string OrganizationName, string Password);

/// <summary>Sign-in credentials.</summary>
public sealed record LoginRequest(string Email, string Password);

/// <summary>
/// Public-facing profile of the signed-in user. AUTH-002: <paramref name="EmailVerified"/> drives the pending/verified indicator and the access-restriction modal.
/// AUTH-002 (email-verified page): <paramref name="EmailVerifiedAt"/> is the stored verification time (null for grandfathered accounts) and
/// <paramref name="AccountStatus"/> is the account state as a camelCase string (see <see cref="AccountStatuses"/>).
/// </summary>
public sealed record UserProfile(
    Guid UserId,
    string Email,
    string? DisplayName,
    Guid OrganizationId,
    IReadOnlyList<string> Roles,
    bool EmailVerified,
    DateTimeOffset? EmailVerifiedAt = null,
    string? AccountStatus = null);

/// <summary>AUTH-002: wire values of <see cref="UserProfile.AccountStatus"/>; mirrors the web app's <c>AccountStatus</c> union.</summary>
public static class AccountStatuses
{
    public const string PendingVerification = "pendingVerification";
    public const string Active = "active";
    public const string Suspended = "suspended";
    public const string Disabled = "disabled";

    public static string From(UserStatus status) => status switch
    {
        UserStatus.PendingVerification => PendingVerification,
        UserStatus.Active => Active,
        UserStatus.Suspended => Suspended,
        UserStatus.Disabled => Disabled,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };
}

/// <summary>A freshly minted access + refresh token pair, with absolute expiries.</summary>
public sealed record TokenPair(string AccessToken, DateTimeOffset AccessExpiresAt, string RefreshToken, DateTimeOffset RefreshExpiresAt);

/// <summary>The result of a successful sign-in / register / refresh: profile + tokens.</summary>
public sealed record AuthResult(UserProfile User, TokenPair Tokens);

/// <summary>Normalised identity returned by an OAuth provider.</summary>
public sealed record ExternalUserInfo(AuthProvider Provider, string ProviderKey, string Email, string? DisplayName);

/// <summary>UTH-001: result of validating a password reset token (only returned when the token is usable; never carries user details or hashes).
/// <paramref name="Status"/> matches the web app's <c>ResetTokenStatus</c> union; unusable tokens come back as 422 with an AUTH.RESET_TOKEN_* code instead.
/// FE-AUTH-RP-001: <paramref name="MaskedEmail"/> (e.g. <c>ra****@example.com</c>) is set only for a usable token; the full address is never returned.</summary>
public sealed record ResetTokenStatus(string Status, DateTimeOffset ExpiresAt, string? MaskedEmail = null)
{
    /// <summary>Status value for a usable token.</summary>
    public const string Valid = "valid";
}

/// <summary>AUTH-002: outcome of a successful verify-email call (never carries user details or hashes). Unusable tokens come back as 422 with an
/// AUTH.VERIFY_TOKEN_* code instead.</summary>
public sealed record EmailVerificationResult(string Status)
{
    /// <summary>The token was consumed and the account is now verified.</summary>
    public const string Verified = "verified";

    /// <summary>The account was already verified; nothing was changed.</summary>
    public const string AlreadyVerified = "alreadyVerified";
}
