using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.Common.Net;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Infrastructure.Common.Rendering;

/// <summary>
/// JavaScript page fetcher (DG-CRAWL-004): renders the page in a headless browser and returns the
/// rendered DOM. Applies the same safety envelope as the HTTP fetcher — HTTPS/HTTP only, SSRF guard,
/// per-request timeout, response-size cap — and NEVER throws for render/browser failures (returns a
/// <see cref="FetchedPage"/> with the error), so a browser crash can't crash the crawl job.
/// </summary>
public sealed class PlaywrightPageFetcher : IPageFetcher
{
    private readonly IBrowserPageRenderer _renderer;
    private readonly CrawlerOptions _options;
    private readonly ILogger<PlaywrightPageFetcher> _logger;

    public PlaywrightPageFetcher(IBrowserPageRenderer renderer, CrawlerOptions options, ILogger<PlaywrightPageFetcher> logger)
    {
        _renderer = renderer;
        _options = options;
        _logger = logger;
    }

    public async Task<FetchedPage> FetchAsync(string url, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return new FetchedPage(url, null, null, "Unsupported or invalid URL.");
        }

        try
        {
            await SsrfGuard.EnsurePublicHostAsync(uri.Host, ct);

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, _options.RenderTimeoutSeconds)));

            var result = await _renderer.RenderAsync(uri.ToString(), cts.Token);

            // GAP-11: the page's real final URL (after redirects), so redirected rendered pages are deduplicated like HTTP ones.
            // Only an absolute http(s) URL is used; a final host other than the requested one passes the SSRF guard again
            // (defence in depth on top of the browser context's route guard). Anything else keeps the requested URL.
            var finalUrl = uri.ToString();
            if (Uri.TryCreate(result.FinalUrl, UriKind.Absolute, out var final) &&
                (final.Scheme == Uri.UriSchemeHttps || final.Scheme == Uri.UriSchemeHttp))
            {
                if (!string.Equals(final.Host, uri.Host, StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        await SsrfGuard.EnsurePublicHostAsync(final.Host, ct);
                    }
                    catch (SsrfBlockedException)
                    {
                        return new FetchedPage(uri.ToString(), null, null, "Redirected to a blocked host.", ErrorKind: FetchErrorKind.Blocked);
                    }
                }
                finalUrl = final.ToString();
            }

            var html = result.Html;
            var cap = Math.Max(4096, _options.MaxResponseBytes);
            if (html.Length > cap)
            {
                html = html[..cap];
            }
            return new FetchedPage(finalUrl, result.StatusCode ?? 200, html, null,
                RedirectChain: result.RedirectChain is { Count: > 0 } ? result.RedirectChain : null);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new FetchedPage(url, null, null, "Render timed out.");
        }
        catch (OperationCanceledException)
        {
            throw; // host shutting down
        }
        catch (Exception ex)
        {
            // Browser crash / navigation error: record and continue. The renderer self-heals.
            _logger.LogWarning(ex, "Render failed for {Url}", url);
            return new FetchedPage(url, null, null, Truncate(ex.Message));
        }
    }

    private static string Truncate(string s) => s.Length <= 500 ? s : s[..500];
}
