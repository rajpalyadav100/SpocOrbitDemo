using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Queries.CompareRecommendationVersions;

/// <summary>BE-ON-011.5: field-level comparison of two versions (a read operation exposed as POST because it takes a body).</summary>
public class CompareRecommendationVersionsRequest : IRequest<ApiResponse<RecVersionCompareDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid Id { get; set; }
    public Guid FromVersionId { get; set; }
    public Guid ToVersionId { get; set; }
}
