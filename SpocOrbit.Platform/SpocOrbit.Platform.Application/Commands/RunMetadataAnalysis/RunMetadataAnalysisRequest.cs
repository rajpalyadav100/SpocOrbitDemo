using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Metadata;

namespace SpocOrbit.Platform.Application.Commands.RunMetadataAnalysis;

/// <summary>DG-ON-005: queues (or re-queues) the Metadata and Heading analysis of a completed audit from its stored page facts.
/// Idempotent while a run for the audit is queued or running.</summary>
public class RunMetadataAnalysisRequest : IRequest<ApiResponse<MetadataRunResultDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
}
