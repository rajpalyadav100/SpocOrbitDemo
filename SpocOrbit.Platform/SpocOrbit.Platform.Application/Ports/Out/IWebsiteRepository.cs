using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Domain.Entities.Websites;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>Tenant-owned website persistence. Every method is scoped by organization id.</summary>
public interface IWebsiteRepository
{
    Task AddAsync(Website website, CancellationToken ct = default);

    /// <summary>Websites for an organization (excludes archived unless <paramref name="includeArchived"/>).</summary>
    Task<IReadOnlyList<WebsiteRow>> ListAsync(Guid organizationId, bool includeArchived, CancellationToken ct = default);

    /// <summary>A single website scoped to its organization (null if not found in that org).</summary>
    Task<WebsiteRow?> GetAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    /// <summary>True when the org already has a website with this URL (case-insensitive).</summary>
    Task<bool> UrlExistsAsync(Guid organizationId, string url, Guid? excludeWebsiteId, CancellationToken ct = default);

    Task UpdateAsync(Guid organizationId, Guid websiteId, string name, string url, int status, int verificationStatus, CancellationToken ct = default);

    /// <summary>Updates only the verification status (used by ownership verification).</summary>
    Task UpdateVerificationStatusAsync(Guid organizationId, Guid websiteId, int verificationStatus, CancellationToken ct = default);

    /// <summary>Updates only the render mode (HTTP vs JavaScript).</summary>
    Task UpdateRenderModeAsync(Guid organizationId, Guid websiteId, int renderMode, CancellationToken ct = default);

    /// <summary>Count of non-archived websites (used for entitlement checks).</summary>
    Task<int> CountActiveAsync(Guid organizationId, CancellationToken ct = default);

    /// <summary>Hard delete, scoped to the organization.</summary>
    Task DeleteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);
}
