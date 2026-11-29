using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Queries.GetRecommendationRelatedIssues;

/// <summary>BE-ON-011.6: linked SEO findings and their current statuses.</summary>
public class GetRecommendationRelatedIssuesRequest : IRequest<ApiResponse<IReadOnlyList<RecFindingDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid Id { get; set; }
}
