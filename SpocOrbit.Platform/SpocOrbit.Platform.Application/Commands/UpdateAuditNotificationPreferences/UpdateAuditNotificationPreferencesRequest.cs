using MediatR;
using SpocOrbit.Platform.Application.Models.AuditNotifications;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Commands.UpdateAuditNotificationPreferences;

/// <summary>DG-ON-013 F2.5: replaces the caller's audit notification preferences (booleans only, so there is nothing further to validate).</summary>
public class UpdateAuditNotificationPreferencesRequest : IRequest<ApiResponse<AuditNotificationPreferencesDto>>
{
    public bool EmailEnabled { get; set; } = true;
    public bool InAppEnabled { get; set; } = true;
    public bool AuditCompleted { get; set; } = true;
    public bool AuditPartial { get; set; } = true;
    public bool AuditFailed { get; set; } = true;
    public bool NewIssues { get; set; } = true;
    public bool ResolvedIssues { get; set; } = true;
    public bool RegressedIssues { get; set; } = true;
    public bool ScheduledRun { get; set; }
    public bool WeeklySummary { get; set; } = true;
}
