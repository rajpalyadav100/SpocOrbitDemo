namespace SpocOrbit.Platform.Application.Models.Websites;

/// <summary>Returned when a token is issued — includes the raw token + copy-paste instructions.</summary>
public sealed record VerificationChallenge(
    string Method,
    string MetaName,
    string Token,          // raw token, shown once so the owner can place it on their site
    string MetaTag,        // ready-to-paste snippet
    DateTimeOffset ExpiresAt);

/// <summary>Current verification state for a website (no secret material).</summary>
public sealed record VerificationStatusDto(
    Guid WebsiteId,
    string WebsiteVerificationStatus,   // Pending/Verified/Failed (from the website)
    string? ChallengeStatus,            // Pending/Verified/Failed/Expired/Revoked (null if never issued)
    string Method,
    string MetaName,
    int Attempts,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset? VerifiedAt);

// ---- Dapper read row ----
public sealed class WebsiteVerificationRow
{
    public Guid WebsiteId { get; set; }
    public Guid OrganizationId { get; set; }
    public int Method { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public int Status { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
}
