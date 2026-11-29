using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Problems;
using SpocOrbit.Platform.Domain.Constants;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetProblemDashboard;

/// <summary>Org-wide problem list (DG-PROB-001). BE-PROB-001 adds multi-value filters (see
/// <see cref="ProblemFilterRequest"/>), <c>Sort</c> and the capped paging rules.</summary>
public class GetProblemDashboardRequest : ProblemFilterRequest, IRequest<ApiResponse<ProblemDashboardResponse>>
{
    /// <summary>Comma-separated; prefix a key with <c>-</c> for descending. Keys: severity, firstSeen, website,
    /// category, rule, url, occurrences, change. Ties are always broken by id.</summary>
    public string? Sort { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = PlatformDefaults.DefaultPageSize;
}
