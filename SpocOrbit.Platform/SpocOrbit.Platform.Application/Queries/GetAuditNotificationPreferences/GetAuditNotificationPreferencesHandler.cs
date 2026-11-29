using MediatR;
using SpocOrbit.Platform.Application.Models.AuditNotifications;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetAuditNotificationPreferences;

public class GetAuditNotificationPreferencesHandler : IRequestHandler<GetAuditNotificationPreferencesRequest, ApiResponse<AuditNotificationPreferencesDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetAuditNotificationPreferencesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<AuditNotificationPreferencesDto>> Handle(GetAuditNotificationPreferencesRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.AuditNotificationService
            .GetPreferencesAsync(_currentUser.OrganizationId, _currentUser.UserId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<AuditNotificationPreferencesDto>.Ok(result);
    }
}
