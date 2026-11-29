using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.ArchiveAuditSchedule;

public class ArchiveAuditScheduleHandler : IRequestHandler<ArchiveAuditScheduleRequest, ApiResponse<bool>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ArchiveAuditScheduleHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<bool>> Handle(ArchiveAuditScheduleRequest request, CancellationToken cancellationToken)
    {
        await _serviceContainer.AuditScheduleService
            .ArchiveAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.ScheduleId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<bool>.Ok(true);
    }
}
