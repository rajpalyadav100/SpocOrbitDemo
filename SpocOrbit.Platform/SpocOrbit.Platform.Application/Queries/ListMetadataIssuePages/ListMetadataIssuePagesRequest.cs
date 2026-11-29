using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Metadata;

namespace SpocOrbit.Platform.Application.Queries.ListMetadataIssuePages;

/// <summary>DG-ON-005: paged affected pages (with issue evidence) of one issue of an audit.</summary>
public class ListMetadataIssuePagesRequest : IRequest<ApiResponse<PagedResult<MetadataAffectedPageDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public Guid IssueId { get; set; }
    public string? Search { get; set; }
    public string? Indexability { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
