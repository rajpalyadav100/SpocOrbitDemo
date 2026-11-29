using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Organizations;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListMembers;

/// <summary>Lists the members of the given (active) workspace.</summary>
public class ListMembersRequest : IRequest<ApiResponse<IReadOnlyList<MemberSummary>>>
{
    public Guid OrganizationId { get; set; }
}
