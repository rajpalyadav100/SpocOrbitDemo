using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Problems;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetProblemSummary;

/// <summary>BE-PROB-001 API: organization-wide counts for the same filters as the list. Cached briefly per
/// organization + filter set; "current" totals exclude Resolved.</summary>
public class GetProblemSummaryRequest : ProblemFilterRequest, IRequest<ApiResponse<ProblemOverviewDto>>
{
}
