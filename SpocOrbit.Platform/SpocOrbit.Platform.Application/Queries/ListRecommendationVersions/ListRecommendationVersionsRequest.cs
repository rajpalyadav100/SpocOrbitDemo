using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Queries.ListRecommendationVersions;

/// <summary>BE-ON-011.5: every saved version of a recommendation, newest first; the current one is flagged.</summary>
public class ListRecommendationVersionsRequest : IRequest<ApiResponse<IReadOnlyList<RecVersionDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid Id { get; set; }
}
