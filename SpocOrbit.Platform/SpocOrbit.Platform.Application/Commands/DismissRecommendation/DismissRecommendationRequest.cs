using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Commands.DismissRecommendation;

/// <summary>BE-ON-011.7: dismisses a recommendation (invalid transitions return 409). Dismissed recommendations keep their version history.</summary>
public class DismissRecommendationRequest : IRequest<ApiResponse<RecommendationDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid Id { get; set; }
}
