using SpocOrbit.Platform.Application.Models.Crawl;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// DG-ON-002: crawl configuration use-cases. Tenant-scoped; limits are validated against the server ceilings and the
/// organization's plan, and seed URLs / allowed domains against the website's domain policy.
/// </summary>
public interface ICrawlConfigurationService
{
    /// <summary>The effective configuration for the website (server defaults when none is saved), with the server maximums.</summary>
    Task<CrawlConfigurationDto> GetAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    /// <summary>
    /// Creates or updates the website's configuration. When <paramref name="configurationId"/> is supplied it must be the
    /// website's existing configuration, otherwise the call is a not-found.
    /// </summary>
    Task<CrawlConfigurationDto> SaveAsync(Guid organizationId, Guid websiteId, Guid? configurationId, Guid? actorUserId,
        SaveCrawlConfigurationInput input, CancellationToken ct = default);
}
