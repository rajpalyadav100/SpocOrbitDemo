using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.StructuredData;

namespace SpocOrbit.Platform.Application.Queries.ListStructuredDataIssues;

/// <summary>BE-ON-009: one row per SD rule and schema type of an audit snapshot with evidence; search, filters, sorting and paging are server-side.</summary>
public class ListStructuredDataIssuesRequest : IRequest<ApiResponse<PagedResult<StructuredDataIssueDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public string? Search { get; set; }
    public string? RuleCode { get; set; }
    public string? SchemaType { get; set; }
    public string? Severity { get; set; }
    public string? Status { get; set; }
    public string? PageUrl { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
