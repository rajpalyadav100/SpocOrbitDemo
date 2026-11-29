using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Technical;

namespace SpocOrbit.Platform.Application.Queries.ListTechnicalPageAnalysis;

/// <summary>DG-ON-004: page-level analysis tab of an audit. <see cref="Kind"/> is one of <c>indexability</c>, <c>canonicals</c>,
/// <c>redirects</c>, <c>robots</c>, <c>response-headers</c> (the five endpoints share this one read model).</summary>
public class ListTechnicalPageAnalysisRequest : IRequest<ApiResponse<PagedResult<object>>>
{
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string? Search { get; set; }
    /// <summary>Tab-specific class filter (indexability class, canonical status, redirect status, robots.txt state or HTTP status code).</summary>
    public string? Status { get; set; }
    /// <summary>Only <c>url</c> is sortable on the analysis tabs; any other value is ignored by the UI contract and rejected here.</summary>
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
