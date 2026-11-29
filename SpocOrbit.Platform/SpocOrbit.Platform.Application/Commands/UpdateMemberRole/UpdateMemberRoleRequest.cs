using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.UpdateMemberRole;

/// <summary>Changes a member's role (Owner only).</summary>
public class UpdateMemberRoleRequest : IRequest<ApiResponse<object?>>
{
    public Guid OrganizationId { get; set; }
    public Guid UserId { get; set; }
    public string Role { get; set; } = string.Empty;
}
