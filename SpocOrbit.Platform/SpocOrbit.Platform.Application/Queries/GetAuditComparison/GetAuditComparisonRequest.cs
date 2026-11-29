using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Queries.GetAuditComparison;

/// <summary>DG-ON-013 F1.4: one stored snapshot comparison, optionally filtered to a single classification (New/Resolved/Persistent/Regressed).</summary>
public class GetAuditComparisonRequest : IRequest<ApiResponse<AuditComparisonDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid ComparisonId { get; set; }
    public string? Classification { get; set; }
}
