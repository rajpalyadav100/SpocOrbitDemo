using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;
using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Infrastructure.Common.Caching;

/// <summary><see cref="IDashboardCache"/> on <see cref="IMemoryCache"/> (BE-DASH-001). The organization id and a per-organization version
/// are the first parts of every key, so an entry can never be read for another tenant; eviction bumps the version and old entries expire
/// by TTL. Per API instance: with several instances the TTL bounds staleness.</summary>
public sealed class DashboardCache : IDashboardCache
{
    private readonly IMemoryCache _cache;
    private readonly ConcurrentDictionary<Guid, int> _versions = new();

    public DashboardCache(IMemoryCache cache) => _cache = cache;

    public async Task<(T Value, bool CacheHit)> GetOrCreateAsync<T>(Guid organizationId, string key, TimeSpan ttl, Func<Task<T>> factory)
    {
        var cacheKey = $"dashboard:{organizationId:N}:{_versions.GetValueOrDefault(organizationId)}:{key}";
        if (_cache.TryGetValue(cacheKey, out T? cached) && cached is not null)
        {
            return (cached, true);
        }

        var value = await factory().ConfigureAwait(false);
        _cache.Set(cacheKey, value, ttl);
        return (value, false);
    }

    public void EvictOrganization(Guid organizationId) =>
        _versions.AddOrUpdate(organizationId, 1, (_, version) => version + 1);
}
