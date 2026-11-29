using SpocOrbit.Platform.Domain.Entities;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Domain.Entities.Crawling;

public sealed class CrawlPage : AuditableEntity
{
    public Guid CrawlJobId { get; set; }
    public string Url { get; set; } = string.Empty;
    public CrawlPageStatus Status { get; set; } = CrawlPageStatus.Pending;
    public int? StatusCode { get; set; }
    public string? Title { get; set; }
    public string? ContentHash { get; set; }
    public int Depth { get; set; }
    public string? Error { get; set; }
    public DateTimeOffset? FetchedAt { get; set; }

    // ---- DG-ON-002 discovery provenance and fetch metadata ----
    public string? DiscoverySource { get; set; }
    public string? FinalUrl { get; set; }
    public string? RedirectChainJson { get; set; }
    public string? ContentType { get; set; }
    public long? ResponseBytes { get; set; }
    public DateTimeOffset? DiscoveredAt { get; set; }
    public DateTimeOffset? QueuedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? SkippedReason { get; set; }

    /// <summary>DG-CRAWL-XXX: SHA-256 of the crawl identity key; unique per job (ux_crawl_pages_job_urlkey).</summary>
    public byte[]? UrlKey { get; set; }
}
