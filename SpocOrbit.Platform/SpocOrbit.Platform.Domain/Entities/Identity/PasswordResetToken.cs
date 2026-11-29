using SpocOrbit.Platform.Domain.Entities;

namespace SpocOrbit.Platform.Domain.Entities.Identity;

/// <summary>A single-use, hashed token that authorises a password reset.</summary>
public sealed class PasswordResetToken : AuditableEntity
{
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }

    public bool IsUsable(DateTimeOffset now) => UsedAt is null && ExpiresAt > now;
}
