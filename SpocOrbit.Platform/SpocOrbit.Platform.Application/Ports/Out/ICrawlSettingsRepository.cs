using SpocOrbit.Platform.Application.Models.Crawl;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// DG-ON-017: persistence for the On-Page SEO Settings page over the existing seo_audit_configurations, crawl_schedules and crawl_pages
/// tables plus the append-only crawl_settings_events history. Every statement filters organization_id.
/// </summary>
public interface ICrawlSettingsRepository
{
    /// <summary>Writes the configuration, the schedule (when given) and the change events atomically (one transaction).</summary>
    Task SaveAsync(CrawlSettingsSave save, CancellationToken ct = default);

    /// <summary>Appends one crawl_settings_events row (e.g. a Run Crawl Now request).</summary>
    Task AddEventAsync(Guid organizationId, Guid websiteId, string eventType, Guid? crawlJobId, Guid? actorUserId, string? newJson,
        CancellationToken ct = default);

    /// <summary>URLs fetched successfully by the website's latest completed crawl other than <paramref name="excludeJobId"/>.</summary>
    Task<IReadOnlyList<string>> ListPreviousCrawlUrlsAsync(Guid organizationId, Guid websiteId, Guid excludeJobId, int limit,
        CancellationToken ct = default);

    /// <summary>
    /// Fetched pages of <paramref name="crawlJobId"/> that are new or whose content hash differs from the same page (url_key) in the
    /// website's previous completed crawl.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListChangedPageIdsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int limit,
        CancellationToken ct = default);
}
