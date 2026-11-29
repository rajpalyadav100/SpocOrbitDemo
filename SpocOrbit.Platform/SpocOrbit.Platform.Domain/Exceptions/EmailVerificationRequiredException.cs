using SpocOrbit.Platform.Domain.Constants;

namespace SpocOrbit.Platform.Domain.Exceptions;

/// <summary>AUTH-002: the signed-in account has not verified its email and the requested capability requires it (maps to HTTP 403
/// with <c>errors.code = AUTH.EMAIL_NOT_VERIFIED</c>).</summary>
public sealed class EmailVerificationRequiredException : DomainException
{
    /// <summary>Machine-readable code returned in the error envelope.</summary>
    public const string ErrorCode = EmailVerificationErrorCodes.EmailNotVerified;

    public EmailVerificationRequiredException(string message = "Please verify your email address to use this feature.")
        : base(message) { }
}
