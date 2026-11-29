using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Queries.ListAuditHistory;

/// <summary>DG-ON-013 F1.2: server-side paged, sortable, filterable audit snapshot history of a website.</summary>
public class ListAuditHistoryRequest : IRequest<ApiResponse<PagedResult<AuditHistoryItemDto>>>
{
    public Guid WebsiteId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Type { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
}
