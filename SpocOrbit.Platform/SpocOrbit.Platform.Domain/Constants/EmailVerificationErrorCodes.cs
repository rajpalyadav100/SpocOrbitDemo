namespace SpocOrbit.Platform.Domain.Constants;

/// <summary>AUTH-002: stable, safe error codes for email verification, carried in the envelope's <c>Errors["code"]</c>
/// so the web app can pick the right screen (invalid, expired, used, verification required) without parsing messages.</summary>
public static class EmailVerificationErrorCodes
{
    /// <summary>The verification token does not match any issued token.</summary>
    public const string TokenInvalid = "AUTH.VERIFY_TOKEN_INVALID";

    /// <summary>The verification token exists but its expiry has passed.</summary>
    public const string TokenExpired = "AUTH.VERIFY_TOKEN_EXPIRED";

    /// <summary>The verification token was already consumed or superseded by a newer link.</summary>
    public const string TokenUsed = "AUTH.VERIFY_TOKEN_USED";

    /// <summary>The signed-in account must verify its email before using this capability (HTTP 403).</summary>
    public const string EmailNotVerified = "AUTH.EMAIL_NOT_VERIFIED";
}
