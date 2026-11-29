using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Notifications;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetNotificationPreference;

public class GetNotificationPreferenceRequest : IRequest<ApiResponse<NotificationPreferenceDto>>
{
}

public class GetNotificationPreferenceHandler : IRequestHandler<GetNotificationPreferenceRequest, ApiResponse<NotificationPreferenceDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetNotificationPreferenceHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<NotificationPreferenceDto>> Handle(GetNotificationPreferenceRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.NotificationPreferenceService
            .GetAsync(_currentUser.OrganizationId, _currentUser.UserId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<NotificationPreferenceDto>.Ok(result);
    }
}
