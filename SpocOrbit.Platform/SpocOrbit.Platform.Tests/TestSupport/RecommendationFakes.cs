using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Organizations;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Recommendations;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Entities.Identity;
using SpocOrbit.Platform.Domain.Entities.Websites;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Tests.TestSupport;

/// <summary>BE-ON-011: in-memory fakes for the recommendation, AI and settings service tests (no DB, no network).</summary>
internal sealed class RecFixedClock : IClock
{
    public RecFixedClock(DateTimeOffset now) => UtcNow = now;
    public DateTimeOffset UtcNow { get; }
}

internal sealed class RecFakeWebsites : IWebsiteRepository
{
    private readonly Dictionary<Guid, WebsiteRow> _rows = new();

    public Guid Seed(Guid org, string url = "https://example.com")
    {
        var id = Guid.NewGuid();
        _rows[id] = new WebsiteRow { Id = id, OrganizationId = org, Name = "S", Url = url, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
        return id;
    }

    public Task<WebsiteRow?> GetAsync(Guid org, Guid id, CancellationToken ct = default) => Task.FromResult(_rows.TryGetValue(id, out var r) && r.OrganizationId == org ? r : null);
    public Task AddAsync(Website website, CancellationToken ct = default) => Task.CompletedTask;
    public Task<IReadOnlyList<WebsiteRow>> ListAsync(Guid o, bool a, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<WebsiteRow>>(Array.Empty<WebsiteRow>());
    public Task<bool> UrlExistsAsync(Guid o, string u, Guid? e, CancellationToken ct = default) => Task.FromResult(false);
    public Task UpdateAsync(Guid o, Guid i, string n, string u, int s, int v, CancellationToken ct = default) => Task.CompletedTask;
    public Task UpdateVerificationStatusAsync(Guid o, Guid i, int v, CancellationToken ct = default) => Task.CompletedTask;
    public Task UpdateRenderModeAsync(Guid o, Guid i, int r, CancellationToken ct = default) => Task.CompletedTask;
    public Task<int> CountActiveAsync(Guid o, CancellationToken ct = default) => Task.FromResult(0);
    public Task DeleteAsync(Guid o, Guid i, CancellationToken ct = default) => Task.CompletedTask;
}

internal sealed class RecFakeRuns : ICrawlRunRepository
{
    public readonly List<CrawlJobRow> Jobs = new();

    public CrawlJobRow Seed(Guid org, Guid websiteId, int status = 2)
    {
        var job = new CrawlJobRow { Id = Guid.NewGuid(), OrganizationId = org, WebsiteId = websiteId, Status = status, CompletedAt = DateTimeOffset.UtcNow };
        Jobs.Add(job);
        return job;
    }

    public Task<CrawlJobRow?> GetDetailAsync(Guid organizationId, Guid jobId, CancellationToken ct = default) =>
        Task.FromResult(Jobs.FirstOrDefault(j => j.Id == jobId && j.OrganizationId == organizationId));
    public Task<int?> GetStatusAsync(Guid organizationId, Guid jobId, CancellationToken ct = default) => Task.FromResult<int?>(null);
    public Task<bool> ResetRunAsync(Guid organizationId, Guid jobId, Guid? leaseOwner, CancellationToken ct = default) => Task.FromResult(true);
    public Task<bool> UpdateProgressAsync(Guid organizationId, Guid jobId, Guid? leaseOwner, int leaseSeconds, int discovered, int queued, int crawled, int skipped, int failed, DateTimeOffset now, CancellationToken ct = default) => Task.FromResult(true);
    public Task SaveRunMetricsAsync(Guid organizationId, Guid jobId, Guid? leaseOwner, CrawlRunMetrics metrics, CancellationToken ct = default) => Task.CompletedTask;
    public Task<(IReadOnlyList<CrawlJobRow> Items, long TotalCount)> ListPagedAsync(Guid organizationId, Guid websiteId, int page, int pageSize, CancellationToken ct = default) =>
        Task.FromResult<(IReadOnlyList<CrawlJobRow>, long)>((Array.Empty<CrawlJobRow>(), 0));
    public Task<int> RequeueStaleRunningAsync(DateTimeOffset staleBefore, CancellationToken ct = default) => Task.FromResult(0);
}

internal sealed class RecFakeOrgs : IOrganizationRepository
{
    public readonly List<Guid> MemberIds = new();
    public Task<IReadOnlyList<MemberRow>> GetMembersAsync(Guid organizationId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<MemberRow>>(MemberIds.Select(i => new MemberRow { UserId = i, Email = "x@y.z" }).ToList());
    public Task AddAsync(Organization organization, CancellationToken ct = default) => Task.CompletedTask;
    public Task AddMemberAsync(OrganizationUser membership, CancellationToken ct = default) => Task.CompletedTask;
    public Task<Organization?> GetByIdAsync(Guid id, CancellationToken ct = default) => Task.FromResult<Organization?>(null);
    public Task<IReadOnlyList<OrganizationListRow>> ListForUserAsync(Guid userId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<OrganizationListRow>>(Array.Empty<OrganizationListRow>());
    public Task<int?> GetMemberRoleAsync(Guid organizationId, Guid userId, CancellationToken ct = default) => Task.FromResult<int?>(null);
    public Task UpdateMemberRoleAsync(Guid organizationId, Guid userId, int role, CancellationToken ct = default) => Task.CompletedTask;
    public Task RemoveMemberAsync(Guid organizationId, Guid userId, CancellationToken ct = default) => Task.CompletedTask;
    public Task<int> CountByRoleAsync(Guid organizationId, int role, CancellationToken ct = default) => Task.FromResult(0);
}

internal sealed class RecFakeSettings : IRecommendationSettingsRepository
{
    public RecommendationSettingsRow? Row;
    public Task<RecommendationSettingsRow?> GetAsync(Guid organizationId, CancellationToken ct = default) => Task.FromResult(Row);
    public Task UpsertAsync(Guid organizationId, RecommendationSettingsRow row, Guid? userId, CancellationToken ct = default) { Row = row; return Task.CompletedTask; }
}

internal sealed class RecFakeAiUsage : IAiUsageRepository
{
    public readonly List<AiUsageLogRow> Rows = new();
    public Task<AiUsageLogRow?> FindByKeyAsync(Guid organizationId, string key, CancellationToken ct = default) => Task.FromResult(Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.IdempotencyKey == key));
    public Task<AiUsageLogRow?> GetAsync(Guid organizationId, Guid id, CancellationToken ct = default) => Task.FromResult(Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.Id == id));
    public Task<bool> TryAddAsync(AiUsageLogRow row, CancellationToken ct = default)
    {
        if (Rows.Any(r => r.OrganizationId == row.OrganizationId && r.IdempotencyKey == row.IdempotencyKey)) return Task.FromResult(false);
        Rows.Add(row);
        return Task.FromResult(true);
    }
    public Task<long> SumCreditsSinceAsync(Guid organizationId, DateTimeOffset since, CancellationToken ct = default) => Task.FromResult(Rows.Where(r => r.OrganizationId == organizationId && r.CreatedAt >= since).Sum(r => (long)r.Credits));
    public Task<IReadOnlyList<AiUsageByTypeRow>> SummarizeByTypeAsync(Guid organizationId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<AiUsageByTypeRow>>(Array.Empty<AiUsageByTypeRow>());
    public Task<(IReadOnlyList<AiUsageLogRow> Items, long TotalCount)> ListAsync(Guid organizationId, DateTimeOffset? from, DateTimeOffset? to, int offset, int pageSize, CancellationToken ct = default) => Task.FromResult<(IReadOnlyList<AiUsageLogRow>, long)>((Rows, Rows.Count));
}

/// <summary>GAP-31: in-memory idempotency claims with the SQL contract: unique per (organization, operation, key), complete/release only an unfinished claim.</summary>
internal sealed class RecFakeRequests : IRecommendationRequestRepository
{
    public readonly List<RecommendationRequestRow> Rows = new();

    public Task<bool> TryClaimAsync(RecommendationRequestRow row, CancellationToken ct = default)
    {
        if (Rows.Any(r => r.OrganizationId == row.OrganizationId && r.Operation == row.Operation && r.IdempotencyKey == row.IdempotencyKey)) return Task.FromResult(false);
        Rows.Add(row);
        return Task.FromResult(true);
    }

    public Task<RecommendationRequestRow?> FindAsync(Guid organizationId, string operation, string idempotencyKey, CancellationToken ct = default) =>
        Task.FromResult(Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.Operation == operation && r.IdempotencyKey == idempotencyKey));

    public Task<bool> TakeOverStaleAsync(Guid organizationId, Guid id, DateTimeOffset staleBefore, DateTimeOffset now, Guid? userId, CancellationToken ct = default)
    {
        var row = Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.Id == id && r.CompletedAt is null && r.CreatedAt < staleBefore);
        if (row is null) return Task.FromResult(false);
        row.CreatedAt = now;
        row.CreatedBy = userId;
        return Task.FromResult(true);
    }

    public Task CompleteAsync(Guid organizationId, Guid id, Guid? recommendationId, string responseJson, DateTimeOffset now, CancellationToken ct = default)
    {
        var row = Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.Id == id && r.CompletedAt is null);
        if (row is not null) { row.RecommendationId = recommendationId; row.ResponseJson = responseJson; row.CompletedAt = now; }
        return Task.CompletedTask;
    }

    public Task ReleaseAsync(Guid organizationId, Guid id, CancellationToken ct = default)
    {
        Rows.RemoveAll(r => r.OrganizationId == organizationId && r.Id == id && r.CompletedAt is null);
        return Task.CompletedTask;
    }
}

internal sealed class RecFakeAiClient : IRecommendationAiClient
{
    public RecommendationAiResponse Response = new(null, "test-model", AiFailure.Unavailable);
    /// <summary>Responses returned in order before falling back to <see cref="Response"/> (e.g. unusable output, then a valid one).</summary>
    public readonly Queue<RecommendationAiResponse> Scripted = new();
    public readonly List<RecommendationAiRequest> Requests = new();
    public IReadOnlyList<string> AvailableModels { get; } = new[] { "test-model" };
    public Task<RecommendationAiResponse> CompleteAsync(RecommendationAiRequest request, CancellationToken ct = default)
    {
        Requests.Add(request);
        return Task.FromResult(Scripted.Count > 0 ? Scripted.Dequeue() : Response);
    }
}

internal sealed class RecFakeEntitlements : IEntitlementService
{
    public bool BlockLimit;
    public readonly List<long> Recorded = new();
    public Task<bool> IsFeatureEnabledAsync(Guid organizationId, string featureCode, CancellationToken ct = default) => Task.FromResult(true);
    public Task EnsureWithinLimitAsync(Guid organizationId, string featureCode, long increment = 1, CancellationToken ct = default) =>
        BlockLimit ? throw new EntitlementException(featureCode, 100, 100, "Plan limit reached.") : Task.CompletedTask;
    public Task RecordUsageAsync(Guid organizationId, string featureCode, long delta, Guid? actorUserId = null, string? note = null, CancellationToken ct = default) { Recorded.Add(delta); return Task.CompletedTask; }
    public Task<UsageSnapshot> GetSnapshotAsync(Guid organizationId, CancellationToken ct = default) =>
        Task.FromResult(new UsageSnapshot(organizationId, new[] { new UsageItem(FeatureCodes.OnPageAiCredits, 200, Recorded.Sum(), 200 - Recorded.Sum(), true, false) }));
}

internal sealed class RecFakePlans : IPlanService
{
    public Task<CurrentPlanResponse> GetCurrentPlanAsync(Guid organizationId, CancellationToken ct = default) =>
        Task.FromResult(new CurrentPlanResponse(organizationId, new PlanSummary(Guid.NewGuid(), "Pro", "Pro", 0m, "USD", true, Array.Empty<PlanFeatureDto>()), "Active", null));
    public Task<IReadOnlyList<PlanSummary>> ListPlansAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PlanSummary>>(Array.Empty<PlanSummary>());
    public Task<long?> GetFeatureLimitAsync(Guid organizationId, string featureCode, CancellationToken ct = default) => Task.FromResult<long?>(null);
}

/// <summary>In-memory recommendation store with the same contract as the SQL repository: fingerprint uniqueness, optimistic version check, append-only versions.</summary>
internal sealed class RecFakeRepo : IRecommendationRepository
{
    public readonly List<RecommendationRow> Rows = new();
    public readonly List<RecommendationVersionRow> Versions = new();
    public readonly List<PageContextRow> Pages = new();
    public readonly List<RuleInputRow> RuleInputs = new();
    public readonly List<FindingRow> Findings = new();

    public Task<PageContextRow?> GetPageContextAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, CancellationToken ct = default) => Task.FromResult(Pages.FirstOrDefault(p => p.CrawlPageId == crawlPageId));
    public Task<PageContextRow?> FindPageContextAsync(Guid organizationId, Guid websiteId, string url, Guid? crawlJobId, CancellationToken ct = default) => Task.FromResult(Pages.FirstOrDefault(p => p.Url == url));
    public Task<IReadOnlyList<RecommendationAuditRow>> ListAuditAsync(Guid organizationId, Guid recommendationId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<RecommendationAuditRow>>(Array.Empty<RecommendationAuditRow>());
    public Task<IReadOnlyList<RuleInputRow>> ListRuleInputsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<RuleInputRow>>(RuleInputs);
    public Task<IReadOnlyList<FindingRow>> GetFindingsAsync(Guid organizationId, Guid websiteId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<FindingRow>>(Findings.Where(f => ids.Contains(f.Id)).ToList());
    public Task<IReadOnlyList<FindingRow>> ListFindingsByUrlAsync(Guid organizationId, Guid websiteId, string url, Guid? crawlJobId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<FindingRow>>(Findings.Where(f => f.Url == url).ToList());
    public Task<IReadOnlyList<string>> ListRelatedPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyCollection<string> ruleCodes, string excludeUrl, int max, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());

    public Task<bool> InsertRuleAsync(RecommendationRow row, RecommendationVersionWrite version, CancellationToken ct = default)
    {
        if (Rows.Any(r => r.WebsiteId == row.WebsiteId && r.Fingerprint is not null && r.Fingerprint.SequenceEqual(row.Fingerprint!))) return Task.FromResult(false);
        Store(row, version);
        return Task.FromResult(true);
    }

    public Task InsertAsync(RecommendationRow row, RecommendationVersionWrite version, CancellationToken ct = default) { Store(row, version); return Task.CompletedTask; }

    public Task<RecommendationRow?> GetAsync(Guid organizationId, Guid id, CancellationToken ct = default) => Task.FromResult(Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.Id == id)?.Clone());

    public Task<(IReadOnlyList<RecommendationRow> Items, long TotalCount)> ListAsync(Guid organizationId, RecommendationFilter filter, int offset, int pageSize, CancellationToken ct = default)
    {
        // GAP-31: tag is an exact, case-insensitive element match (as the SQL OPENJSON predicate under the CI collation).
        var items = Rows.Where(r => r.OrganizationId == organizationId && r.WebsiteId == filter.WebsiteId
                                    && (filter.Tag is null || RecommendationJson.Tags(r.TagsJson).Contains(filter.Tag, StringComparer.OrdinalIgnoreCase))).ToList();
        return Task.FromResult<(IReadOnlyList<RecommendationRow>, long)>((items, items.Count));
    }

    public Task<RecommendationCountsRow> GetCountsAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, CancellationToken ct = default) => Task.FromResult(new RecommendationCountsRow());
    public Task<IReadOnlyList<CountRow>> GetCountsByAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, string column, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CountRow>>(Array.Empty<CountRow>());

    public Task<bool> SaveChangeAsync(RecommendationRow updated, int expectedVersion, RecommendationVersionWrite version, CancellationToken ct = default)
    {
        var stored = Rows.FirstOrDefault(r => r.Id == updated.Id && r.OrganizationId == updated.OrganizationId);
        if (stored is null || stored.CurrentVersion != expectedVersion) return Task.FromResult(false);
        Rows[Rows.IndexOf(stored)] = updated.Clone();
        AddVersion(updated, version);
        return Task.FromResult(true);
    }

    public Task<bool> SoftDeleteAsync(Guid organizationId, Guid id, Guid? actorUserId, DateTimeOffset now, CancellationToken ct = default) =>
        Task.FromResult(Rows.RemoveAll(r => r.OrganizationId == organizationId && r.Id == id) > 0);

    public Task<IReadOnlyList<RecommendationVersionRow>> ListVersionsAsync(Guid organizationId, Guid recommendationId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<RecommendationVersionRow>>(Versions.Where(v => v.RecommendationId == recommendationId).OrderByDescending(v => v.VersionNumber).ToList());

    public Task<RecommendationVersionRow?> GetVersionAsync(Guid organizationId, Guid recommendationId, Guid versionId, CancellationToken ct = default) =>
        Task.FromResult(Versions.FirstOrDefault(v => v.RecommendationId == recommendationId && v.Id == versionId));

    private void Store(RecommendationRow row, RecommendationVersionWrite version) { Rows.Add(row.Clone()); AddVersion(row, version); }

    private void AddVersion(RecommendationRow row, RecommendationVersionWrite v) => Versions.Add(new RecommendationVersionRow
    {
        Id = v.VersionId, RecommendationId = row.Id, VersionNumber = v.VersionNumber, PreviousJson = v.PreviousJson, ContentJson = v.ContentJson, Status = v.Status,
        ChangeSummary = v.Summary, ChangeSource = v.ChangeSource, ChangedBy = v.ChangedBy, ChangedAt = v.ChangedAt, AiGenerationId = v.AiGenerationId
    });
}

/// <summary>Fix Center stand-in: records which findings got a review mark (the "create fix task" option); every other member is unused by the recommendation service.</summary>
internal sealed class RecFakeFixCenter : IFixCenterService
{
    public readonly List<Guid> MarkedFindings = new();
    public Task<ReviewMarkResult> UpsertReviewMarkAsync(Guid organizationId, Guid userId, ProblemSource source, Guid findingId, string? note, Guid? assigneeUserId, string? ifMatch, CancellationToken ct = default)
    {
        MarkedFindings.Add(findingId);
        return Task.FromResult<ReviewMarkResult>(null!);
    }
    public Task<FixCenterSummaryDto> GetSummaryAsync(Guid organizationId, Guid userId, Guid? websiteId, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<PagedResult<FixGroupListItemDto>> ListGroupsAsync(Guid organizationId, FixGroupFilter filter, int page, int pageSize, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<FixGroupDetailDto> GetGroupAsync(Guid organizationId, string ruleCode, Guid? websiteId, int page, int pageSize, CancellationToken ct = default) => throw new NotSupportedException();
    public Task RecordCopyAsync(Guid organizationId, Guid userId, ProblemSource source, Guid findingId, Guid recommendationId, string codeExampleId, CancellationToken ct = default) => throw new NotSupportedException();
    public Task ClearReviewMarkAsync(Guid organizationId, Guid userId, ProblemSource source, Guid findingId, string? ifMatch, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<PagedResult<ReviewMarkListItemDto>> ListReviewMarksAsync(Guid organizationId, Guid userId, Guid? websiteId, string? assignee, string? state, int page, int pageSize, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<PagedResult<FixActivityDto>> GetActivityAsync(Guid organizationId, ProblemSource source, Guid findingId, int page, int pageSize, CancellationToken ct = default) => throw new NotSupportedException();
}
