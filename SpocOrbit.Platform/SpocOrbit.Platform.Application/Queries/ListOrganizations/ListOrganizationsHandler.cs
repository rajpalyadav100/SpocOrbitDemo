using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Organizations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListOrganizations;

public class ListOrganizationsHandler : IRequestHandler<ListOrganizationsRequest, ApiResponse<IReadOnlyList<OrganizationSummary>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListOrganizationsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<OrganizationSummary>>> Handle(ListOrganizationsRequest request, CancellationToken cancellationToken)
    {
        var organizations = await _serviceContainer.OrganizationService
            .ListForUserAsync(_currentUser.UserId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<OrganizationSummary>>.Ok(organizations);
    }
}
