using SpocOrbit.Platform.Application.Models.Organizations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Entities.Identity;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

public sealed class OrganizationService : IOrganizationService
{
    private readonly IOrganizationRepository _orgs;
    private readonly IUserRepository _users;

    public OrganizationService(IOrganizationRepository orgs, IUserRepository users)
    {
        _orgs = orgs;
        _users = users;
    }

    public async Task<IReadOnlyList<OrganizationSummary>> ListForUserAsync(Guid userId, CancellationToken ct = default)
    {
        var rows = await _orgs.ListForUserAsync(userId, ct);
        return rows.Select(r => new OrganizationSummary(r.Id, r.Name, r.Slug, RoleName(r.Role))).ToList();
    }

    public async Task<OrganizationDetail> GetAsync(Guid organizationId, Guid currentUserId, CancellationToken ct = default)
    {
        await EnsureMemberAsync(organizationId, currentUserId, ct);
        var org = await _orgs.GetByIdAsync(organizationId, ct) ?? throw new NotFoundException("Organization", organizationId);
        return new OrganizationDetail(org.Id, org.Name, org.Slug);
    }

    public async Task<Guid> CreateAsync(Guid userId, CreateOrganizationRequest request, CancellationToken ct = default)
    {
        var name = (request.Name ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            throw Invalid("name", "Organization name is required.");
        }

        var org = new Organization { Name = name, Slug = Slugify(name) };
        await _orgs.AddAsync(org, ct);
        await _orgs.AddMemberAsync(new OrganizationUser { OrganizationId = org.Id, UserId = userId, Role = OrganizationRole.Owner }, ct);
        return org.Id;
    }

    public async Task EnsureMemberAsync(Guid organizationId, Guid userId, CancellationToken ct = default)
    {
        if (await _orgs.GetMemberRoleAsync(organizationId, userId, ct) is null)
        {
            throw new ForbiddenException("You are not a member of this organization.");
        }
    }

    public async Task<IReadOnlyList<MemberSummary>> ListMembersAsync(Guid organizationId, Guid currentUserId, CancellationToken ct = default)
    {
        await EnsureMemberAsync(organizationId, currentUserId, ct);
        var rows = await _orgs.GetMembersAsync(organizationId, ct);
        return rows.Select(r => new MemberSummary(r.UserId, r.Email, r.DisplayName, RoleName(r.Role))).ToList();
    }

    public async Task<MemberSummary> AddMemberAsync(Guid organizationId, Guid currentUserId, AddMemberRequest request, CancellationToken ct = default)
    {
        await EnsureMemberAsync(organizationId, currentUserId, ct);
        var role = ParseRole(request.Role);

        var normalized = (request.Email ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized.Length == 0)
        {
            throw Invalid("email", "Member email is required.");
        }

        var user = await _users.GetByEmailAsync(normalized, ct)
                   ?? throw new NotFoundException("No account exists for that email. Ask them to sign up first.");

        if (await _orgs.GetMemberRoleAsync(organizationId, user.Id, ct) is not null)
        {
            throw new ConflictException("That user is already a member of this organization.");
        }

        await _orgs.AddMemberAsync(new OrganizationUser { OrganizationId = organizationId, UserId = user.Id, Role = role }, ct);
        return new MemberSummary(user.Id, user.Email, user.DisplayName, role.ToString());
    }

    public async Task UpdateMemberRoleAsync(Guid organizationId, Guid currentUserId, Guid targetUserId, UpdateMemberRoleRequest request, CancellationToken ct = default)
    {
        await EnsureMemberAsync(organizationId, currentUserId, ct);
        var newRole = ParseRole(request.Role);

        var currentRoleInt = await _orgs.GetMemberRoleAsync(organizationId, targetUserId, ct)
                             ?? throw new NotFoundException("Membership", targetUserId);
        var currentRole = (OrganizationRole)currentRoleInt;

        // Guard: don't allow removing the last Owner by demotion.
        if (currentRole == OrganizationRole.Owner && newRole != OrganizationRole.Owner)
        {
            await GuardLastOwner(organizationId, ct);
        }

        await _orgs.UpdateMemberRoleAsync(organizationId, targetUserId, (int)newRole, ct);
    }

    public async Task RemoveMemberAsync(Guid organizationId, Guid currentUserId, Guid targetUserId, CancellationToken ct = default)
    {
        await EnsureMemberAsync(organizationId, currentUserId, ct);

        var targetRoleInt = await _orgs.GetMemberRoleAsync(organizationId, targetUserId, ct)
                            ?? throw new NotFoundException("Membership", targetUserId);

        if ((OrganizationRole)targetRoleInt == OrganizationRole.Owner)
        {
            await GuardLastOwner(organizationId, ct);
        }

        await _orgs.RemoveMemberAsync(organizationId, targetUserId, ct);
    }

    private async Task GuardLastOwner(Guid organizationId, CancellationToken ct)
    {
        var owners = await _orgs.CountByRoleAsync(organizationId, (int)OrganizationRole.Owner, ct);
        if (owners <= 1)
        {
            throw new ConflictException("An organization must keep at least one owner.");
        }
    }

    private static OrganizationRole ParseRole(string? role)
    {
        if (Enum.TryParse<OrganizationRole>((role ?? string.Empty).Trim(), ignoreCase: true, out var parsed))
        {
            return parsed;
        }
        throw Invalid("role", "Role must be one of Owner, Admin or Member.");
    }

    private static string RoleName(int role) => ((OrganizationRole)role).ToString();

    private static ValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });

    private static string Slugify(string value)
    {
        var slug = new string(value.Trim().ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
        while (slug.Contains("--")) slug = slug.Replace("--", "-");
        return slug.Trim('-') + "-" + Guid.NewGuid().ToString("N")[..6];
    }
}
