using SpocOrbit.Platform.Domain.Entities;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Domain.Entities.Identity;

/// <summary>Links a user to an identity from an external OAuth provider.</summary>
public sealed class ExternalLogin : AuditableEntity
{
    public Guid UserId { get; set; }
    public AuthProvider Provider { get; set; }
    public string ProviderKey { get; set; } = string.Empty;
}
