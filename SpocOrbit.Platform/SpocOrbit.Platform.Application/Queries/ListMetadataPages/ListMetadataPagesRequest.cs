using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Metadata;

namespace SpocOrbit.Platform.Application.Queries.ListMetadataPages;

/// <summary>DG-ON-005: server-side paginated pages of one audit snapshot with search, status/indexability/issue-category/content-type filters and sorting.</summary>
public class ListMetadataPagesRequest : IRequest<ApiResponse<PagedResult<MetadataPageDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Indexability { get; set; }
    public string? IssueCategory { get; set; }
    public string? ContentType { get; set; }
    /// <summary>url, title, canonical, indexability, issues, wordCount, lastCrawled or status.</summary>
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
