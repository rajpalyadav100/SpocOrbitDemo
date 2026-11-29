using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Exceptions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetUsage;

public class GetUsageHandler : IRequestHandler<GetUsageRequest, ApiResponse<UsageSnapshot>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetUsageHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<UsageSnapshot>> Handle(GetUsageRequest request, CancellationToken cancellationToken)
    {
        if (!_currentUser.HasOrganization)
        {
            throw new ForbiddenException("Select a workspace to view its usage.");
        }

        var snapshot = await _serviceContainer.EntitlementService
            .GetSnapshotAsync(_currentUser.OrganizationId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<UsageSnapshot>.Ok(snapshot);
    }
}
