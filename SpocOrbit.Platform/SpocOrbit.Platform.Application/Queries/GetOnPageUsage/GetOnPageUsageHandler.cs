using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Exceptions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageUsage;

/// <summary>GAP-14: reads the organization's On-Page usage through <see cref="IOnPageUsageMeter"/>. Read-only.</summary>
public class GetOnPageUsageHandler : IRequestHandler<GetOnPageUsageRequest, ApiResponse<OnPageUsageSnapshot>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetOnPageUsageHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageUsageSnapshot>> Handle(GetOnPageUsageRequest request, CancellationToken cancellationToken)
    {
        if (!_currentUser.HasOrganization)
        {
            throw new ForbiddenException("Select a workspace to view its usage.");
        }

        var snapshot = await _serviceContainer.OnPageUsageMeter
            .GetSnapshotAsync(_currentUser.OrganizationId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<OnPageUsageSnapshot>.Ok(snapshot);
    }
}
