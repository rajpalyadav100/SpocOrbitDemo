using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.RequestPerformanceReaudit;

public class RequestPerformanceReauditHandler : IRequestHandler<RequestPerformanceReauditRequest, ApiResponse<PerformanceAuditDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public RequestPerformanceReauditHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PerformanceAuditDto>> Handle(RequestPerformanceReauditRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceComparisonService.RequestReauditAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.PageId, new PerformanceReauditInput(request.FixPlanId), cancellationToken).ConfigureAwait(false);
        return ApiResponse<PerformanceAuditDto>.Ok(result);
    }
}
