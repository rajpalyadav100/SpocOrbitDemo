using MediatR;
using SpocOrbit.Platform.Application.Models.AuditNotifications;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Queries.GetAuditNotificationPreferences;

/// <summary>DG-ON-013 F2.5: the caller's audit notification preferences (channels and events). Always the authenticated user's own.</summary>
public class GetAuditNotificationPreferencesRequest : IRequest<ApiResponse<AuditNotificationPreferencesDto>>
{
}
