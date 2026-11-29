using SpocOrbit.Platform.Application.Models.Auth;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.CreateOrganization;

public class CreateOrganizationHandler : IRequestHandler<CreateOrganizationRequest, ApiResponse<AuthResult>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CreateOrganizationHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<AuthResult>> Handle(CreateOrganizationRequest request, CancellationToken cancellationToken)
    {
        var organizationId = await _serviceContainer.OrganizationService.CreateAsync(
            _currentUser.UserId,
            new Models.Organizations.CreateOrganizationRequest(request.Name),
            cancellationToken).ConfigureAwait(false);

        var session = await _serviceContainer.AuthService
            .IssueSessionAsync(_currentUser.UserId, organizationId, request.Ip, cancellationToken).ConfigureAwait(false);

        return ApiResponse<AuthResult>.Ok(session, "Organization created.");
    }
}
