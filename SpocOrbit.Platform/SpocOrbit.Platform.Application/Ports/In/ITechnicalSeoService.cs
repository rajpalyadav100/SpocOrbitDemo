using System.Text.Json;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Technical;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>DG-ON-004: Technical SEO and Indexability rule engine (tenant-scoped; another tenant's website or audit is a 404).</summary>
public interface ITechnicalSeoService
{
    /// <summary>Effective rules (global definition + the organization's override). The website must belong to the caller.</summary>
    Task<IReadOnlyList<TechnicalRuleDto>> ListRulesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    Task<TechnicalRuleDto> GetRuleAsync(Guid organizationId, Guid websiteId, string ruleCode, CancellationToken ct = default);

    /// <summary>Writes the organization's override. <paramref name="severity"/> null keeps the default; unsupported config keys are rejected (422).</summary>
    Task<TechnicalRuleDto> UpdateRuleAsync(Guid organizationId, Guid websiteId, string ruleCode, bool enabled, string? severity,
        JsonElement? configuration, CancellationToken ct = default);

    /// <summary>Evaluates a completed audit against stored page facts and persists findings + a snapshot. Never re-crawls.
    /// Without <paramref name="forceReevaluation"/> an existing evaluation of the audit is returned as-is.</summary>
    Task<TechnicalEvaluationResultDto> EvaluateAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<string>? ruleCodes,
        bool forceReevaluation, CancellationToken ct = default);

    /// <summary>Dashboard summary of the audit (default: the website's latest evaluation).</summary>
    Task<TechnicalSummaryDto> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, CancellationToken ct = default);

    Task<PagedResult<TechnicalFindingDto>> ListFindingsAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, TechnicalFindingFilter filter,
        int page, int pageSize, CancellationToken ct = default);

    /// <summary>GAP-24: sets the GAP-18 unified status of the finding's rule across the website, or the IgnoredThisRun overlay for this audit only.
    /// The finding must belong to the audit's latest evaluation (404 otherwise). Resolved or an unknown value is a 422; a rule with nothing affected a 409.</summary>
    Task<OnPageIssueStatusUpdateDto> UpdateFindingStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid crawlJobId, Guid findingId, string status,
        CancellationToken ct = default);

    /// <summary>One of <see cref="TechnicalAnalysisKinds.All"/>, computed from stored facts of the audit. Items are the tab's row DTOs.</summary>
    Task<PagedResult<object>> ListPageAnalysisAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string kind, string? search,
        string? statusFilter, bool descending, int page, int pageSize, CancellationToken ct = default);

    /// <summary>GAP-05: prepares a CSV of one <see cref="TechnicalExportScopes"/> dataset with the same filters and order as the list.
    /// Ownership is checked before returning (404); <c>findings</c> without an evaluation is a 409.</summary>
    Task<TechnicalExportDto> PrepareExportAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string scope, TechnicalFindingFilter findingFilter,
        string? search, string? statusFilter, bool descending, CancellationToken ct = default);

    /// <summary>The newest evaluated audits of the website, newest first.</summary>
    Task<IReadOnlyList<TechnicalRunDto>> ListRunsAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default);

    /// <summary>Totals of the last <paramref name="take"/> evaluated audits, oldest first.</summary>
    Task<IReadOnlyList<TechnicalTrendPointDto>> GetTrendsAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default);
}
