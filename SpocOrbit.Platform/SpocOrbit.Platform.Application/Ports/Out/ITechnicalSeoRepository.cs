using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Technical;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// DG-ON-004: persistence for Technical SEO. Rule definitions are global and read-only for tenants; overrides and evaluations carry
/// organization_id and every query filters it. Page rows are read through crawl_jobs (crawl_pages and SEO_PageFacts have no tenant column).
/// </summary>
public interface ITechnicalSeoRepository
{
    /// <summary>The latest version of every rule definition.</summary>
    Task<IReadOnlyList<TechnicalRuleRow>> ListRuleDefinitionsAsync(CancellationToken ct = default);

    Task<IReadOnlyList<TechnicalRuleOverrideRow>> ListOverridesAsync(Guid organizationId, CancellationToken ct = default);

    /// <summary>Insert-or-update the organization's override of one rule (unique per organization + rule code).</summary>
    Task UpsertOverrideAsync(Guid organizationId, string ruleCode, bool isEnabled, int? severity, string? configurationJson,
        DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Every crawl page of the job left-joined with its facts, ordered by URL, at most <paramref name="max"/> rows.</summary>
    Task<IReadOnlyList<TechnicalPageRow>> LoadPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, CancellationToken ct = default);

    /// <summary>Number of crawl pages of the job whose extraction Completed.</summary>
    Task<int> CountExtractedPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>Upserts a finding by (website, fingerprint) into <c>seo_findings</c> and stamps <c>rule_version</c> on insert.
    /// A recurring finding keeps the version that first produced it; a Resolved one re-opens (regression), Ignored stays ignored.</summary>
    Task UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category,
        int severity, string url, string? evidence, string description, string fingerprint, CancellationToken ct = default);

    Task InsertEvaluationAsync(Guid organizationId, Guid websiteId, TechnicalEvaluationRow row, CancellationToken ct = default);

    /// <summary>Newest evaluation of the job (or of the website when <paramref name="crawlJobId"/> is null); null when none exists.</summary>
    Task<TechnicalEvaluationRow?> GetLatestEvaluationAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, CancellationToken ct = default);

    /// <summary>The newest evaluation of each crawl job, newest first.</summary>
    Task<IReadOnlyList<TechnicalEvaluationRow>> ListLatestPerJobAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default);

    /// <summary>GAP-24: finding counts and the unified status of each TECH rule on the website.</summary>
    Task<IReadOnlyList<OnPageRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);
}
