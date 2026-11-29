using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.RemoveMember;

/// <summary>Removes a member from the active workspace (Owner/Admin).</summary>
public class RemoveMemberRequest : IRequest<ApiResponse<object?>>
{
    public Guid OrganizationId { get; set; }
    public Guid UserId { get; set; }
}
