using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Content;

namespace SpocOrbit.Platform.Application.Commands.RunContentAnalysis;

/// <summary>DG-ON-006: queues (or re-queues) the content analysis of a completed audit from its stored page facts. Idempotent while a run for the audit is queued or running.</summary>
public class RunContentAnalysisRequest : IRequest<ApiResponse<ContentRunResultDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
}
