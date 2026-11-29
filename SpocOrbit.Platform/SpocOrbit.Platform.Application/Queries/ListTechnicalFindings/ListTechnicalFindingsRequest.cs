using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Technical;

namespace SpocOrbit.Platform.Application.Queries.ListTechnicalFindings;

/// <summary>DG-ON-004: paged rule results (one row per rule with its affected-page count) of an audit. Without a crawl job id the
/// website's latest evaluation is used.</summary>
public class ListTechnicalFindingsRequest : IRequest<ApiResponse<PagedResult<TechnicalFindingDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid? CrawlJobId { get; set; }
    public string? Search { get; set; }
    public string? Severity { get; set; }
    public string? Category { get; set; }
    public string? Status { get; set; }
    public string? RuleCode { get; set; }
    /// <summary>ruleCode, category, severity or affectedPages.</summary>
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
