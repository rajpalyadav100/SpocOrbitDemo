using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Sitemap;

namespace SpocOrbit.Platform.Application.Commands.RunSitemapValidation;

/// <summary>BE-ON-008: queues (or returns the already queued/running) sitemap validation of a completed audit. The work runs in the background worker.</summary>
public class RunSitemapValidationRequest : IRequest<ApiResponse<SitemapRunResultDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
}
