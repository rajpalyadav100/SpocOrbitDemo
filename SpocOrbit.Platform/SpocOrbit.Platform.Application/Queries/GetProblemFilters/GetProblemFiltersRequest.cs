using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Problems;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetProblemFilters;

/// <summary>BE-PROB-001 API: the options for the dashboard's filter controls (websites, categories, severities,
/// change and workflow statuses, rules) for the caller's organization.</summary>
public class GetProblemFiltersRequest : IRequest<ApiResponse<ProblemFilterOptionsDto>>
{
}
