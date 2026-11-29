using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.PageFacts;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>DG-ON-003: tenant-scoped page-facts use cases. <c>auditId</c> is the crawl job id; a website/job outside the tenant is a 404.</summary>
public interface IPageFactsService
{
    /// <summary>Queues extraction for the eligible pages of a completed audit. Conflict while one is already queued.</summary>
    Task<StartExtractionResponse> StartExtractionAsync(Guid organizationId, Guid websiteId, Guid auditId, bool retryFailedOnly,
        CancellationToken ct = default);

    Task<ExtractionSummaryDto> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default);

    Task<PageFactsOverviewDto> GetOverviewAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default);

    Task<PagedResult<PageFactListItemDto>> ListAsync(Guid organizationId, Guid websiteId, Guid auditId, string? search, string? status,
        string? type, string? issues, string? sortBy, bool descending, int page, int pageSize, CancellationToken ct = default);

    Task<PageFactDetailDto> GetAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid crawlPageId, CancellationToken ct = default);

    Task<PagedResult<PageFactElementDto>> ListElementsAsync(Guid organizationId, Guid websiteId, Guid auditId, string type, string? search,
        int page, int pageSize, CancellationToken ct = default);
}
