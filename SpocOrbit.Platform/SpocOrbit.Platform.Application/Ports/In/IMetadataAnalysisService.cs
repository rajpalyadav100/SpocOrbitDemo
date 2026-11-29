using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Metadata;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// DG-ON-005: Metadata and Heading analysis. Every call proves the website belongs to the organization and the audit (crawl job) belongs to that
/// website (otherwise 404). Analysis reads only stored page facts (never re-crawls); reads come from the audit's immutable snapshot.
/// </summary>
public interface IMetadataAnalysisService
{
    /// <summary>Queues an analysis of a completed audit's stored facts. Idempotent while one is queued or running. 409 if the audit is not
    /// completed or has no extracted facts.</summary>
    Task<MetadataRunResultDto> RunAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default);

    /// <summary>Worker entry point: claims and executes one queued run. Returns 1 when a run was handled, otherwise 0. Never throws for a run's failure.</summary>
    Task<int> ProcessPendingAsync(TimeSpan lease, CancellationToken ct = default);

    Task<MetadataSummaryDto> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default);

    Task<PagedResult<MetadataPageDto>> ListPagesAsync(Guid organizationId, Guid websiteId, Guid auditId, MetadataPageFilter filter, int page,
        int pageSize, CancellationToken ct = default);

    Task<PagedResult<MetadataIssueDto>> ListIssuesAsync(Guid organizationId, Guid websiteId, Guid auditId, MetadataIssueFilter filter, int page,
        int pageSize, CancellationToken ct = default);

    Task<MetadataIssueDetailDto> GetIssueAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid issueId, CancellationToken ct = default);

    /// <summary>GAP-24: sets the GAP-18 unified status of the issue's rule across the website, or the IgnoredThisRun overlay for this audit only.
    /// Resolved or an unknown value is a 422; another tenant's audit or an unknown issue a 404; a rule with nothing affected a 409.</summary>
    Task<OnPageIssueStatusUpdateDto> UpdateIssueStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid auditId, Guid issueId, string status,
        CancellationToken ct = default);

    Task<PagedResult<MetadataAffectedPageDto>> ListIssuePagesAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid issueId, string? search,
        string? indexability, int page, int pageSize, CancellationToken ct = default);

    Task<IReadOnlyList<MetadataRecommendationDto>> ListRecommendationsAsync(Guid organizationId, Guid websiteId, Guid auditId,
        CancellationToken ct = default);

    /// <summary>Validates ownership and that an analysis exists (409 otherwise), then returns a streamed CSV of the filtered pages or issues.</summary>
    Task<MetadataExportDto> PrepareExportAsync(Guid organizationId, Guid websiteId, Guid auditId, string scope, MetadataPageFilter pageFilter,
        MetadataIssueFilter issueFilter, CancellationToken ct = default);
}
