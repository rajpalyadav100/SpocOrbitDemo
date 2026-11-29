using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Queries.GetRecommendationEvidence;

/// <summary>BE-ON-011.6: supporting page facts and SEO evidence read from existing crawl/page/finding records; unavailable data is absent, never invented.</summary>
public class GetRecommendationEvidenceRequest : IRequest<ApiResponse<RecEvidenceDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid Id { get; set; }
}
