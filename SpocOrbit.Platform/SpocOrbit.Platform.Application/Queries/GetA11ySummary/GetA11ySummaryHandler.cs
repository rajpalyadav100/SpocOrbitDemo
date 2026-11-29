using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetA11ySummary;

public class GetA11ySummaryHandler : IRequestHandler<GetA11ySummaryRequest, ApiResponse<AccessibilitySummaryDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetA11ySummaryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<AccessibilitySummaryDto>> Handle(GetA11ySummaryRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.AccessibilityService
            .GetSummaryAsync(_currentUser.OrganizationId, request.WebsiteId, request.CrawlJobId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<AccessibilitySummaryDto>.Ok(result);
    }
}
