using SpocOrbit.Platform.Application.Models.Organizations;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Entities;
using SpocOrbit.Platform.Domain.Entities.Identity;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>
/// Unit tests for the DG-AUTH-002 membership rules using in-memory fakes (no database).
/// Full cross-tenant isolation is enforced by the controller's active-workspace guard +
/// the token's org scope, which are exercised by integration tests (require SQL Server).
/// </summary>
public sealed class OrganizationServiceTests
{
    private static (OrganizationService svc, FakeOrgRepo orgs, FakeUserRepo users) Build()
    {
        var orgs = new FakeOrgRepo();
        var users = new FakeUserRepo();
        return (new OrganizationService(orgs, users), orgs, users);
    }

    [Fact]
    public async Task EnsureMember_NonMember_Throws403()
    {
        var (svc, _, _) = Build();
        var act = () => svc.EnsureMemberAsync(Guid.NewGuid(), Guid.NewGuid());
        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task AddMember_UnknownEmail_ThrowsNotFound()
    {
        var (svc, orgs, _) = Build();
        var org = Guid.NewGuid();
        var caller = Guid.NewGuid();
        orgs.Members[(org, caller)] = OrganizationRole.Admin;

        var act = () => svc.AddMemberAsync(org, caller, new AddMemberRequest("nobody@x.com", "Member"));
        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task AddMember_BadRole_ThrowsValidation()
    {
        var (svc, orgs, _) = Build();
        var org = Guid.NewGuid();
        var caller = Guid.NewGuid();
        orgs.Members[(org, caller)] = OrganizationRole.Owner;

        var act = () => svc.AddMemberAsync(org, caller, new AddMemberRequest("a@x.com", "Superuser"));
        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task RemoveMember_LastOwner_ThrowsConflict()
    {
        var (svc, orgs, _) = Build();
        var org = Guid.NewGuid();
        var owner = Guid.NewGuid();
        orgs.Members[(org, owner)] = OrganizationRole.Owner; // only owner

        var act = () => svc.RemoveMemberAsync(org, owner, owner);
        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task UpdateRole_DemoteLastOwner_ThrowsConflict()
    {
        var (svc, orgs, _) = Build();
        var org = Guid.NewGuid();
        var owner = Guid.NewGuid();
        orgs.Members[(org, owner)] = OrganizationRole.Owner;

        var act = () => svc.UpdateMemberRoleAsync(org, owner, owner, new UpdateMemberRoleRequest("Member"));
        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task RemoveMember_SecondOwner_Succeeds()
    {
        var (svc, orgs, _) = Build();
        var org = Guid.NewGuid();
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        orgs.Members[(org, a)] = OrganizationRole.Owner;
        orgs.Members[(org, b)] = OrganizationRole.Owner;

        await svc.RemoveMemberAsync(org, a, b);
        orgs.Members.ContainsKey((org, b)).Should().BeFalse();
    }

    // ---- in-memory fakes ----

    private sealed class FakeOrgRepo : IOrganizationRepository
    {
        public readonly Dictionary<(Guid Org, Guid User), OrganizationRole> Members = new();

        public Task AddAsync(Organization organization, CancellationToken ct = default) => Task.CompletedTask;
        public Task AddMemberAsync(OrganizationUser m, CancellationToken ct = default)
        { Members[(m.OrganizationId, m.UserId)] = m.Role; return Task.CompletedTask; }
        public Task<Organization?> GetByIdAsync(Guid id, CancellationToken ct = default)
        {
            // AuditableEntity.Id has a protected setter (by design, to keep production code from
            // assigning arbitrary ids) — this fake needs a specific id to behave like a real lookup,
            // so it's set via reflection here rather than loosening the entity's public contract.
            var org = new Organization { Name = "Org", Slug = "org" };
            typeof(AuditableEntity).GetProperty(nameof(AuditableEntity.Id))!.SetValue(org, id);
            return Task.FromResult<Organization?>(org);
        }
        public Task<IReadOnlyList<OrganizationListRow>> ListForUserAsync(Guid userId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<OrganizationListRow>>(Array.Empty<OrganizationListRow>());
        public Task<int?> GetMemberRoleAsync(Guid org, Guid user, CancellationToken ct = default)
            => Task.FromResult(Members.TryGetValue((org, user), out var r) ? (int?)(int)r : null);
        public Task<IReadOnlyList<MemberRow>> GetMembersAsync(Guid org, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<MemberRow>>(Array.Empty<MemberRow>());
        public Task UpdateMemberRoleAsync(Guid org, Guid user, int role, CancellationToken ct = default)
        { Members[(org, user)] = (OrganizationRole)role; return Task.CompletedTask; }
        public Task RemoveMemberAsync(Guid org, Guid user, CancellationToken ct = default)
        { Members.Remove((org, user)); return Task.CompletedTask; }
        public Task<int> CountByRoleAsync(Guid org, int role, CancellationToken ct = default)
            => Task.FromResult(Members.Count(kv => kv.Key.Org == org && (int)kv.Value == role));
    }

    private sealed class FakeUserRepo : IUserRepository
    {
        public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default) => Task.FromResult<User?>(null);
        public Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken ct = default) => Task.FromResult<User?>(null);
        public Task AddAsync(User user, CancellationToken ct = default) => Task.CompletedTask;
        public Task UpdatePasswordAsync(Guid userId, string passwordHash, CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<string>> GetRolesAsync(Guid userId, Guid organizationId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
        public Task<Guid> GetPrimaryOrganizationIdAsync(Guid userId, CancellationToken ct = default) => Task.FromResult(Guid.Empty);
        public Task<bool> MarkEmailVerifiedAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default) => Task.FromResult(false);
    }
}
