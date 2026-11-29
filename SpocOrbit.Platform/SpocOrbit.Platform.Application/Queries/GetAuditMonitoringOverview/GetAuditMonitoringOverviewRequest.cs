using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Queries.GetAuditMonitoringOverview;

/// <summary>DG-ON-013 F1.8: aggregated audit monitoring for a website over [From, To) (UTC); defaults to the last 30 days.</summary>
public class GetAuditMonitoringOverviewRequest : IRequest<ApiResponse<AuditMonitoringOverviewDto>>
{
    public Guid WebsiteId { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
}
