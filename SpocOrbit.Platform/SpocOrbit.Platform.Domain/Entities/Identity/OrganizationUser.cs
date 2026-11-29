using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Entities;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Domain.Entities.Identity;

/// <summary>Membership linking a <see cref="User"/> to an <see cref="Organization"/> with a role.</summary>
public sealed class OrganizationUser : AuditableEntity, ITenantOwned
{
    public Guid OrganizationId { get; set; }
    public Guid UserId { get; set; }
    public OrganizationRole Role { get; set; } = OrganizationRole.Member;
}
