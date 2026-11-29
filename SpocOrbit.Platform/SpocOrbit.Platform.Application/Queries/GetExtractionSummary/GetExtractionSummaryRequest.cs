using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.PageFacts;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetExtractionSummary;

/// <summary>DG-ON-003 API 2: extraction summary computed from persisted rows.</summary>
public class GetExtractionSummaryRequest : IRequest<ApiResponse<ExtractionSummaryDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
}
