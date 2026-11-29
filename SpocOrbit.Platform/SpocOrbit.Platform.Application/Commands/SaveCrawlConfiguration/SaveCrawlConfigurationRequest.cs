using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.SaveCrawlConfiguration;

/// <summary>
/// DG-ON-002: creates or updates a website crawl configuration. <see cref="ConfigurationId"/> comes from the route when the
/// client addresses an existing configuration; it must belong to the website or the call is a 404. Omitted fields keep their value.
/// </summary>
public class SaveCrawlConfigurationRequest : IRequest<ApiResponse<CrawlConfigurationDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid? ConfigurationId { get; set; }
    public string? Name { get; set; }
    public CrawlLimitsInput? Limits { get; set; }
    public CrawlSourcesInput? Sources { get; set; }
    public List<string>? SeedUrls { get; set; }
    public List<string>? AllowedDomains { get; set; }
    public CrawlPolicyInput? Policy { get; set; }
    /// <summary>DG-ON-XXX: analyses run automatically after every crawl (PostCrawlModules codes). Omit to keep; [] turns all off.</summary>
    public List<string>? PostCrawlAnalyses { get; set; }
}
