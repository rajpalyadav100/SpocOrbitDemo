using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Monitoring;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetComparisonDetail;

public class GetComparisonDetailHandler : IRequestHandler<GetComparisonDetailRequest, ApiResponse<ComparisonDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetComparisonDetailHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<ComparisonDetailDto>> Handle(GetComparisonDetailRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.RegressionEngine
            .GetDetailAsync(_currentUser.OrganizationId, request.WebsiteId, request.ComparisonId, request.Classification, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<ComparisonDetailDto>.Ok(result);
    }
}
