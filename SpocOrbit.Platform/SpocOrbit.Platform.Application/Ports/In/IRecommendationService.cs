using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// BE-ON-011: page optimization recommendations (rule generation, CRUD, workflow, evidence, versions, bulk, export). Every call first proves the website
/// (and recommendation, findings, assignee) belong to the organization (404/422 otherwise). Approval only changes the recommendation state: nothing on the
/// live website is ever published or modified. DTOs carry empty allowed-action lists; the handler fills them from the caller's role.
/// </summary>
public interface IRecommendationService
{
    /// <summary>
    /// Deterministically derives recommendations from the open findings and page facts of a completed audit. Idempotent per fingerprint; with an
    /// <paramref name="idempotencyKey"/> (GAP-31) a retry also returns the first result.
    /// </summary>
    Task<GenerateRuleRecommendationsResultDto> GenerateRulesAsync(Guid organizationId, Guid userId, Guid websiteId, Guid auditId, string? idempotencyKey = null, CancellationToken ct = default);

    /// <summary>KPIs, distributions and insights. <c>AiUsage</c> is left null here; the handler adds it when the organization shows it.</summary>
    Task<RecommendationOverviewDto> GetOverviewAsync(Guid organizationId, Guid websiteId, Guid? auditId, CancellationToken ct = default);

    Task<PagedResult<RecommendationListItemDto>> ListAsync(Guid organizationId, RecommendationFilter filter, int page, int pageSize, CancellationToken ct = default);

    /// <summary>All recommendations matching the filter (capped at <paramref name="maxRows"/>) for the CSV export.</summary>
    Task<IReadOnlyList<RecommendationListItemDto>> ExportAsync(Guid organizationId, RecommendationFilter filter, int maxRows, CancellationToken ct = default);

    Task<RecommendationDetailDto> GetAsync(Guid organizationId, Guid websiteId, Guid id, CancellationToken ct = default);

    /// <summary>Creates a recommendation. GAP-31: the same <paramref name="idempotencyKey"/> and payload returns the first result and creates nothing new; another payload is a 409.</summary>
    Task<RecommendationDetailDto> CreateAsync(Guid organizationId, Guid userId, CreateRecommendationInput input, string? idempotencyKey = null, CancellationToken ct = default);

    Task<RecommendationDetailDto> UpdateAsync(Guid organizationId, Guid userId, Guid websiteId, Guid id, UpdateRecommendationInput input, CancellationToken ct = default);

    /// <summary>Soft-deletes a Pending or Dismissed recommendation; its versions and audit rows are retained. 409 otherwise.</summary>
    Task DeleteAsync(Guid organizationId, Guid userId, Guid websiteId, Guid id, CancellationToken ct = default);

    /// <summary>Moves the recommendation to <paramref name="target"/> when allowed (409 otherwise) and records a version + audit row.</summary>
    Task<RecommendationDetailDto> TransitionAsync(Guid organizationId, Guid userId, Guid websiteId, Guid id, RecommendationStatus target, bool createFixTask, CancellationToken ct = default);

    /// <summary>Read operation: the copyable text of a recommendation of the caller's organization.</summary>
    Task<RecommendationCopyDto> CopyAsync(Guid organizationId, Guid websiteId, Guid id, CancellationToken ct = default);

    /// <summary>Applies the action to every id independently and returns one result per id; failures are never skipped silently. GAP-31: idempotent per key.</summary>
    Task<BulkRecommendationResultDto> BulkAsync(Guid organizationId, Guid userId, BulkRecommendationInput input, string? idempotencyKey = null, CancellationToken ct = default);

    Task<RecEvidenceDto> GetEvidenceAsync(Guid organizationId, Guid websiteId, Guid id, CancellationToken ct = default);

    /// <summary>Evidence and findings for a page that has no recommendation yet (the create form).</summary>
    Task<RecEvidenceDto> GetPageEvidenceAsync(Guid organizationId, Guid websiteId, string pageUrl, Guid? auditId, CancellationToken ct = default);

    Task<IReadOnlyList<RecFindingDto>> GetRelatedIssuesAsync(Guid organizationId, Guid websiteId, Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<RecVersionDto>> ListVersionsAsync(Guid organizationId, Guid websiteId, Guid id, CancellationToken ct = default);

    Task<RecVersionDto> GetVersionAsync(Guid organizationId, Guid websiteId, Guid id, Guid versionId, CancellationToken ct = default);

    Task<RecVersionCompareDto> CompareVersionsAsync(Guid organizationId, Guid websiteId, Guid id, Guid fromVersionId, Guid toVersionId, CancellationToken ct = default);

    /// <summary>Creates a NEW version from the historical content; the historical version is never modified. GAP-31: idempotent per key (one new version).</summary>
    Task<RecommendationDetailDto> RestoreVersionAsync(Guid organizationId, Guid userId, Guid websiteId, Guid id, Guid versionId, string? idempotencyKey = null,
        CancellationToken ct = default);

    Task<IReadOnlyList<RecActivityDto>> ListActivityAsync(Guid organizationId, Guid websiteId, Guid id, CancellationToken ct = default);
}

/// <summary>BE-ON-011.3/.9: AI-assisted drafting and AI usage. Output is always a suggestion; saving it is a separate, explicit create/update.</summary>
public interface IRecommendationAiService
{
    Task<AiGenerateResultDto> GenerateAsync(Guid organizationId, Guid userId, AiGenerateInput input, CancellationToken ct = default);

    /// <summary>AI explanation for an existing recommendation (why it matters and how to apply it).</summary>
    Task<AiExplainDto> ExplainAsync(Guid organizationId, Guid userId, Guid websiteId, Guid recommendationId, string? idempotencyKey, CancellationToken ct = default);

    Task<AiUsageDetailDto> GetUsageAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    Task<PagedResult<AiUsageHistoryItemDto>> ListUsageHistoryAsync(Guid organizationId, Guid websiteId, DateTimeOffset? from, DateTimeOffset? to, int page, int pageSize,
        CancellationToken ct = default);
}

/// <summary>BE-ON-011.10: organization-level recommendation preferences, validated against plan entitlements and provider capabilities.</summary>
public interface IRecommendationSettingsService
{
    Task<RecSettingsDto> GetAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    Task<RecSettingsDto> UpdateAsync(Guid organizationId, Guid userId, Guid websiteId, RecSettingsDto input, CancellationToken ct = default);
}
