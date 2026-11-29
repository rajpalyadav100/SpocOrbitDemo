using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Monitoring;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetComparisonHistory;

public class GetComparisonHistoryHandler : IRequestHandler<GetComparisonHistoryRequest, ApiResponse<IReadOnlyList<ComparisonSummaryDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetComparisonHistoryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<ComparisonSummaryDto>>> Handle(GetComparisonHistoryRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.RegressionEngine
            .GetHistoryAsync(_currentUser.OrganizationId, request.WebsiteId, request.Limit, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<ComparisonSummaryDto>>.Ok(result);
    }
}
