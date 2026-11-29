using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Commands.CompleteRecommendation;

/// <summary>BE-ON-011.7: marks as completed a recommendation (invalid transitions return 409). Only an Approved recommendation can be completed.</summary>
public class CompleteRecommendationRequest : IRequest<ApiResponse<RecommendationDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid Id { get; set; }
}
