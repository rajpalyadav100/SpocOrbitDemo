using MediatR;
using SpocOrbit.Platform.Application.Models.AuditSchedule;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.SetAuditScheduleStatus;

public class SetAuditScheduleStatusHandler : IRequestHandler<SetAuditScheduleStatusRequest, ApiResponse<AuditScheduleDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public SetAuditScheduleStatusHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<AuditScheduleDto>> Handle(SetAuditScheduleStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.AuditScheduleService
            .SetStatusAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.ScheduleId, request.Status, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<AuditScheduleDto>.Ok(result);
    }
}
