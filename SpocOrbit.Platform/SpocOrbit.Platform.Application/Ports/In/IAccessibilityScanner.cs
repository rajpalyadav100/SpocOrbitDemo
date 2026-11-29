namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>Runs an automated accessibility scan (axe-core) against a live page and persists findings.
/// Best-effort: failures are recorded on the page (<c>crawl_pages.a11y_*</c>), logged and swallowed so a
/// scan failure never fails the crawl job.</summary>
public interface IAccessibilityScanner
{
    /// <param name="crawlPageId">The persisted crawl page, when known, so its scan status can be recorded.</param>
    /// <param name="depth">Crawl depth of the page; unverified websites are only scanned at depth 0.</param>
    Task ScanPageAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, string url,
        Guid? crawlPageId = null, int depth = 0, CancellationToken ct = default);

    /// <summary>Records why a page was not scanned (e.g. fetch failed / not HTML) without running axe.</summary>
    Task RecordSkippedAsync(Guid crawlPageId, string status, CancellationToken ct = default);
}
