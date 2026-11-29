using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Organizations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetCurrentOrganization;

public class GetCurrentOrganizationHandler : IRequestHandler<GetCurrentOrganizationRequest, ApiResponse<OrganizationDetail>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetCurrentOrganizationHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OrganizationDetail>> Handle(GetCurrentOrganizationRequest request, CancellationToken cancellationToken)
    {
        var organization = await _serviceContainer.OrganizationService
            .GetAsync(_currentUser.OrganizationId, _currentUser.UserId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<OrganizationDetail>.Ok(organization);
    }
}
