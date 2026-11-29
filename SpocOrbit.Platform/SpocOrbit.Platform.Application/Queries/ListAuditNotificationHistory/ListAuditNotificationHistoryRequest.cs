using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditNotifications;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Queries.ListAuditNotificationHistory;

/// <summary>DG-ON-013 F2.9: audit notification deliveries (status, attempts, retry state), newest first; optionally one website and one status (Pending/Sent/Failed).</summary>
public class ListAuditNotificationHistoryRequest : IRequest<ApiResponse<PagedResult<AuditNotificationHistoryDto>>>
{
    public Guid? WebsiteId { get; set; }
    public string? Status { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}
