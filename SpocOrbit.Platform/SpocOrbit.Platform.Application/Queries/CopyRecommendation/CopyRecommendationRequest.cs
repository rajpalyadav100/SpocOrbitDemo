using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Queries.CopyRecommendation;

/// <summary>BE-ON-011.7: copy is a READ operation (exposed as POST by the route table): returns the copyable text of a recommendation the caller may access.</summary>
public class CopyRecommendationRequest : IRequest<ApiResponse<RecommendationCopyDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid Id { get; set; }
}
