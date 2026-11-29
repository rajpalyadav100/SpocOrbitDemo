using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Queries.GetRecommendationVersion;

/// <summary>BE-ON-011.5: one specific version of a recommendation.</summary>
public class GetRecommendationVersionRequest : IRequest<ApiResponse<RecVersionDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
}
