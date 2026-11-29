using SpocOrbit.Platform.Domain.Entities;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Domain.Entities.Identity;

/// <summary>An authenticatable account. Password material is never stored in plain text.</summary>
public sealed class User : AuditableEntity
{
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public UserStatus Status { get; set; } = UserStatus.PendingVerification;

    /// <summary>AUTH-002: when the email address was verified; null for pending accounts and for accounts created before AUTH-002.</summary>
    public DateTimeOffset? EmailVerifiedAt { get; set; }

    /// <summary>AUTH-002: only <see cref="UserStatus.PendingVerification"/> means "email not verified"; every other status was verified or grandfathered.</summary>
    public bool IsEmailVerified => Status != UserStatus.PendingVerification;
}
