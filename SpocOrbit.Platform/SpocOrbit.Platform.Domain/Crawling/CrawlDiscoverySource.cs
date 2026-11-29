namespace SpocOrbit.Platform.Domain.Crawling;

/// <summary>DG-ON-002: where a crawled URL was discovered. Persisted as these exact strings in crawl_pages.discovery_source.</summary>
public static class CrawlDiscoverySource
{
    public const string Homepage = "Homepage";
    public const string Sitemap = "Sitemap";
    public const string SeedUrl = "SeedURL";
    public const string InternalLink = "InternalLink";
}
