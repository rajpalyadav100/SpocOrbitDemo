using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditSchedule;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListAuditScheduleExecutions;

public class ListAuditScheduleExecutionsHandler : IRequestHandler<ListAuditScheduleExecutionsRequest, ApiResponse<PagedResult<AuditScheduleExecutionDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListAuditScheduleExecutionsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<AuditScheduleExecutionDto>>> Handle(ListAuditScheduleExecutionsRequest request, CancellationToken cancellationToken)
    {
        var page = await _serviceContainer.AuditScheduleService
            .ListExecutionsAsync(_currentUser.OrganizationId, request.WebsiteId, request.ScheduleId, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<AuditScheduleExecutionDto>>.Ok(page);
    }
}
