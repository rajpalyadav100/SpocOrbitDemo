using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.AnalyzePerformancePage;

public class AnalyzePerformancePageHandler : IRequestHandler<AnalyzePerformancePageRequest, ApiResponse<PerformanceAuditDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public AnalyzePerformancePageHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PerformanceAuditDto>> Handle(AnalyzePerformancePageRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceService.AnalyzePageAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.PageId, request.Devices, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PerformanceAuditDto>.Ok(result);
    }
}
