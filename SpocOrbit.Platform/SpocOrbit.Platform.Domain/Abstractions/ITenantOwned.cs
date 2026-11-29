namespace SpocOrbit.Platform.Domain.Abstractions;

/// <summary>
/// Any record that belongs to a single organization (tenant). Every organization-owned
/// query MUST filter by <see cref="OrganizationId"/> to preserve tenant isolation.
/// </summary>
public interface ITenantOwned
{
    Guid OrganizationId { get; }
}
