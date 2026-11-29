using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Queries.ListAuditSnapshotPages;

/// <summary>DG-ON-013 F1.3: the pages crawled by the audit behind a snapshot (paged, optional URL search).</summary>
public class ListAuditSnapshotPagesRequest : IRequest<ApiResponse<PagedResult<SnapshotPageDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid SnapshotId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string? Search { get; set; }
}
