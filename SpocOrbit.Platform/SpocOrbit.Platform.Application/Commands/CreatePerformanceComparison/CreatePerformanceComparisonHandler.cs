using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.CreatePerformanceComparison;

public class CreatePerformanceComparisonHandler : IRequestHandler<CreatePerformanceComparisonRequest, ApiResponse<PerformanceComparisonDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CreatePerformanceComparisonHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PerformanceComparisonDto>> Handle(CreatePerformanceComparisonRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceComparisonService.CreateComparisonAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.PageId, new PerformanceComparisonInput(request.ReauditId, request.BaselineAuditId, request.FixPlanId), cancellationToken).ConfigureAwait(false);
        return ApiResponse<PerformanceComparisonDto>.Ok(result);
    }
}
