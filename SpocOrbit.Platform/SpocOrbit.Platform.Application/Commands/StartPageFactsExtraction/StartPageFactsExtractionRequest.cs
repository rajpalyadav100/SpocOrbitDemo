using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.PageFacts;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.StartPageFactsExtraction;

/// <summary>DG-ON-003 API 1: queues HTML extraction for the eligible pages of a completed audit (crawl job).</summary>
public class StartPageFactsExtractionRequest : IRequest<ApiResponse<StartExtractionResponse>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public bool RetryFailedOnly { get; set; }
}
