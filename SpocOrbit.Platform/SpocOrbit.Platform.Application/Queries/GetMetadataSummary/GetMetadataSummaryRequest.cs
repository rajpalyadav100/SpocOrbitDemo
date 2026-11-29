using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Metadata;

namespace SpocOrbit.Platform.Application.Queries.GetMetadataSummary;

/// <summary>DG-ON-005: dashboard metrics, issue breakdowns and key insights of one audit ("NotEvaluated" when it has no analysis).</summary>
public class GetMetadataSummaryRequest : IRequest<ApiResponse<MetadataSummaryDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
}
