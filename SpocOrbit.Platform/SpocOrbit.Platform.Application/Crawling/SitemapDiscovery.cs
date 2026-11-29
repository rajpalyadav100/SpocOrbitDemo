using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Application.Crawling;

/// <summary>DG-ON-002: URLs found in sitemaps plus a safe (no URL, no address) list of problems for logging.</summary>
public sealed record SitemapDiscoveryResult(IReadOnlyList<string> Urls, IReadOnlyList<string> Problems);

/// <summary>
/// Discovers URLs from the sitemaps declared in robots.txt and the standard /sitemap.xml location, following sitemap index files.
/// Every fetch goes through <see cref="ITextResourceFetcher"/> (SSRF-guarded); invalid or inaccessible sitemaps are reported as
/// problems and never fail the crawl. Bounded by file count, per-file bytes, entry count and the caller's URL budget.
/// </summary>
public sealed class SitemapDiscovery
{
    private readonly ITextResourceFetcher _fetcher;
    private readonly CrawlerOptions _options;

    public SitemapDiscovery(ITextResourceFetcher fetcher, CrawlerOptions options)
    {
        _fetcher = fetcher;
        _options = options;
    }

    /// <param name="inScope">Decides whether a sitemap file URL or entry may be used (site / allowed-domain policy).</param>
    /// <param name="maxUrls">Stop collecting once this many URLs were found.</param>
    public async Task<SitemapDiscoveryResult> DiscoverAsync(
        Uri root, IReadOnlyList<string> robotsSitemaps, Func<Uri, bool> inScope, int maxUrls, CancellationToken ct)
    {
        var urls = new List<string>();
        var seenUrls = new HashSet<string>(StringComparer.Ordinal);
        var problems = new List<string>();
        var queue = new Queue<string>();
        var seenFiles = new HashSet<string>(StringComparer.Ordinal);

        void EnqueueFile(string? raw)
        {
            var normalized = UrlNormalizer.NormalizeForCrawl(raw, root);
            if (normalized is not null && Uri.TryCreate(normalized, UriKind.Absolute, out var uri) && inScope(uri) && seenFiles.Add(normalized))
            {
                queue.Enqueue(normalized);
            }
        }

        foreach (var s in robotsSitemaps)
        {
            EnqueueFile(s);
        }
        EnqueueFile(new Uri(root, "/sitemap.xml").ToString());

        var fetched = 0;
        while (queue.Count > 0 && fetched < _options.MaxSitemapFiles && urls.Count < maxUrls)
        {
            ct.ThrowIfCancellationRequested();
            var file = queue.Dequeue();
            fetched++;

            if (file.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
            {
                problems.Add("A compressed sitemap was skipped (not supported).");
                continue;
            }

            var text = await _fetcher.FetchTextAsync(file, _options.MaxSitemapBytes, ct);
            if (text.Text is null || text.StatusCode is not (>= 200 and < 300))
            {
                // A missing /sitemap.xml is normal; only report it when it was explicitly declared elsewhere.
                if (robotsSitemaps.Count > 0 || fetched > 1)
                {
                    problems.Add("A sitemap could not be retrieved.");
                }
                continue;
            }

            var parsed = SitemapParser.Parse(text.Text);
            if (parsed.Error is not null)
            {
                problems.Add(parsed.Error);
                continue;
            }

            foreach (var loc in parsed.Locations)
            {
                if (parsed.IsIndex)
                {
                    EnqueueFile(loc);
                    continue;
                }

                if (urls.Count >= maxUrls)
                {
                    break;
                }
                var normalized = UrlNormalizer.NormalizeForCrawl(loc);
                if (normalized is not null && Uri.TryCreate(normalized, UriKind.Absolute, out var uri) && inScope(uri) && seenUrls.Add(normalized))
                {
                    urls.Add(normalized);
                }
            }
        }

        return new SitemapDiscoveryResult(urls, problems);
    }
}
