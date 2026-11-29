using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.StartPerformanceAudit;

public class StartPerformanceAuditHandler : IRequestHandler<StartPerformanceAuditRequest, ApiResponse<PerformanceAuditDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public StartPerformanceAuditHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PerformanceAuditDto>> Handle(StartPerformanceAuditRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceService.StartAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, new PerformanceStartInput(request.CrawlJobId, request.PageIds is { Count: > 0 } ? request.PageIds : request.PageId is { } p ? new List<Guid> { p } : null, request.Devices is { Count: > 0 } ? request.Devices : string.IsNullOrWhiteSpace(request.Device) || request.Device.Equals("Both", StringComparison.OrdinalIgnoreCase) ? null : new List<string> { request.Device }), cancellationToken).ConfigureAwait(false);
        return ApiResponse<PerformanceAuditDto>.Ok(result);
    }
}
