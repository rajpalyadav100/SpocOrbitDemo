using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Content;

namespace SpocOrbit.Platform.Application.Queries.GetContentSummary;

/// <summary>DG-ON-006: dashboard metrics, issue breakdowns, quality distribution and key insights of an audit ("NotEvaluated" when it has no analysis).</summary>
public class GetContentSummaryRequest : IRequest<ApiResponse<ContentSummaryDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
}
