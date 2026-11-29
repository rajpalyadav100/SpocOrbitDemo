namespace SpocOrbit.Platform.Domain.Constants;

/// <summary>UTH-001: stable, safe error codes for password reset / change outcomes. Carried in the envelope's <c>Errors["code"]</c>
/// of a 422 response so the web app can pick the right screen (invalid, expired, already used) without parsing messages.
/// Dotted "AREA.CODE" form, like <see cref="BillingErrorCodes"/>; mirrored in SpocOrbit-web <c>passwordMessages.ts</c>.</summary>
public static class PasswordErrorCodes
{
    /// <summary>The reset token does not match any issued token.</summary>
    public const string ResetTokenInvalid = "AUTH.RESET_TOKEN_INVALID";

    /// <summary>The reset token exists but its expiry has passed.</summary>
    public const string ResetTokenExpired = "AUTH.RESET_TOKEN_EXPIRED";

    /// <summary>The reset token was already consumed or superseded by a newer request.</summary>
    public const string ResetTokenUsed = "AUTH.RESET_TOKEN_USED";

    /// <summary>Change Password: the supplied current password does not match.</summary>
    public const string CurrentPasswordIncorrect = "AUTH.CURRENT_PASSWORD_INCORRECT";

    /// <summary>Change Password: the account has no password yet (OAuth-only); use Forgot Password to set one.</summary>
    public const string PasswordNotSet = "AUTH.PASSWORD_NOT_SET";
}
