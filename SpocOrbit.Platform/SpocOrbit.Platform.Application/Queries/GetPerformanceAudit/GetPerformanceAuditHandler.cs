using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceAudit;

public class GetPerformanceAuditHandler : IRequestHandler<GetPerformanceAuditRequest, ApiResponse<PerformanceAuditDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetPerformanceAuditHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PerformanceAuditDto>> Handle(GetPerformanceAuditRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceService.GetAuditAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PerformanceAuditDto>.Ok(result);
    }
}
