using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.LinksImages;

namespace SpocOrbit.Platform.Application.Commands.RunLinksImagesAnalysis;

/// <summary>DG-ON-007: queues (or returns the already queued/running) link and image analysis of a completed audit. The work runs in the background worker.</summary>
public class RunLinksImagesAnalysisRequest : IRequest<ApiResponse<LinksImagesRunResultDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
}
