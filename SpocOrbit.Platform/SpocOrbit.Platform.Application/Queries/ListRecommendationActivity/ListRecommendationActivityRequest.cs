using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Queries.ListRecommendationActivity;

/// <summary>BE-ON-011.5: the audit trail of a recommendation (created, updated, AI saved, approved, dismissed, restored), newest first.</summary>
public class ListRecommendationActivityRequest : IRequest<ApiResponse<IReadOnlyList<RecActivityDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid Id { get; set; }
}
