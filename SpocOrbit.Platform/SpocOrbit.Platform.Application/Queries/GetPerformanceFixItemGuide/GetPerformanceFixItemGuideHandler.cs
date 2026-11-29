using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceFixItemGuide;

public class GetPerformanceFixItemGuideHandler : IRequestHandler<GetPerformanceFixItemGuideRequest, ApiResponse<FixItemGuideDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetPerformanceFixItemGuideHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<FixItemGuideDto>> Handle(GetPerformanceFixItemGuideRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceFixPlanService.GetItemGuideAsync(_currentUser.OrganizationId, request.WebsiteId, request.PlanId, request.ItemId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<FixItemGuideDto>.Ok(result);
    }
}
