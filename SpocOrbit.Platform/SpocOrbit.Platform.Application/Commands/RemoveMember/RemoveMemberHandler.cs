using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Exceptions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.RemoveMember;

public class RemoveMemberHandler : IRequestHandler<RemoveMemberRequest, ApiResponse<object?>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public RemoveMemberHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<object?>> Handle(RemoveMemberRequest request, CancellationToken cancellationToken)
    {
        if (request.OrganizationId != _currentUser.OrganizationId)
        {
            throw new ForbiddenException("Switch to this workspace before managing it.");
        }

        await _serviceContainer.OrganizationService.RemoveMemberAsync(
            request.OrganizationId, _currentUser.UserId, request.UserId, cancellationToken).ConfigureAwait(false);

        // DG-BILL-002: keep usage auditable (member is live-counted, so this is an audit event).
        await _serviceContainer.EntitlementService
            .RecordUsageAsync(request.OrganizationId, "max_team_members", -1, _currentUser.UserId, "member removed", cancellationToken).ConfigureAwait(false);

        return ApiResponse<object?>.Ok(null, "Member removed.");
    }
}
