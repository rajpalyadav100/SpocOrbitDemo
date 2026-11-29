using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Metadata;

namespace SpocOrbit.Platform.Application.Queries.ListMetadataIssues;

/// <summary>DG-ON-005: one row per rule (metadata and heading findings) of an audit snapshot with its affected-page count.
/// <see cref="IssueType"/> (All, Metadata, Heading) separates the Metadata Issues and Heading Issues tabs.</summary>
public class ListMetadataIssuesRequest : IRequest<ApiResponse<PagedResult<MetadataIssueDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public string? Search { get; set; }
    public string? Severity { get; set; }
    public string? Status { get; set; }
    public string? Category { get; set; }
    public string? IssueType { get; set; }
    public string? RuleCode { get; set; }
    /// <summary>ruleCode, severity, affectedPages, category or status.</summary>
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
