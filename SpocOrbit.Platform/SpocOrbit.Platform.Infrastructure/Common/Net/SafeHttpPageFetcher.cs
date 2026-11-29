using System.Net;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.Out;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Infrastructure.Common.Net;

/// <summary>
/// Safe single-page HTTP fetcher (DG-CRAWL-003): HTTPS/HTTP only, SSRF-guarded on every hop
/// (including redirects), per-request timeout and response-size cap. Never throws for transport or
/// HTTP errors — returns a <see cref="FetchedPage"/> so the crawl job continues.
/// DG-ON-002: also fetches small text resources (robots.txt, sitemaps), honours a per-job size cap and redirect policy,
/// records the redirect chain, response size and content type, and classifies failures (timeout, network, blocked).
/// GAP-29: when asked (<see cref="PageFetchLimits.ImagePrefixBytes"/>), reads only the leading bytes of a 2xx raster image response (hard cap 64 KB) so its
/// dimensions can be parsed; the rest of the body is never downloaded.
/// Register with a primary handler that has AllowAutoRedirect = false and <see cref="SsrfGuard.ConnectGuardedAsync"/> as ConnectCallback.
/// </summary>
public sealed class SafeHttpPageFetcher : ILimitedPageFetcher, ITextResourceFetcher
{
    /// <summary>GAP-29: upper bound of image bytes read per request, whatever the caller asks for.</summary>
    private const int MaxImagePrefixBytes = 64 * 1024;

    private readonly HttpClient _http;
    private readonly CrawlerOptions _options;
    private readonly ILogger<SafeHttpPageFetcher> _logger;

    public SafeHttpPageFetcher(HttpClient http, CrawlerOptions options, ILogger<SafeHttpPageFetcher> logger)
    {
        _http = http;
        _options = options;
        _logger = logger;
    }

    public Task<FetchedPage> FetchAsync(string url, CancellationToken ct = default) =>
        FetchAsync(url, new PageFetchLimits(_options.MaxResponseBytes, FollowRedirects: true), ct);

    public Task<FetchedPage> FetchAsync(string url, PageFetchLimits limits, CancellationToken ct = default) =>
        FetchGuardedAsync(url, limits, anyText: false, ct);

    public async Task<FetchedText> FetchTextAsync(string url, int maxBytes, CancellationToken ct = default)
    {
        var page = await FetchGuardedAsync(url, new PageFetchLimits(maxBytes, FollowRedirects: true), anyText: true, ct);
        if (page.Truncated)
        {
            return new FetchedText(page.FinalUrl, page.StatusCode, null, "Resource is too large.", ContentType: page.ContentType);
        }
        // BE-ON-008: content type and size are exposed (additive) so sitemap validation can check them.
        return new FetchedText(page.FinalUrl, page.StatusCode, page.Html, page.Error, page.ErrorKind, page.ContentType, page.ResponseBytes);
    }

    private async Task<FetchedPage> FetchGuardedAsync(string url, PageFetchLimits limits, bool anyText, CancellationToken ct)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, _options.PageTimeoutSeconds)));
            return await FetchWithRedirectsAsync(url, limits, anyText, cts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new FetchedPage(url, null, null, "Timed out.", ErrorKind: FetchErrorKind.Timeout);
        }
        catch (OperationCanceledException)
        {
            throw; // caller (worker) is shutting down or the job was cancelled
        }
        catch (Exception ex) when (SsrfGuard.IsBlocked(ex))
        {
            // Generic message only: never reveal which address or host matched.
            return new FetchedPage(url, null, null, "Blocked by network security policy.", ErrorKind: FetchErrorKind.Blocked);
        }
        catch (Exception ex)
        {
            // Details (which may contain hosts or addresses) stay in the debug log, not in the persisted error.
            _logger.LogDebug(ex, "Fetch failed for a crawl URL");
            return new FetchedPage(url, null, null, "Network error.", ErrorKind: FetchErrorKind.Network);
        }
    }

    private async Task<FetchedPage> FetchWithRedirectsAsync(string url, PageFetchLimits limits, bool anyText, CancellationToken ct)
    {
        var current = url;
        var chain = new List<string>();
        for (var hop = 0; hop <= _options.MaxRedirects; hop++)
        {
            if (!Uri.TryCreate(current, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                return new FetchedPage(url, null, null, "Unsupported or invalid URL.", ErrorKind: FetchErrorKind.Invalid);
            }

            // SSRF guard on every hop (defeats redirect-to-internal attacks); the connect callback re-validates the IP actually used.
            await SsrfGuard.EnsurePublicHostAsync(uri.Host, ct);

            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            var status = (int)response.StatusCode;

            // Manual redirect handling with validation.
            if (status is >= 300 and < 400 && response.Headers.Location is not null)
            {
                var next = response.Headers.Location.IsAbsoluteUri
                    ? response.Headers.Location
                    : new Uri(uri, response.Headers.Location);

                if (!limits.FollowRedirects)
                {
                    // Redirects disabled for this job: record the redirect itself and do not contact the target.
                    chain.Add(next.ToString());
                    return new FetchedPage(uri.ToString(), status, null, null, CacheHeaders(response),
                        response.Content.Headers.ContentType?.MediaType, chain, null);
                }

                chain.Add(next.ToString());
                current = next.ToString();
                continue;
            }

            // Only parse HTML; other content types are recorded with status but no body.
            var mediaType = response.Content.Headers.ContentType?.MediaType;
            string? html = null;
            long? bytes = response.Content.Headers.ContentLength;
            var truncated = false;
            byte[]? prefix = null;
            if (status is >= 200 and < 300 &&
                (anyText || (mediaType is not null && mediaType.Contains("html", StringComparison.OrdinalIgnoreCase))))
            {
                var cap = Math.Max(4096, limits.MaxBytes);
                if (bytes is { } declared && declared > cap)
                {
                    truncated = true; // declared size already exceeds the limit: do not download the body
                }
                else
                {
                    (html, var read, truncated) = await ReadCappedAsync(response, cap, ct);
                    bytes = read;
                    if (truncated)
                    {
                        html = null;
                    }
                }
            }
            else if (limits.ImagePrefixBytes > 0 && status is >= 200 and < 300 && mediaType is not null &&
                     mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) && !mediaType.Contains("svg", StringComparison.OrdinalIgnoreCase))
            {
                // GAP-29: leading bytes only (dimensions live in the header); ResponseBytes stays the declared Content-Length.
                prefix = await ReadPrefixAsync(response, Math.Min(limits.ImagePrefixBytes, MaxImagePrefixBytes), ct);
            }

            return new FetchedPage(uri.ToString(), status, html, null, CacheHeaders(response), mediaType,
                chain.Count > 0 ? chain : null, bytes, FetchErrorKind.None, truncated, prefix);
        }

        return new FetchedPage(url, null, null, "Too many redirects.", RedirectChain: chain, ErrorKind: FetchErrorKind.TooManyRedirects);
    }

    /// <summary>BE-FIX-002: only the headers that hint a CDN served a stored copy; nothing else is kept. DG-ON-003 adds
    /// X-Robots-Tag (an indexing directive, not sensitive) for page facts.</summary>
    private static IReadOnlyDictionary<string, string>? CacheHeaders(HttpResponseMessage response)
    {
        Dictionary<string, string>? found = null;
        foreach (var name in new[] { "Age", "cf-cache-status", "x-cache", "X-Robots-Tag" })
        {
            if (response.Headers.TryGetValues(name, out var values))
                (found ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase))[name] = string.Join(",", values);
        }

        return found;
    }

    /// <summary>GAP-29: reads at most <paramref name="max"/> leading bytes and stops; disposing the response abandons the rest of the body.</summary>
    private static async Task<byte[]> ReadPrefixAsync(HttpResponseMessage response, int max, CancellationToken ct)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[max];
        var total = 0;
        int read;
        while (total < max && (read = await stream.ReadAsync(buffer.AsMemory(total, max - total), ct)) > 0)
        {
            total += read;
        }

        return total == max ? buffer : buffer[..total];
    }

    /// <summary>Reads at most <paramref name="cap"/> bytes; reports truncation when the body is larger (one extra byte is probed).</summary>
    private static async Task<(string Text, int Bytes, bool Truncated)> ReadCappedAsync(HttpResponseMessage response, long cap, CancellationToken ct)
    {
        var limit = (int)Math.Min(cap, int.MaxValue - 1);
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[limit + 1];
        var total = 0;
        int read;
        while (total < buffer.Length && (read = await stream.ReadAsync(buffer.AsMemory(total, buffer.Length - total), ct)) > 0)
        {
            total += read;
        }

        var truncated = total > limit;
        var kept = truncated ? limit : total;
        return (System.Text.Encoding.UTF8.GetString(buffer, 0, kept), kept, truncated);
    }
}
