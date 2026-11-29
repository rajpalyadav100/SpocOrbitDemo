using SpocOrbit.Platform.Application.Models.Organizations;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// Organization &amp; membership use-cases (DG-AUTH-002). Tenant isolation rule: every
/// org-scoped call verifies the caller is acting on their active workspace; callers must
/// switch workspace (which re-issues the session) before managing a different org.
/// </summary>
public interface IOrganizationService
{
    Task<IReadOnlyList<OrganizationSummary>> ListForUserAsync(Guid userId, CancellationToken ct = default);
    Task<OrganizationDetail> GetAsync(Guid organizationId, Guid currentUserId, CancellationToken ct = default);

    /// <summary>Creates an organization; the caller becomes its Owner. Returns the new org id.</summary>
    Task<Guid> CreateAsync(Guid userId, CreateOrganizationRequest request, CancellationToken ct = default);

    /// <summary>Throws <c>ForbiddenException</c> if the user is not a member of the org.</summary>
    Task EnsureMemberAsync(Guid organizationId, Guid userId, CancellationToken ct = default);

    Task<IReadOnlyList<MemberSummary>> ListMembersAsync(Guid organizationId, Guid currentUserId, CancellationToken ct = default);
    Task<MemberSummary> AddMemberAsync(Guid organizationId, Guid currentUserId, AddMemberRequest request, CancellationToken ct = default);
    Task UpdateMemberRoleAsync(Guid organizationId, Guid currentUserId, Guid targetUserId, UpdateMemberRoleRequest request, CancellationToken ct = default);
    Task RemoveMemberAsync(Guid organizationId, Guid currentUserId, Guid targetUserId, CancellationToken ct = default);
}
