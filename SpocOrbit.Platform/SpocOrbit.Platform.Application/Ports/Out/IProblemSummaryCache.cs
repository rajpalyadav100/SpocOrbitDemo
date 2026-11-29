namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>Short-lived cache for problem summaries, keyed by organization + filter set (BE-PROB-001).
/// An application port so the Application layer needs no caching package; Infrastructure backs it with
/// <c>IMemoryCache</c>. Per-instance: with several API instances the TTL bounds staleness.</summary>
public interface IProblemSummaryCache
{
    /// <summary>Returns the cached value, or runs <paramref name="factory"/> and caches it.
    /// <paramref name="cacheHit"/> says which happened (for metrics).</summary>
    Task<(T Value, bool CacheHit)> GetOrCreateAsync<T>(Guid organizationId, string filterKey, TimeSpan ttl,
        Func<Task<T>> factory);

    /// <summary>Drops every cached summary of the organization (called after a crawl is classified).</summary>
    void EvictOrganization(Guid organizationId);
}
