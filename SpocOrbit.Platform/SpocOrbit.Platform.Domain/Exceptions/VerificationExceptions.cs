namespace SpocOrbit.Platform.Domain.Exceptions;

/// <summary>BE-FIX-002: a finding was asked to become Resolved without a passed verification (maps to HTTP 409
/// with code <c>FIX.VERIFICATION_REQUIRED</c> and the URL to start one).</summary>
public sealed class VerificationRequiredException : DomainException
{
    public const string ErrorCode = "FIX.VERIFICATION_REQUIRED";

    public string VerifyUrl { get; }

    public VerificationRequiredException(string message, string verifyUrl) : base(message) => VerifyUrl = verifyUrl;
}

/// <summary>BE-FIX-002: a verification quota was used up (maps to HTTP 429 with a <c>Retry-After</c> header).</summary>
public sealed class RateLimitedException : DomainException
{
    public const string ErrorCode = "VERIFICATION.RATE_LIMITED";

    public int RetryAfterSeconds { get; }

    public RateLimitedException(string message, int retryAfterSeconds) : base(message) => RetryAfterSeconds = retryAfterSeconds;
}
