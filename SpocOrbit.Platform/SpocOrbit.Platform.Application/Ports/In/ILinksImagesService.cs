using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.LinksImages;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// DG-ON-007: Internal Link and Image analysis. Every call proves the website belongs to the organization and the audit (crawl job) belongs to that website
/// (otherwise 404). A run extracts links and images from the stored page facts, validates link targets and images in the background through the safe
/// fetcher, evaluates LINK-001..006 and IMG-001..004 and stores an immutable snapshot; reads and the export come from that snapshot and the persisted rows.
/// </summary>
public interface ILinksImagesService
{
    /// <summary>Queues an analysis of a completed audit. Idempotent while one is queued or running. 409 if the audit is not completed or has no
    /// extracted page facts.</summary>
    Task<LinksImagesRunResultDto> RunAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default);

    /// <summary>Worker entry point: claims and executes one queued run. Returns 1 when a run was handled, otherwise 0. Never throws for a run's failure.</summary>
    Task<int> ProcessPendingAsync(TimeSpan lease, CancellationToken ct = default);

    Task<LinksImagesSummaryDto> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default);

    Task<PagedResult<LinksImagesIssueDto>> ListIssuesAsync(Guid organizationId, Guid websiteId, Guid auditId, LinksImagesIssueFilter filter, int page, int pageSize,
        CancellationToken ct = default);

    Task<PagedResult<LinksImagesLinkDto>> ListInternalLinksAsync(Guid organizationId, Guid websiteId, Guid auditId, LinksImagesLinkFilter filter, int page,
        int pageSize, CancellationToken ct = default);

    Task<PagedResult<LinksImagesImageDto>> ListImagesAsync(Guid organizationId, Guid websiteId, Guid auditId, LinksImagesImageFilter filter, int page, int pageSize,
        CancellationToken ct = default);

    Task<LinksImagesIssueDetailDto> GetIssueAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid issueId, CancellationToken ct = default);

    /// <summary>GAP-18: sets the unified issue status (Open, InReview, Accepted, Ignored, Fixed) of the issue (rule) across its persisted findings through
    /// <see cref="IIssueStatusService"/>, or (GAP-10) the IgnoredThisRun overlay for this audit only. Resolved only follows a passed verification.</summary>
    Task<LinksImagesStatusUpdateDto> UpdateIssueStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid auditId, Guid issueId, string status,
        CancellationToken ct = default);

    /// <summary>Prepares a streamed CSV of issues, links or images (<paramref name="scope"/>) with the same filters as the lists.</summary>
    Task<LinksImagesExportDto> PrepareExportAsync(Guid organizationId, Guid websiteId, Guid auditId, string scope, LinksImagesIssueFilter issueFilter,
        LinksImagesLinkFilter linkFilter, LinksImagesImageFilter imageFilter, CancellationToken ct = default);
}
