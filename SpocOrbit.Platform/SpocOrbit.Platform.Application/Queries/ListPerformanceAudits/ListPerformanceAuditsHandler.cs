using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListPerformanceAudits;

public class ListPerformanceAuditsHandler : IRequestHandler<ListPerformanceAuditsRequest, ApiResponse<IReadOnlyList<PerformanceAuditDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListPerformanceAuditsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<PerformanceAuditDto>>> Handle(ListPerformanceAuditsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceService.ListAuditsAsync(_currentUser.OrganizationId, request.WebsiteId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<PerformanceAuditDto>>.Ok(result);
    }
}
