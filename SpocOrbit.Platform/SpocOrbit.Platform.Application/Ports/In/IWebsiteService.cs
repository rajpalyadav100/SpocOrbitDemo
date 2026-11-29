using SpocOrbit.Platform.Application.Models.Websites;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// Website management use-cases (DG-WEB-001). All operations are tenant-scoped; creation enforces
/// the organization's <c>max_websites</c> plan entitlement server-side.
/// </summary>
public interface IWebsiteService
{
    Task<IReadOnlyList<WebsiteSummary>> ListAsync(Guid organizationId, bool includeArchived, CancellationToken ct = default);
    Task<WebsiteSummary> GetAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);
    Task<WebsiteSummary> CreateAsync(Guid organizationId, CreateWebsiteInput input, CancellationToken ct = default);
    Task<WebsiteSummary> UpdateAsync(Guid organizationId, Guid websiteId, UpdateWebsiteInput input, CancellationToken ct = default);
    Task ArchiveAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);
    Task DeleteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);
}
