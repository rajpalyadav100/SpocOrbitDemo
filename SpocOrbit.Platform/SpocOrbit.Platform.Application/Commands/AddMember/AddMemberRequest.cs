using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Organizations;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.AddMember;

/// <summary>Adds an existing account to the active workspace with a role.</summary>
public class AddMemberRequest : IRequest<ApiResponse<MemberSummary>>
{
    public Guid OrganizationId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
}
