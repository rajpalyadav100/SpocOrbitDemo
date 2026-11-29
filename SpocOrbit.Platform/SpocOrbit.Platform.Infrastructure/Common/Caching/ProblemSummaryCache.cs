using System.Collections.Concurrent;
using SpocOrbit.Platform.Application.Ports.Out;
using Microsoft.Extensions.Caching.Memory;

namespace SpocOrbit.Platform.Infrastructure.Common.Caching;

/// <summary><see cref="IProblemSummaryCache"/> on <see cref="IMemoryCache"/> (BE-PROB-001). Eviction bumps a
/// per-organization version that is part of every key, so old entries simply stop being read and expire by TTL.
/// Per API instance: with several instances the TTL bounds how stale a summary can be.</summary>
public sealed class ProblemSummaryCache : IProblemSummaryCache
{
    private readonly IMemoryCache _cache;
    private readonly ConcurrentDictionary<Guid, int> _versions = new();

    public ProblemSummaryCache(IMemoryCache cache) => _cache = cache;

    public async Task<(T Value, bool CacheHit)> GetOrCreateAsync<T>(Guid organizationId, string filterKey, TimeSpan ttl,
        Func<Task<T>> factory)
    {
        var key = $"problems:{organizationId}:{_versions.GetValueOrDefault(organizationId)}:{filterKey}";
        if (_cache.TryGetValue(key, out T? cached) && cached is not null)
        {
            return (cached, true);
        }

        var value = await factory().ConfigureAwait(false);
        _cache.Set(key, value, ttl);
        return (value, false);
    }

    public void EvictOrganization(Guid organizationId) =>
        _versions.AddOrUpdate(organizationId, 1, (_, version) => version + 1);
}
