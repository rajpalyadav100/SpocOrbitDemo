using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceOverview;

/// <summary>DG-ON-012.F1.7: website performance overview: official scores, Core Web Vitals per measurement type and device, trend, issue and recommendation counts. Missing data is reported as unavailable.</summary>
public class GetPerformanceOverviewRequest : IRequest<ApiResponse<PerformanceOverviewDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid? AuditId { get; set; }
}
