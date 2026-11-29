using SpocOrbit.Platform.Application.Models.Organizations;
using SpocOrbit.Platform.Domain.Entities.Identity;

namespace SpocOrbit.Platform.Application.Ports.Out;

public interface IOrganizationRepository
{
    Task AddAsync(Organization organization, CancellationToken ct = default);
    Task AddMemberAsync(OrganizationUser membership, CancellationToken ct = default);

    Task<Organization?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Organizations the user belongs to, with the user's role in each.</summary>
    Task<IReadOnlyList<OrganizationListRow>> ListForUserAsync(Guid userId, CancellationToken ct = default);

    /// <summary>The user's role in the org as an INT, or null when not a member.</summary>
    Task<int?> GetMemberRoleAsync(Guid organizationId, Guid userId, CancellationToken ct = default);

    Task<IReadOnlyList<MemberRow>> GetMembersAsync(Guid organizationId, CancellationToken ct = default);

    Task UpdateMemberRoleAsync(Guid organizationId, Guid userId, int role, CancellationToken ct = default);
    Task RemoveMemberAsync(Guid organizationId, Guid userId, CancellationToken ct = default);

    /// <summary>How many members currently hold the given role (used for last-owner guards).</summary>
    Task<int> CountByRoleAsync(Guid organizationId, int role, CancellationToken ct = default);
}
