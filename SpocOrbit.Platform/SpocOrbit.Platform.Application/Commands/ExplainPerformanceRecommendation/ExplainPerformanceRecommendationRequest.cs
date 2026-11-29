using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.ExplainPerformanceRecommendation;

/// <summary>DG-ON-012.F1.6: AI explanation and implementation guidance for a performance recommendation. An AI suggestion only (never applied to the website); metered with the monthly AI credits.</summary>
public class ExplainPerformanceRecommendationRequest : IRequest<ApiResponse<PerformanceExplainDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid Id { get; set; }
}
