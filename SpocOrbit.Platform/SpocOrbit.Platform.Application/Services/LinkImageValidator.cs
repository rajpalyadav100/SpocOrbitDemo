using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Links;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>Outcome of validating one link target. <see cref="ErrorCode"/> is a short safe code (never a host, address or response body).</summary>
public sealed record LinkCheckResult(int CheckStatus, int? HttpStatus, string? FinalUrl, int? Hops, bool? IsBroken, string? ErrorCode);

/// <summary>Outcome of validating one image URL. A validation failure (<see cref="ImageCheckStatuses.Failed"/>/<see cref="ImageCheckStatuses.Skipped"/>) is never a confirmed issue.
/// GAP-29: <paramref name="NaturalWidth"/>/<paramref name="NaturalHeight"/> come from the image header (null when unknown); <paramref name="HeaderBytesRead"/> is
/// the number of body bytes read for them, counted against the run's budget.</summary>
public sealed record ImageCheckResult(int Status, int? HttpStatus, string? ContentType, string? Format, long? Bytes, string? ErrorCode,
    int? NaturalWidth = null, int? NaturalHeight = null, int HeaderBytesRead = 0);

/// <summary>
/// DG-ON-007: validates link targets and image URLs over HTTP through the existing SSRF-guarded fetcher (<see cref="IPageFetcherResolver"/>), so every
/// request, and every redirect hop, is revalidated by the safe URL service with its timeout and size caps. Redirects are followed one hop at a time up to
/// <see cref="LinksImagesOptions.MaxRedirectHops"/>; non-HTML responses (images) are not downloaded: their headers are read and, for GAP-29, at most
/// <see cref="LinksImagesOptions.ImageHeaderMaxBytes"/> leading bytes in the same request to parse the natural dimensions. Requests are paced per
/// host and transient failures are retried a bounded number of times. Never throws for transport errors; a transient failure that persists is a
/// "Failed" validation, not a confirmed broken link.
/// </summary>
public sealed class LinkImageValidator
{
    private readonly IPageFetcherResolver _fetchers;
    private readonly LinksImagesOptions _options;
    private readonly HostRateLimiter _limiter;
    private readonly ILogger<LinkImageValidator> _logger;

    /// <summary>
    /// GAP-25: <paramref name="hostRateGate"/> paces requests through the shared per-host store (all processes together keep the rate) unless
    /// <see cref="CrawlerOptions.SharedHostRateLimit"/> is off; without a gate, pacing stays in-process.
    /// </summary>
    public LinkImageValidator(IPageFetcherResolver fetchers, LinksImagesOptions options, ILogger<LinkImageValidator> logger,
        IHostRateGate? hostRateGate = null, CrawlerOptions? crawler = null)
    {
        _fetchers = fetchers;
        _options = options;
        _logger = logger;
        var gate = (crawler?.SharedHostRateLimit ?? true) ? hostRateGate : null;
        _limiter = new HostRateLimiter(options.RequestsPerHostSecond, gate, logger, "Link/image validation");
    }

    public async Task<LinkCheckResult> CheckLinkAsync(string url, CancellationToken ct = default)
    {
        try
        {
            var limited = _fetchers.Resolve(WebsiteRenderMode.Http) is ILimitedPageFetcher;
            var current = url;
            var hops = 0;
            while (true)
            {
                var page = await FetchWithRetryAsync(current, followRedirects: !limited, ct);
                if (page.StatusCode is not { } status) return LinkFailure(page);

                // Manual hop: the fetcher reports the first redirect and does not contact its target, so each hop is validated separately.
                if (limited && status is >= 300 and < 400 && page.RedirectChain is { Count: > 0 } chain)
                {
                    hops++;
                    if (hops > _options.MaxRedirectHops) return new LinkCheckResult(LinkCheckStatuses.Checked, status, chain[0], hops, false, "REDIRECT_LIMIT");
                    current = chain[0];
                    continue;
                }

                if (!limited) hops = page.RedirectChain?.Count ?? 0;
                var final = hops == 0 ? null : limited ? current : page.FinalUrl;
                return status is 408 or 425 or 429
                    ? new LinkCheckResult(LinkCheckStatuses.Failed, status, final, hops, null, "RATE_LIMITED")
                    : new LinkCheckResult(LinkCheckStatuses.Checked, status, final, hops, status >= 400, null);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Link validation failed unexpectedly");
            return new LinkCheckResult(LinkCheckStatuses.Failed, null, null, null, null, "CHECK_ERROR");
        }
    }

    /// <summary>Validates an image, reading up to <see cref="LinksImagesOptions.ImageHeaderMaxBytes"/> leading bytes for its natural dimensions.</summary>
    public Task<ImageCheckResult> CheckImageAsync(string url, CancellationToken ct = default) => CheckImageAsync(url, _options.ImageHeaderMaxBytes, ct);

    /// <summary>GAP-29: validates an image, reading at most <paramref name="headerBytes"/> leading bytes (clamped to 64 KB; 0 = headers only) for its natural dimensions.</summary>
    public async Task<ImageCheckResult> CheckImageAsync(string url, int headerBytes, CancellationToken ct = default)
    {
        try
        {
            var page = await FetchWithRetryAsync(url, followRedirects: true, ct, Math.Clamp(headerBytes, 0, 65_536));
            if (page.StatusCode is not { } status)
            {
                return page.ErrorKind is FetchErrorKind.Blocked or FetchErrorKind.Invalid
                    ? new ImageCheckResult(ImageCheckStatuses.Skipped, null, null, null, null, page.ErrorKind == FetchErrorKind.Blocked ? "BLOCKED" : "INVALID_URL")
                    : new ImageCheckResult(ImageCheckStatuses.Failed, null, null, null, null, ErrorCodeFor(page.ErrorKind));
            }

            if (status is >= 200 and < 300)
            {
                var contentType = page.ContentType;
                if (contentType is null || !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                {
                    return new ImageCheckResult(ImageCheckStatuses.Skipped, status, contentType, null, null, "UNSUPPORTED_CONTENT_TYPE");
                }
                var prefix = page.BodyPrefix;
                return prefix is { Length: > 0 } && ImageDimensionReader.TryRead(prefix, out var width, out var height)
                    ? new ImageCheckResult(ImageCheckStatuses.Available, status, contentType, Format(contentType), page.ResponseBytes, null, width, height, prefix.Length)
                    : new ImageCheckResult(ImageCheckStatuses.Available, status, contentType, Format(contentType), page.ResponseBytes, null,
                        HeaderBytesRead: prefix?.Length ?? 0);
            }

            return status is >= 400 and not (408 or 425 or 429)
                ? new ImageCheckResult(ImageCheckStatuses.Broken, status, page.ContentType, null, null, null)
                : new ImageCheckResult(ImageCheckStatuses.Failed, status, page.ContentType, null, null, status is 408 or 425 or 429 ? "RATE_LIMITED" : "UNEXPECTED_RESPONSE");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Image validation failed unexpectedly");
            return new ImageCheckResult(ImageCheckStatuses.Failed, null, null, null, null, "CHECK_ERROR");
        }
    }

    /// <summary>"image/jpeg" gives "jpeg", "image/svg+xml" gives "svg".</summary>
    internal static string? Format(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType)) return null;
        var type = contentType.Split(';')[0].Trim();
        var slash = type.IndexOf('/');
        var sub = slash >= 0 ? type[(slash + 1)..] : type;
        var plus = sub.IndexOf('+');
        return (plus >= 0 ? sub[..plus] : sub).ToLowerInvariant();
    }

    private static LinkCheckResult LinkFailure(FetchedPage page) => page.ErrorKind switch
    {
        FetchErrorKind.Blocked => new LinkCheckResult(LinkCheckStatuses.Skipped, null, null, null, null, "BLOCKED"),
        FetchErrorKind.Invalid => new LinkCheckResult(LinkCheckStatuses.Skipped, null, null, null, null, "INVALID_URL"),
        var kind => new LinkCheckResult(LinkCheckStatuses.Failed, null, null, null, null, ErrorCodeFor(kind))
    };

    private static string ErrorCodeFor(FetchErrorKind kind) => kind switch
    {
        FetchErrorKind.Timeout => "TIMEOUT",
        FetchErrorKind.Network => "NETWORK",
        FetchErrorKind.TooManyRedirects => "TOO_MANY_REDIRECTS",
        _ => "FETCH_FAILED"
    };

    private static bool IsTransient(FetchedPage p) =>
        p.ErrorKind is FetchErrorKind.Timeout or FetchErrorKind.Network || p.StatusCode is 408 or 425 or 429 or 500 or 502 or 503 or 504;

    private async Task<FetchedPage> FetchWithRetryAsync(string url, bool followRedirects, CancellationToken ct, int imagePrefixBytes = 0)
    {
        var page = await FetchOnceAsync(url, followRedirects, imagePrefixBytes, ct);
        for (var attempt = 1; attempt <= _options.MaxRetries && IsTransient(page); attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(Math.Max(0, _options.RetryBackoffMilliseconds) * Math.Pow(2, attempt - 1)), ct);
            page = await FetchOnceAsync(url, followRedirects, imagePrefixBytes, ct);
        }
        return page;
    }

    private async Task<FetchedPage> FetchOnceAsync(string url, bool followRedirects, int imagePrefixBytes, CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return new FetchedPage(url, null, null, "Unsupported or invalid URL.", ErrorKind: FetchErrorKind.Invalid);
        }

        await _limiter.WaitAsync(uri.Host, ct); // per-host pacing
        var fetcher = _fetchers.Resolve(WebsiteRenderMode.Http);
        return fetcher is ILimitedPageFetcher limited
            ? await limited.FetchAsync(url, new PageFetchLimits(_options.ProbeMaxBytes, followRedirects, imagePrefixBytes), ct)
            : await fetcher.FetchAsync(url, ct);
    }
}
