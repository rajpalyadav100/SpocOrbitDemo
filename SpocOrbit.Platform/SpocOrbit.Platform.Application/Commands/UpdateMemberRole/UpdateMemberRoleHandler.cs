using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Exceptions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.UpdateMemberRole;

public class UpdateMemberRoleHandler : IRequestHandler<UpdateMemberRoleRequest, ApiResponse<object?>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateMemberRoleHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<object?>> Handle(UpdateMemberRoleRequest request, CancellationToken cancellationToken)
    {
        if (request.OrganizationId != _currentUser.OrganizationId)
        {
            throw new ForbiddenException("Switch to this workspace before managing it.");
        }

        await _serviceContainer.OrganizationService.UpdateMemberRoleAsync(
            request.OrganizationId,
            _currentUser.UserId,
            request.UserId,
            new Models.Organizations.UpdateMemberRoleRequest(request.Role),
            cancellationToken).ConfigureAwait(false);

        return ApiResponse<object?>.Ok(null, "Role updated.");
    }
}
