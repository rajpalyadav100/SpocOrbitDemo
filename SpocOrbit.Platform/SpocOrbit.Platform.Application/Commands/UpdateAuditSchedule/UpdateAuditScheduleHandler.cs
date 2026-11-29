using MediatR;
using SpocOrbit.Platform.Application.Models.AuditSchedule;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.UpdateAuditSchedule;

public class UpdateAuditScheduleHandler : IRequestHandler<UpdateAuditScheduleRequest, ApiResponse<AuditScheduleDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateAuditScheduleHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<AuditScheduleDto>> Handle(UpdateAuditScheduleRequest request, CancellationToken cancellationToken)
    {
        var input = new AuditScheduleInput(request.Name, request.Frequency, request.Timezone, request.DayOfWeek, request.TimeOfDay,
            request.PageScope, request.SelectedPages, request.DayOfMonth);
        var result = await _serviceContainer.AuditScheduleService
            .UpdateAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.ScheduleId, input, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<AuditScheduleDto>.Ok(result);
    }
}
