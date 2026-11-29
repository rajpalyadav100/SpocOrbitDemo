using SpocOrbit.Platform.Domain.Entities;

namespace SpocOrbit.Platform.Domain.Entities.Identity;

/// <summary>AUTH-002: a single-use, hashed token that proves ownership of an account's email address.</summary>
public sealed class EmailVerificationToken : AuditableEntity
{
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
}
