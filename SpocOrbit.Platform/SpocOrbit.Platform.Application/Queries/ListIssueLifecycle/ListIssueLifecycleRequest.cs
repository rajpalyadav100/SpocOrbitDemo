using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Queries.ListIssueLifecycle;

/// <summary>DG-ON-013 F1.5-F1.7: current lifecycle classification and review status of a website's issues (paged, filterable).</summary>
public class ListIssueLifecycleRequest : IRequest<ApiResponse<PagedResult<IssueLifecycleItemDto>>>
{
    public Guid WebsiteId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string? Classification { get; set; }
    public string? ReviewStatus { get; set; }
    public string? Search { get; set; }
    // Design gap 6: severity, category, last-detected date range [From, To) and sorting.
    public string? Severity { get; set; }
    public string? Category { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
}
