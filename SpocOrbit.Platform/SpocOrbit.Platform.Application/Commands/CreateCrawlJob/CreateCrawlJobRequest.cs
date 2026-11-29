using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Behaviours;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.CreateCrawlJob;

/// <summary>Starts a crawl for a website. AUTH-002: requires a verified email.</summary>
public class CreateCrawlJobRequest : IRequest<ApiResponse<CrawlJobDto>>, IRequiresVerifiedEmail
{
    public Guid WebsiteId { get; set; }
    public string? IdempotencyKey { get; set; }

    // ---- DG-ON-002 (all optional; omitted = use the saved configuration of the website) ----
    public Guid? ConfigurationId { get; set; }
    public CrawlSourcesInput? Sources { get; set; }
    public List<string>? SeedUrls { get; set; }
}
