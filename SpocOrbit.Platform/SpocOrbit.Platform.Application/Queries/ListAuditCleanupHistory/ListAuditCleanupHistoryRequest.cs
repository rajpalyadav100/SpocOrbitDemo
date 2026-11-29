using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditRetention;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Queries.ListAuditCleanupHistory;

/// <summary>DG-ON-013 F2.8: cleanup runs of the organization, newest first (counts, attempts, status, failure detail). Administrators only.</summary>
public class ListAuditCleanupHistoryRequest : IRequest<ApiResponse<PagedResult<CleanupRunDto>>>
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}
