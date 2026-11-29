using SpocOrbit.Platform.Application.Models.Crawl;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// DG-ON-003: write side of page-facts extraction. Neither method ever throws to its host: a failure is recorded on the page
/// (Failed + safe error) and never stops the crawl or the other pages.
/// </summary>
public interface IPageFactsExtractionService
{
    /// <summary>Inline path: extracts from the response the crawler already holds (raw HTML is not retained) and persists the facts.</summary>
    Task RecordAsync(Guid crawlPageId, FetchedPage fetched, CancellationToken ct = default);

    /// <summary>Worker path: claims up to <paramref name="batchSize"/> Pending pages, re-fetches each through the SSRF-guarded fetcher,
    /// extracts and persists. Returns the number of pages processed (0 = idle).</summary>
    Task<int> ProcessPendingAsync(int batchSize, TimeSpan lease, CancellationToken ct = default);
}
