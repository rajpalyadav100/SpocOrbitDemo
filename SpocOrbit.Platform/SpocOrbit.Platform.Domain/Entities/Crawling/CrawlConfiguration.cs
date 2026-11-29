using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Entities;

namespace SpocOrbit.Platform.Domain.Entities.Crawling;

/// <summary>DG-ON-002: per-website crawl configuration (one active configuration per website). Table: seo_audit_configurations.</summary>
public sealed class CrawlConfiguration : AuditableEntity, ITenantOwned
{
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public string Name { get; set; } = "Default website crawl";
    public int MaxPages { get; set; }
    public int MaxDepth { get; set; }
    public int TimeLimitSeconds { get; set; }
    public long MaxPageSizeBytes { get; set; }
    public int MaxConcurrency { get; set; }
    public decimal RequestsPerHostSecond { get; set; }
    public bool DiscoverHomepage { get; set; } = true;
    public bool DiscoverSitemap { get; set; } = true;
    public bool DiscoverSeedUrls { get; set; } = true;
    public string? SeedUrlsJson { get; set; }
    public string? AllowedDomainsJson { get; set; }
    public bool RespectRobotsTxt { get; set; } = true;
    public bool FollowRedirects { get; set; } = true;
    public string? RuleSetVersion { get; set; }
    /// <summary>DG-ON-XXX: JSON array of PostCrawlModules codes run after every completed crawl; null = never chosen (defaults apply).</summary>
    public string? PostCrawlModulesJson { get; set; }
    public bool IsDefault { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public Guid? CreatedBy { get; set; }

    /// <summary>Allows the repository/service to re-use a known id when updating an existing configuration.</summary>
    public void UseId(Guid id) => Id = id;
}
