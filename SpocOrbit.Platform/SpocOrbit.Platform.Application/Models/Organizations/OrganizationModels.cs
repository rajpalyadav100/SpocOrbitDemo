namespace SpocOrbit.Platform.Application.Models.Organizations;

// ---- API inputs ----
public sealed record CreateOrganizationRequest(string Name);
public sealed record AddMemberRequest(string Email, string Role);
public sealed record UpdateMemberRoleRequest(string Role);

// ---- API outputs ----
public sealed record OrganizationSummary(Guid Id, string Name, string Slug, string Role);
public sealed record OrganizationDetail(Guid Id, string Name, string Slug);
public sealed record MemberSummary(Guid UserId, string Email, string? DisplayName, string Role);

// ---- Dapper read rows (roles kept as INT as stored; mapped to names in the service) ----
public sealed class OrganizationListRow
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public int Role { get; set; }
}

public sealed class MemberRow
{
    public Guid UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public int Role { get; set; }
}
