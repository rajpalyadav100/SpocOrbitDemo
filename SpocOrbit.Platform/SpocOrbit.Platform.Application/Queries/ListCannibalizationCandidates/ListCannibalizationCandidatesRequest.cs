using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;

namespace SpocOrbit.Platform.Application.Queries.ListCannibalizationCandidates;

/// <summary>BE-ON-010.4/.5: server-side paged, filtered potential cannibalization candidates. Heuristic results for review, never a diagnosis.</summary>
public class ListCannibalizationCandidatesRequest : IRequest<ApiResponse<PagedResult<CannibalizationCandidateDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid? AuditId { get; set; }
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Intent { get; set; }
    public string? Impact { get; set; }
    public double? MinSimilarity { get; set; }
    public double? MaxSimilarity { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
