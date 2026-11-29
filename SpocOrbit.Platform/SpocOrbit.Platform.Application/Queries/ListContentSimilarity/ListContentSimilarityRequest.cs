using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Content;

namespace SpocOrbit.Platform.Application.Queries.ListContentSimilarity;

/// <summary>DG-ON-006: paged similarity candidates (identical and near-identical pages) of an audit with primary and similar URLs and scores. Candidates for review, not penalties.</summary>
public class ListContentSimilarityRequest : IRequest<ApiResponse<PagedResult<ContentSimilarityDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public string? Search { get; set; }
    public double? MinScore { get; set; }
    public string? Kind { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
