using MediatR;
using SpocOrbit.Platform.Application.Models.AuditSchedule;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetAuditSchedule;

public class GetAuditScheduleHandler : IRequestHandler<GetAuditScheduleRequest, ApiResponse<AuditScheduleDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetAuditScheduleHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<AuditScheduleDto>> Handle(GetAuditScheduleRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.AuditScheduleService
            .GetAsync(_currentUser.OrganizationId, request.WebsiteId, request.ScheduleId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<AuditScheduleDto>.Ok(result);
    }
}
