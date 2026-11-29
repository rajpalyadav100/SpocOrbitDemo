using SpocOrbit.Platform.Domain.Entities;

namespace SpocOrbit.Platform.Domain.Entities.Identity;

/// <summary>A long-lived, opaque token (stored hashed) used to mint new access tokens.</summary>
public sealed class RefreshToken : AuditableEntity
{
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? ReplacedBy { get; set; }
    public string? CreatedIp { get; set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;
}
