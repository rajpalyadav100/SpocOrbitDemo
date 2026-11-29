using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.StructuredData;

namespace SpocOrbit.Platform.Application.Commands.RunStructuredDataAnalysis;

/// <summary>BE-ON-009: queues structured data detection and validation for a completed audit (idempotent while one is queued or running).</summary>
public class RunStructuredDataAnalysisRequest : IRequest<ApiResponse<StructuredDataRunResultDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
}
