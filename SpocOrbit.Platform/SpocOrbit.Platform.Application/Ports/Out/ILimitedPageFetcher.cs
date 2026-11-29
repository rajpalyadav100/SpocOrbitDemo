using SpocOrbit.Platform.Application.Models.Crawl;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>DG-ON-002: per-request limits taken from the crawl job's run options. GAP-29: <paramref name="ImagePrefixBytes"/> &gt; 0 asks the fetcher to read at most
/// that many leading bytes of a 2xx <c>image/*</c> response (returned in <see cref="FetchedPage.BodyPrefix"/>) so image dimensions can be parsed; 0 keeps headers only.</summary>
public sealed record PageFetchLimits(long MaxBytes, bool FollowRedirects, int ImagePrefixBytes = 0);

/// <summary>
/// DG-ON-002: optional capability of a page fetcher that can honour a per-job response-size cap and redirect policy.
/// Fetchers that do not implement it (e.g. the JavaScript renderer) are used with their global limits.
/// A response larger than <see cref="PageFetchLimits.MaxBytes"/> is returned with <see cref="FetchedPage.Truncated"/> set.
/// </summary>
public interface ILimitedPageFetcher : IPageFetcher
{
    Task<FetchedPage> FetchAsync(string url, PageFetchLimits limits, CancellationToken ct = default);
}
