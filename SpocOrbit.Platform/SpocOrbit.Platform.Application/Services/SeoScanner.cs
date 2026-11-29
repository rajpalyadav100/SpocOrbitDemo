using System.Diagnostics;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo;
using SpocOrbit.Platform.Domain.Enum;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>Runs SEO rules over crawled pages and persists findings (upsert by fingerprint).</summary>
public sealed class SeoScanner : ISeoScanner
{
    private readonly ISeoRuleEngine _engine;
    private readonly ISeoFindingRepository _findings;
    private readonly IPageFetcherResolver _fetchers;
    private readonly ILogger<SeoScanner> _logger;

    public SeoScanner(ISeoRuleEngine engine, ISeoFindingRepository findings, IPageFetcherResolver fetchers, ILogger<SeoScanner> logger)
    {
        _engine = engine;
        _findings = findings;
        _fetchers = fetchers;
        _logger = logger;
    }

    public async Task ScanPageAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, SeoPageContext page, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        // GAP-05: one owner per check. Applied at persistence (not in the engine) so single-page verification still sees raw rule codes.
        var results = SeoRuleOwnership.Apply(_engine.Evaluate(page), page);
        foreach (var f in results)
        {
            await _findings.UpsertAsync(organizationId, websiteId, crawlJobId, f.RuleCode, (int)f.Category,
                (int)f.Severity, f.Url, f.Evidence, f.Description, _engine.Fingerprint(f), ct);
        }
        sw.Stop();
        // Duration is emitted for Application Insights (crawl/rule timing).
        _logger.LogInformation("SEO scan of {Url}: {Count} finding(s) in {Elapsed}ms",
            page.FinalUrl, results.Count, sw.ElapsedMilliseconds);
    }

    public async Task ScanSiteAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, Uri root, CancellationToken ct = default)
    {
        // Probe /sitemap.xml with the plain HTTP fetcher (SSRF-guarded); missing/unreachable → finding.
        var sitemapUrl = new Uri(root, "/sitemap.xml").ToString();
        var fetcher = _fetchers.Resolve(WebsiteRenderMode.Http);
        var result = await fetcher.FetchAsync(sitemapUrl, ct);

        var ok = result.Error is null && result.StatusCode is >= 200 and < 400;
        if (!ok)
        {
            var finding = new RuleFinding("SEO_SITEMAP_MISSING", SeoCategory.Indexability, SeoSeverity.Warning,
                root.ToString(), $"GET /sitemap.xml → {(result.StatusCode?.ToString() ?? result.Error ?? "no response")}",
                "Publish a sitemap.xml and reference it in robots.txt so search engines can discover your pages.");
            await _findings.UpsertAsync(organizationId, websiteId, crawlJobId, finding.RuleCode, (int)finding.Category,
                (int)finding.Severity, finding.Url, finding.Evidence, finding.Description, _engine.Fingerprint(finding), ct);
        }
    }
}
