using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Commands.ApproveRecommendation;

/// <summary>BE-ON-011.7: approves a recommendation (invalid transitions return 409). Approval only changes the recommendation state; nothing on the live website is published or modified.</summary>
public class ApproveRecommendationRequest : IRequest<ApiResponse<RecommendationDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid Id { get; set; }
    public bool CreateFixTask { get; set; }
}
