using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Tests.TestSupport;

/// <summary>Real caching behaviour (keyed per organization + filter set, evictable per organization) without
/// IMemoryCache, so tests can observe a hit and an eviction.</summary>
internal sealed class FakeSummaryCache : IProblemSummaryCache
{
    private readonly Dictionary<(Guid Org, string Key), object> _entries = new();

    public int Evictions { get; private set; }

    public async Task<(T Value, bool CacheHit)> GetOrCreateAsync<T>(Guid organizationId, string filterKey, TimeSpan ttl,
        Func<Task<T>> factory)
    {
        if (_entries.TryGetValue((organizationId, filterKey), out var cached)) return ((T)cached, true);

        var value = await factory();
        _entries[(organizationId, filterKey)] = value!;
        return (value, false);
    }

    public void EvictOrganization(Guid organizationId)
    {
        Evictions++;
        foreach (var key in _entries.Keys.Where(k => k.Org == organizationId).ToList()) _entries.Remove(key);
    }
}
