using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// BE-ON-011: persistence of page recommendations, their append-only versions and audit rows. Every query filters <c>organization_id</c> (and
/// <c>website_id</c> where a website is involved). A recommendation write and its version/audit rows are always one transaction.
/// </summary>
public interface IRecommendationRepository
{
    /// <summary>The crawled page (with its current facts) when it belongs to the website's crawl jobs of the organization; otherwise null.</summary>
    Task<PageContextRow?> GetPageContextAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, CancellationToken ct = default);

    /// <summary>The most recent crawled page with this URL (optionally within one audit) of the website, or null when the URL was never crawled.</summary>
    Task<PageContextRow?> FindPageContextAsync(Guid organizationId, Guid websiteId, string url, Guid? crawlJobId, CancellationToken ct = default);

    /// <summary>Open findings of one crawl joined to the crawled page they apply to.</summary>
    Task<IReadOnlyList<RuleInputRow>> ListRuleInputsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>Findings of the website with the given ids (others, including other tenants' ids, are simply absent from the result).</summary>
    Task<IReadOnlyList<FindingRow>> GetFindingsAsync(Guid organizationId, Guid websiteId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default);

    /// <summary>Open findings recorded for a page URL of the website (optionally one crawl).</summary>
    Task<IReadOnlyList<FindingRow>> ListFindingsByUrlAsync(Guid organizationId, Guid websiteId, string url, Guid? crawlJobId, CancellationToken ct = default);

    /// <summary>Other crawled URLs of the same crawl that share a finding rule with the page (related affected pages).</summary>
    Task<IReadOnlyList<string>> ListRelatedPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyCollection<string> ruleCodes, string excludeUrl, int max, CancellationToken ct = default);

    /// <summary>Inserts a rule-based record + version 1 + audit row. Returns false (nothing written) when the fingerprint already exists.</summary>
    Task<bool> InsertRuleAsync(RecommendationRow row, RecommendationVersionWrite version, CancellationToken ct = default);

    /// <summary>Inserts a record + version 1 + audit row in one transaction.</summary>
    Task InsertAsync(RecommendationRow row, RecommendationVersionWrite version, CancellationToken ct = default);

    Task<RecommendationRow?> GetAsync(Guid organizationId, Guid id, CancellationToken ct = default);

    Task<(IReadOnlyList<RecommendationRow> Items, long TotalCount)> ListAsync(Guid organizationId, RecommendationFilter filter, int offset, int pageSize, CancellationToken ct = default);

    Task<RecommendationCountsRow> GetCountsAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, CancellationToken ct = default);

    Task<IReadOnlyList<CountRow>> GetCountsByAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, string column, CancellationToken ct = default);

    /// <summary>
    /// Applies the new values of <paramref name="updated"/> and appends <paramref name="version"/> + an audit row in one transaction. Returns false when
    /// the stored version no longer equals <paramref name="expectedVersion"/> (concurrent change); nothing is written then.
    /// </summary>
    Task<bool> SaveChangeAsync(RecommendationRow updated, int expectedVersion, RecommendationVersionWrite version, CancellationToken ct = default);

    /// <summary>Soft-deletes the record (history is kept) and writes an audit row. Returns false when it was already deleted or missing.</summary>
    Task<bool> SoftDeleteAsync(Guid organizationId, Guid id, Guid? actorUserId, DateTimeOffset now, CancellationToken ct = default);

    Task<IReadOnlyList<RecommendationVersionRow>> ListVersionsAsync(Guid organizationId, Guid recommendationId, CancellationToken ct = default);

    Task<RecommendationVersionRow?> GetVersionAsync(Guid organizationId, Guid recommendationId, Guid versionId, CancellationToken ct = default);

    /// <summary>The audit trail of a recommendation, newest first.</summary>
    Task<IReadOnlyList<RecommendationAuditRow>> ListAuditAsync(Guid organizationId, Guid recommendationId, CancellationToken ct = default);
}

/// <summary>BE-ON-011: organization-level recommendation preferences.</summary>
public interface IRecommendationSettingsRepository
{
    Task<RecommendationSettingsRow?> GetAsync(Guid organizationId, CancellationToken ct = default);

    Task UpsertAsync(Guid organizationId, RecommendationSettingsRow row, Guid? userId, CancellationToken ct = default);
}

/// <summary>
/// GAP-31: idempotency claims for recommendation writes. Unique per (organization, operation, key); every call filters <c>organization_id</c>.
/// </summary>
public interface IRecommendationRequestRepository
{
    /// <summary>Inserts the claim; returns false (nothing written) when the organization already used the key for this operation.</summary>
    Task<bool> TryClaimAsync(RecommendationRequestRow row, CancellationToken ct = default);

    Task<RecommendationRequestRow?> FindAsync(Guid organizationId, string operation, string idempotencyKey, CancellationToken ct = default);

    /// <summary>Takes over an unfinished claim created before <paramref name="staleBefore"/> (a crashed request); false when it finished or is still fresh.</summary>
    Task<bool> TakeOverStaleAsync(Guid organizationId, Guid id, DateTimeOffset staleBefore, DateTimeOffset now, Guid? userId, CancellationToken ct = default);

    /// <summary>Stores the response that a retry with the same key replays.</summary>
    Task CompleteAsync(Guid organizationId, Guid id, Guid? recommendationId, string responseJson, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Removes an unfinished claim after the write failed, so a corrected retry with the same key can run.</summary>
    Task ReleaseAsync(Guid organizationId, Guid id, CancellationToken ct = default);
}

/// <summary>BE-ON-011: tenant-scoped AI generation usage log (per feature, page and credits; idempotent per key).</summary>
public interface IAiUsageRepository
{
    Task<AiUsageLogRow?> FindByKeyAsync(Guid organizationId, string idempotencyKey, CancellationToken ct = default);

    Task<AiUsageLogRow?> GetAsync(Guid organizationId, Guid id, CancellationToken ct = default);

    /// <summary>Adds the row; returns false (nothing written) when the idempotency key already exists for the organization.</summary>
    Task<bool> TryAddAsync(AiUsageLogRow row, CancellationToken ct = default);

    Task<long> SumCreditsSinceAsync(Guid organizationId, DateTimeOffset since, CancellationToken ct = default);

    Task<IReadOnlyList<AiUsageByTypeRow>> SummarizeByTypeAsync(Guid organizationId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default);

    Task<(IReadOnlyList<AiUsageLogRow> Items, long TotalCount)> ListAsync(Guid organizationId, DateTimeOffset? from, DateTimeOffset? to, int offset, int pageSize,
        CancellationToken ct = default);
}
