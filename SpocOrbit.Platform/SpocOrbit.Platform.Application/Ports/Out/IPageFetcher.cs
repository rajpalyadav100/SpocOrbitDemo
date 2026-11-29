using SpocOrbit.Platform.Application.Models.Crawl;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// Fetches a single page safely: HTTPS-only, SSRF/private-IP protection (including on redirects),
/// per-request timeout and response-size cap. Never throws for transport/HTTP errors — returns a
/// <see cref="FetchedPage"/> carrying the error so the crawl job continues.
/// </summary>
public interface IPageFetcher
{
    Task<FetchedPage> FetchAsync(string url, CancellationToken ct = default);
}
