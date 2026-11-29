using MediatR;
using SpocOrbit.Platform.Application.Models.AuditNotifications;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.UpdateAuditNotificationPreferences;

public class UpdateAuditNotificationPreferencesHandler : IRequestHandler<UpdateAuditNotificationPreferencesRequest, ApiResponse<AuditNotificationPreferencesDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateAuditNotificationPreferencesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<AuditNotificationPreferencesDto>> Handle(UpdateAuditNotificationPreferencesRequest request, CancellationToken cancellationToken)
    {
        var preferences = new AuditNotificationPreferencesDto(request.EmailEnabled, request.InAppEnabled, request.AuditCompleted, request.AuditPartial,
            request.AuditFailed, request.NewIssues, request.ResolvedIssues, request.RegressedIssues, request.ScheduledRun, request.WeeklySummary);
        var result = await _serviceContainer.AuditNotificationService
            .UpdatePreferencesAsync(_currentUser.OrganizationId, _currentUser.UserId, preferences, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<AuditNotificationPreferencesDto>.Ok(result);
    }
}
