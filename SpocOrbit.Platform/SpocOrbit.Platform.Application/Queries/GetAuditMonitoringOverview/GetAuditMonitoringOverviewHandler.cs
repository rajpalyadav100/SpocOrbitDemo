using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetAuditMonitoringOverview;

public class GetAuditMonitoringOverviewHandler : IRequestHandler<GetAuditMonitoringOverviewRequest, ApiResponse<AuditMonitoringOverviewDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetAuditMonitoringOverviewHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<AuditMonitoringOverviewDto>> Handle(GetAuditMonitoringOverviewRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.AuditHistoryService
            .GetOverviewAsync(_currentUser.OrganizationId, request.WebsiteId, request.From, request.To, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<AuditMonitoringOverviewDto>.Ok(result);
    }
}
