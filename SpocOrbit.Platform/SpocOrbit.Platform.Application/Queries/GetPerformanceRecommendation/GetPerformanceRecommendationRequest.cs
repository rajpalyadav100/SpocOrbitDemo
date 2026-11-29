using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceRecommendation;

/// <summary>DG-ON-012.F1.7: one performance recommendation with its evidence reference, provider estimate and stored AI explanation (if any).</summary>
public class GetPerformanceRecommendationRequest : IRequest<ApiResponse<PerformanceRecommendationDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid Id { get; set; }
}
