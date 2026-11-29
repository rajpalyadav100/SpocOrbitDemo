using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.StructuredData;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// BE-ON-009: Structured Data detection and validation. Every call proves the website belongs to the organization and the audit (crawl job) belongs to that
/// website (otherwise 404). A run reads the JSON-LD and Microdata captured in the stored page facts (no page is downloaded again), parses and validates each
/// entity against the maintained definitions, stores entities and findings, and keeps an immutable snapshot. Parsing status, validation status and rich-result
/// eligibility are separate and eligibility is informational only.
/// </summary>
public interface IStructuredDataService
{
    /// <summary>Queues an analysis of a completed audit. Idempotent while one is queued or running. 409 if the audit is not completed or has no extracted facts.</summary>
    Task<StructuredDataRunResultDto> RunAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default);

    /// <summary>Worker entry point: claims and executes one queued run. Returns 1 when a run was handled, otherwise 0. Never throws for a run's failure.</summary>
    Task<int> ProcessPendingAsync(TimeSpan lease, CancellationToken ct = default);

    Task<StructuredDataSummaryDto> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default);

    Task<PagedResult<StructuredDataIssueDto>> ListIssuesAsync(Guid organizationId, Guid websiteId, Guid auditId, StructuredDataIssueFilter filter, int page, int pageSize,
        CancellationToken ct = default);

    Task<StructuredDataIssueDetailDto> GetIssueAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid issueId, CancellationToken ct = default);

    /// <summary>GAP-18: sets the unified issue status (Open, InReview, Accepted, Ignored, Fixed) of the issue's rule across its persisted findings through
    /// <see cref="IIssueStatusService"/>, or (GAP-10) the IgnoredThisRun overlay for this audit only. Resolved only follows a passed verification.</summary>
    Task<StructuredDataStatusUpdateDto> UpdateIssueStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid auditId, Guid issueId, string status,
        CancellationToken ct = default);

    Task<PagedResult<StructuredDataPageDto>> ListPagesAsync(Guid organizationId, Guid websiteId, Guid auditId, StructuredDataPageFilter filter, int page, int pageSize,
        CancellationToken ct = default);

    Task<PagedResult<StructuredDataEntityDto>> ListEntitiesAsync(Guid organizationId, Guid websiteId, Guid auditId, StructuredDataEntityFilter filter, int page, int pageSize,
        CancellationToken ct = default);

    Task<StructuredDataEntityDetailDto> GetEntityAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid entityId, CancellationToken ct = default);

    /// <summary>GAP-07: prepares a streamed CSV of the filtered issues (<c>scope=issues</c>; 409 when the audit has no analysis) or entities (<c>scope=entities</c>),
    /// with the same filters and order as the lists and no paging. Ownership is proven before the writer is returned.</summary>
    Task<StructuredDataExportDto> PrepareExportAsync(Guid organizationId, Guid websiteId, Guid auditId, string scope, StructuredDataIssueFilter issueFilter,
        StructuredDataEntityFilter entityFilter, CancellationToken ct = default);
}
