using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.GeneratePerformanceRecommendations;

/// <summary>DG-ON-012.F1.5: creates rule-based improvement recommendations from a finished performance audit's issues (optionally one page). Idempotent per audit, page and rule.</summary>
public class GeneratePerformanceRecommendationsRequest : IRequest<ApiResponse<PerformanceGenerateResultDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public Guid? PageId { get; set; }
}
