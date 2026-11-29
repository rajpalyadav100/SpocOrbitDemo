using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Commands.ExplainRecommendation;

/// <summary>BE-ON-011.3: AI explanation of an existing recommendation. Metered like any generation; the explanation is a suggestion and changes nothing.</summary>
public class ExplainRecommendationRequest : IRequest<ApiResponse<AiExplainDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid Id { get; set; }
    public string? IdempotencyKey { get; set; }
}
