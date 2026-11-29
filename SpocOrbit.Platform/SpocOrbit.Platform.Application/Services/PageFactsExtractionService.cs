using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Extraction;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-003: runs <see cref="HtmlFactsExtractor"/> and persists the normalized facts (never raw HTML). Failure isolation is the
/// contract: one page's fetch or parser failure is recorded on that page and never stops the crawl or the remaining pages.
/// </summary>
public sealed class PageFactsExtractionService : IPageFactsExtractionService
{
    private readonly IPageFactsRepository _facts;
    private readonly IWebsiteRepository _websites;
    private readonly IPageFetcherResolver _fetchers;
    private readonly CrawlerOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<PageFactsExtractionService> _logger;

    public PageFactsExtractionService(IPageFactsRepository facts, IWebsiteRepository websites, IPageFetcherResolver fetchers,
        CrawlerOptions options, IClock clock, ILogger<PageFactsExtractionService> logger)
    {
        _facts = facts;
        _websites = websites;
        _fetchers = fetchers;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    public async Task RecordAsync(Guid crawlPageId, FetchedPage fetched, CancellationToken ct = default)
    {
        try
        {
            var url = fetched.FinalUrl;
            var facts = HtmlFactsExtractor.Extract(fetched.Html, url, fetched.ContentType, fetched.Headers);
            await _facts.UpsertAsync(crawlPageId, facts, _clock.UtcNow, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Best-effort and additive to the crawl: the page stays without facts (can be queued later via the start API).
            _logger.LogWarning(ex, "Page-facts extraction failed for crawl page {CrawlPageId}", crawlPageId);
        }
    }

    public async Task<int> ProcessPendingAsync(int batchSize, TimeSpan lease, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var items = await _facts.ClaimPendingAsync(Math.Max(1, batchSize), now, now - lease, ct);
        foreach (var item in items)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await ProcessItemAsync(item.OrganizationId, item.WebsiteId, item.CrawlPageId, item.Url, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw; // left Pending; the lease expires and the page is re-claimed (recovery)
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Page-facts extraction failed for crawl page {CrawlPageId}", item.CrawlPageId);
                await TryMarkFailedAsync(item.CrawlPageId, "EXTRACTION_ERROR", "Extraction failed.", ct);
            }
        }

        if (items.Count > 0)
        {
            _logger.LogInformation("Page-facts extraction processed {Count} page(s)", items.Count);
        }
        return items.Count;
    }

    private async Task ProcessItemAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, string url, CancellationToken ct)
    {
        var website = await _websites.GetAsync(organizationId, websiteId, ct);
        if (website is null)
        {
            await TryMarkFailedAsync(crawlPageId, "WEBSITE_NOT_FOUND", "Website no longer exists.", ct);
            return;
        }

        // Every outbound fetch goes through the SSRF-guarded fetchers with size/time caps (Golden Rule 7).
        var fetcher = _fetchers.Resolve((WebsiteRenderMode)website.RenderMode);
        var fetched = fetcher is ILimitedPageFetcher limited
            ? await limited.FetchAsync(url, new PageFetchLimits(_options.ServerMaxPageSizeBytes, true), ct)
            : await fetcher.FetchAsync(url, ct);

        if (fetched.Error is not null || fetched.StatusCode is not (>= 200 and < 400))
        {
            await TryMarkFailedAsync(crawlPageId, "FETCH_FAILED", "The page could not be fetched.", ct);
            return;
        }

        await _facts.UpsertAsync(crawlPageId,
            HtmlFactsExtractor.Extract(fetched.Html, fetched.FinalUrl, fetched.ContentType, fetched.Headers), _clock.UtcNow, ct);
    }

    private async Task TryMarkFailedAsync(Guid crawlPageId, string code, string message, CancellationToken ct)
    {
        try
        {
            await _facts.UpsertAsync(crawlPageId,
                new Extraction.ExtractedPageFacts(ExtractionStatus.Failed, HtmlFactsExtractor.Version, ErrorCode: code, ErrorMessage: message),
                _clock.UtcNow, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not record failed extraction for crawl page {CrawlPageId}", crawlPageId);
        }
    }
}
