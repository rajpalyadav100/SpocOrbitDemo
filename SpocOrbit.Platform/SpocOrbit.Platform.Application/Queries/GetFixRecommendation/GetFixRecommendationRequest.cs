using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetFixRecommendation;

public class GetFixRecommendationRequest : IRequest<ApiResponse<FixRecommendationDto>>
{
    public ProblemSource Source { get; set; }
    public Guid FindingId { get; set; }
}
