using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;

namespace SpocOrbit.Platform.Application.Commands.RunCannibalizationAnalysis;

/// <summary>BE-ON-010.4: queues the cannibalization analysis of a completed audit for the background worker. A run already queued or running is returned unchanged.</summary>
public class RunCannibalizationAnalysisRequest : IRequest<ApiResponse<CannibalizationRunResultDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
}
