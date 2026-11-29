using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Content;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// DG-ON-006: Content Quality and Page Relevance analysis. Every call proves the website belongs to the organization and the audit (crawl job) belongs to
/// that website (otherwise 404). Analysis reads only stored page facts (never re-crawls); reads come from the audit's immutable snapshot.
/// </summary>
public interface IContentAnalysisService
{
    /// <summary>Queues an analysis of a completed audit's stored facts. Idempotent while one is queued or running. 409 if the audit is not
    /// completed or has no page facts with main content.</summary>
    Task<ContentRunResultDto> RunAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default);

    /// <summary>Worker entry point: claims and executes one queued run. Returns 1 when a run was handled, otherwise 0. Never throws for a run's failure.</summary>
    Task<int> ProcessPendingAsync(TimeSpan lease, CancellationToken ct = default);

    Task<ContentSummaryDto> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default);

    Task<PagedResult<ContentPageDto>> ListPagesAsync(Guid organizationId, Guid websiteId, Guid auditId, ContentPageFilter filter, int page, int pageSize,
        CancellationToken ct = default);

    Task<PagedResult<ContentSimilarityDto>> ListSimilarityAsync(Guid organizationId, Guid websiteId, Guid auditId, ContentSimilarityFilter filter, int page,
        int pageSize, CancellationToken ct = default);

    Task<PagedResult<ContentIssueDto>> ListIssuesAsync(Guid organizationId, Guid websiteId, Guid auditId, ContentIssueFilter filter, int page, int pageSize,
        CancellationToken ct = default);

    Task<ContentIssueDetailDto> GetIssueAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid issueId, CancellationToken ct = default);

    Task<PagedResult<ContentAffectedPageDto>> ListIssuePagesAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid issueId, string? search, int page,
        int pageSize, CancellationToken ct = default);

    /// <summary>Evidence with matched excerpts for the first affected pages of an issue (similarity rules include both pages' excerpts).</summary>
    Task<ContentEvidenceDto> GetIssueEvidenceAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid issueId, CancellationToken ct = default);

    Task<IReadOnlyList<ContentIssueHistoryDto>> ListIssueHistoryAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid issueId,
        CancellationToken ct = default);

    /// <summary>GAP-18: sets the unified issue status (Open, InReview, Accepted, Ignored, Fixed) of an issue (rule) across its persisted findings through
    /// <see cref="IIssueStatusService"/>. Resolved is not accepted: it only follows a passed verification.</summary>
    Task<ContentStatusUpdateDto> UpdateIssueStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid auditId, Guid issueId, string status,
        CancellationToken ct = default);

    /// <summary>Validates ownership and that an analysis exists (409 otherwise), then returns a streamed CSV of the filtered pages or issues.</summary>
    Task<ContentExportDto> PrepareExportAsync(Guid organizationId, Guid websiteId, Guid auditId, string scope, ContentPageFilter pageFilter,
        ContentIssueFilter issueFilter, CancellationToken ct = default);
}
