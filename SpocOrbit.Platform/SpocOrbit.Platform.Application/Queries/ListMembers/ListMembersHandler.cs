using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Organizations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Exceptions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListMembers;

public class ListMembersHandler : IRequestHandler<ListMembersRequest, ApiResponse<IReadOnlyList<MemberSummary>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListMembersHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<MemberSummary>>> Handle(ListMembersRequest request, CancellationToken cancellationToken)
    {
        if (request.OrganizationId != _currentUser.OrganizationId)
        {
            throw new ForbiddenException("Switch to this workspace before managing it.");
        }

        var members = await _serviceContainer.OrganizationService
            .ListMembersAsync(request.OrganizationId, _currentUser.UserId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<MemberSummary>>.Ok(members);
    }
}
