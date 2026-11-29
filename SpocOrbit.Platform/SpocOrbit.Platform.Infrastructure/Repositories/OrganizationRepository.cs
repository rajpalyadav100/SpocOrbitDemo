using SpocOrbit.Platform.Application.Models.Organizations;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Entities.Identity;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

public sealed class OrganizationRepository : IOrganizationRepository
{
    private readonly DapperDataAccess _db;
    public OrganizationRepository(DapperDataAccess db) => _db = db;

    public Task AddAsync(Organization organization, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "INSERT INTO organizations (id, name, slug) VALUES (@Id, @Name, @Slug)",
            new { organization.Id, organization.Name, organization.Slug }, ct);

    public Task AddMemberAsync(OrganizationUser membership, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "INSERT INTO organization_users (id, organization_id, user_id, role) VALUES (@Id, @OrganizationId, @UserId, @Role)",
            new { membership.Id, membership.OrganizationId, membership.UserId, Role = (int)membership.Role }, ct);

    public Task<Organization?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<Organization>(
            "SELECT id, name, slug, created_at, updated_at FROM organizations WHERE id = @id",
            new { id }, ct);

    public Task<IReadOnlyList<OrganizationListRow>> ListForUserAsync(Guid userId, CancellationToken ct = default) =>
        _db.QueryAsync<OrganizationListRow>(
            """
            SELECT o.id AS Id, o.name AS Name, o.slug AS Slug, ou.role AS Role
            FROM organizations o
            JOIN organization_users ou ON ou.organization_id = o.id
            WHERE ou.user_id = @userId
            ORDER BY o.name
            """,
            new { userId }, ct);

    public Task<int?> GetMemberRoleAsync(Guid organizationId, Guid userId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<int?>(
            "SELECT role FROM organization_users WHERE organization_id = @organizationId AND user_id = @userId",
            new { organizationId, userId }, ct);

    public Task<IReadOnlyList<MemberRow>> GetMembersAsync(Guid organizationId, CancellationToken ct = default) =>
        _db.QueryAsync<MemberRow>(
            """
            SELECT u.id AS UserId, u.email AS Email, u.display_name AS DisplayName, ou.role AS Role
            FROM organization_users ou
            JOIN users u ON u.id = ou.user_id
            WHERE ou.organization_id = @organizationId
            ORDER BY ou.role DESC, u.email
            """,
            new { organizationId }, ct);

    public Task UpdateMemberRoleAsync(Guid organizationId, Guid userId, int role, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "UPDATE organization_users SET role = @role, updated_at = SYSDATETIMEOFFSET() WHERE organization_id = @organizationId AND user_id = @userId",
            new { organizationId, userId, role }, ct);

    public Task RemoveMemberAsync(Guid organizationId, Guid userId, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "DELETE FROM organization_users WHERE organization_id = @organizationId AND user_id = @userId",
            new { organizationId, userId }, ct);

    public async Task<int> CountByRoleAsync(Guid organizationId, int role, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<int>(
            "SELECT COUNT(*) FROM organization_users WHERE organization_id = @organizationId AND role = @role",
            new { organizationId, role }, ct);
}
