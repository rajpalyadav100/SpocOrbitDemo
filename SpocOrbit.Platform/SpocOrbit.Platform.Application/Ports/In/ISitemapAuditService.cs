using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Sitemap;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// BE-ON-008: sitemap discovery, parsing and indexability validation. Every call first proves the website belongs to the organization and the audit (crawl job)
/// belongs to that website (otherwise 404). A run is queued (one active run per audit) and executed by the background worker: robots.txt and common-location
/// discovery, safe download and XML parsing of sitemaps and nested indexes, URL normalization, comparison with the audit's crawl and page facts, findings
/// SM-001..SM-011 in <c>seo_findings</c> and an immutable snapshot. Reads use the persisted rows and that snapshot, so totals and listings describe one audit.
/// </summary>
public interface ISitemapAuditService
{
    /// <summary>Queues a validation of a completed audit. Idempotent while one is queued or running. 409 if the audit is not completed.</summary>
    Task<SitemapRunResultDto> RunAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>Worker entry point: claims and executes one queued run. Returns 1 when a run was handled, otherwise 0. Never throws for a run's failure.</summary>
    Task<int> ProcessPendingAsync(TimeSpan lease, CancellationToken ct = default);

    Task<SitemapSummaryDto> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    Task<PagedResult<SitemapDto>> ListSitemapsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, SitemapListFilter filter, int page, int pageSize,
        CancellationToken ct = default);

    Task<SitemapDetailDto> GetSitemapAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid sitemapId, CancellationToken ct = default);

    /// <summary>Design gap 7: the stored XML of one sitemap file of the audit (404 for another audit's or tenant's sitemap).</summary>
    Task<SitemapSourceDto> GetSitemapSourceAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid sitemapId, CancellationToken ct = default);

    Task<PagedResult<SitemapUrlDto>> ListUrlsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid sitemapId, SitemapUrlFilter filter, int page, int pageSize,
        CancellationToken ct = default);

    Task<PagedResult<SitemapIssueDto>> ListIssuesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, SitemapIssueFilter filter, int page, int pageSize,
        CancellationToken ct = default);

    Task<SitemapIssueDetailDto> GetIssueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid issueId, CancellationToken ct = default);

    /// <summary>GAP-24: sets the GAP-18 unified status of the issue's rule across the website, or the IgnoredThisRun overlay for this audit only.
    /// Resolved or an unknown value is a 422; another tenant's audit or an unknown issue a 404; a rule with nothing affected a 409.</summary>
    Task<OnPageIssueStatusUpdateDto> UpdateIssueStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid crawlJobId, Guid issueId, string status,
        CancellationToken ct = default);

    /// <summary>GAP-06: prepares a CSV of the filtered issues (<see cref="SitemapExportScopes.Issues"/>) or of one sitemap file's filtered URLs
    /// (<see cref="SitemapExportScopes.Urls"/>, requires <paramref name="sitemapId"/>) with the same filters and order as the lists. Ownership is checked
    /// before returning (404); issues without a completed run is a 409.</summary>
    Task<SitemapExportDto> PrepareExportAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string scope, Guid? sitemapId, SitemapIssueFilter issueFilter,
        SitemapUrlFilter urlFilter, CancellationToken ct = default);

    Task<SitemapComparisonDto> GetComparisonAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);
}
