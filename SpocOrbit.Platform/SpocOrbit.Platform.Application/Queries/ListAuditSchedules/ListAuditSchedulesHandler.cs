using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditSchedule;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListAuditSchedules;

public class ListAuditSchedulesHandler : IRequestHandler<ListAuditSchedulesRequest, ApiResponse<PagedResult<AuditScheduleDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListAuditSchedulesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<AuditScheduleDto>>> Handle(ListAuditSchedulesRequest request, CancellationToken cancellationToken)
    {
        var page = await _serviceContainer.AuditScheduleService
            .ListAsync(_currentUser.OrganizationId, request.WebsiteId, request.Status, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<AuditScheduleDto>>.Ok(page);
    }
}
