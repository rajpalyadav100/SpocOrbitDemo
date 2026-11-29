using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// BE-ON-015: CMS connection management (create, update metadata, test, enable/disable, disconnect, read). Tenant isolation: every method takes the
/// organization from the caller's token and a foreign connection or website is reported as NotFound. Credentials are referenced, never stored or returned.
/// </summary>
public interface ICmsConnectionService
{
    Task<IReadOnlyList<CmsProviderDto>> ListProvidersAsync(Guid organizationId, CancellationToken ct = default);

    Task<IReadOnlyList<CmsConnectionDto>> ListAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    Task<CmsConnectionDto> GetAsync(Guid organizationId, Guid websiteId, Guid connectionId, CancellationToken ct = default);

    Task<CmsConnectionDto> CreateAsync(Guid organizationId, Guid userId, CreateCmsConnectionInput input, CancellationToken ct = default);

    Task<CmsConnectionDto> UpdateAsync(Guid organizationId, Guid userId, Guid websiteId, UpdateCmsConnectionInput input, CancellationToken ct = default);

    /// <summary>Checks the CMS API, credentials, site identity and permissions through the provider adapter, then stores the result and timestamp.</summary>
    Task<CmsConnectionDto> TestAsync(Guid organizationId, Guid userId, Guid websiteId, Guid connectionId, CancellationToken ct = default);

    Task<CmsConnectionDto> SetEnabledAsync(Guid organizationId, Guid userId, Guid websiteId, Guid connectionId, bool enabled, CancellationToken ct = default);

    Task DisconnectAsync(Guid organizationId, Guid userId, Guid websiteId, Guid connectionId, CancellationToken ct = default);
}
