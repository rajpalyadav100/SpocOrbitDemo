using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Notifications;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.UpdateNotificationPreference;

public class UpdateNotificationPreferenceRequest : IRequest<ApiResponse<NotificationPreferenceDto>>
{
    public bool WeeklyReportEnabled { get; set; }
    public bool CriticalAlertsEnabled { get; set; }
}

public class UpdateNotificationPreferenceHandler : IRequestHandler<UpdateNotificationPreferenceRequest, ApiResponse<NotificationPreferenceDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateNotificationPreferenceHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<NotificationPreferenceDto>> Handle(UpdateNotificationPreferenceRequest request, CancellationToken cancellationToken)
    {
        // OrganizationId/UserId always come from the authenticated caller — a user can only ever
        // update their own preferences, never another member's.
        var result = await _serviceContainer.NotificationPreferenceService
            .UpdateAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WeeklyReportEnabled,
                request.CriticalAlertsEnabled, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<NotificationPreferenceDto>.Ok(result, "Notification preferences updated.");
    }
}
