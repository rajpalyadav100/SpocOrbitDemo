using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Commands.ReviewRecommendation;

/// <summary>BE-ON-011.7: moves a recommendation into review (InReview), or back to Pending when status is Pending. Invalid transitions return 409.</summary>
public class ReviewRecommendationRequest : IRequest<ApiResponse<RecommendationDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid Id { get; set; }
    public string? Status { get; set; }
}
