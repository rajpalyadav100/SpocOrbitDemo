using SpocOrbit.Platform.Application.Models.Auth;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.SelectOrganization;

public class SelectOrganizationHandler : IRequestHandler<SelectOrganizationRequest, ApiResponse<AuthResult>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public SelectOrganizationHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<AuthResult>> Handle(SelectOrganizationRequest request, CancellationToken cancellationToken)
    {
        await _serviceContainer.OrganizationService
            .EnsureMemberAsync(request.OrganizationId, _currentUser.UserId, cancellationToken).ConfigureAwait(false);

        var session = await _serviceContainer.AuthService
            .IssueSessionAsync(_currentUser.UserId, request.OrganizationId, request.Ip, cancellationToken).ConfigureAwait(false);

        return ApiResponse<AuthResult>.Ok(session, "Workspace switched.");
    }
}
