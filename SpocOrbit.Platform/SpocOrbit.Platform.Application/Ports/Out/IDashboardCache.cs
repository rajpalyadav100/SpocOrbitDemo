namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>Short-lived cache for dashboard aggregates (BE-DASH-001). The key is built by the service and always starts with the
/// organization id, so one tenant can never read another's entry. Per-instance: the TTL bounds staleness across instances.</summary>
public interface IDashboardCache
{
    /// <summary>Returns the cached value, or runs <paramref name="factory"/> and caches it.</summary>
    Task<(T Value, bool CacheHit)> GetOrCreateAsync<T>(Guid organizationId, string key, TimeSpan ttl, Func<Task<T>> factory);

    /// <summary>Drops every cached dashboard aggregate of the organization.</summary>
    void EvictOrganization(Guid organizationId);
}
