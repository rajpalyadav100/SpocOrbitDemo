using SpocOrbit.Platform.Application.Models.Crawl;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// DG-ON-002: fetches a small text resource (robots.txt, sitemap XML) through the same SSRF-guarded, size- and
/// time-capped path as page fetching (every redirect hop validated). Never throws for transport or HTTP errors.
/// </summary>
public interface ITextResourceFetcher
{
    Task<FetchedText> FetchTextAsync(string url, int maxBytes, CancellationToken ct = default);
}
