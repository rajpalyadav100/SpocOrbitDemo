using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Content;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Cannibalization;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Tests.TestSupport;

/// <summary>BE-ON-010: in-memory keyword library, mappings and mapping history.</summary>
internal sealed class FakeKeywordRepo : IKeywordMappingRepository
{
    public readonly Dictionary<(Guid Org, string Text), Guid> Keywords = new();
    public readonly List<KeywordMappingRow> Mappings = new();
    public readonly List<(Guid MappingId, string Action, string? PreviousKeyword, string? NewKeyword, string? PreviousType, string? NewType)> History = new();

    public Task<Guid> GetOrCreateKeywordAsync(Guid organizationId, string keywordText, DateTimeOffset now, CancellationToken ct = default)
    {
        var key = (organizationId, keywordText.ToLowerInvariant());
        if (!Keywords.TryGetValue(key, out var id)) Keywords[key] = id = Guid.NewGuid();
        return Task.FromResult(id);
    }

    public Task<KeywordMappingRow?> GetAsync(Guid organizationId, Guid websiteId, Guid mappingId, CancellationToken ct = default) =>
        Task.FromResult(Mappings.FirstOrDefault(m => m.OrganizationId == organizationId && m.WebsiteId == websiteId && m.Id == mappingId));

    public Task<KeywordMappingRow?> GetActivePrimaryAsync(Guid organizationId, Guid websiteId, string pageUrl, CancellationToken ct = default) =>
        Task.FromResult(Mappings.FirstOrDefault(m => m.OrganizationId == organizationId && m.WebsiteId == websiteId && m.MappingType == "Primary"
            && m.Status == "Active" && KeywordUrl.Key(m.PageUrl) == KeywordUrl.Key(pageUrl)));

    public Task<bool> ActiveMappingExistsAsync(Guid organizationId, Guid websiteId, string pageUrl, Guid keywordId, Guid? excludeMappingId,
        CancellationToken ct = default) =>
        Task.FromResult(Mappings.Any(m => m.OrganizationId == organizationId && m.WebsiteId == websiteId && m.Status == "Active" && m.KeywordId == keywordId
            && KeywordUrl.Key(m.PageUrl) == KeywordUrl.Key(pageUrl) && m.Id != excludeMappingId));

    public Task AddAsync(KeywordMappingRow row, CancellationToken ct = default)
    {
        Mappings.Add(row);
        History.Add((row.Id, "Created", null, row.Keyword, null, row.MappingType));
        return Task.CompletedTask;
    }

    public Task UpdateAsync(KeywordMappingRow row, string action, string? previousKeyword, string? previousMappingType, DateTimeOffset now,
        CancellationToken ct = default)
    {
        History.Add((row.Id, action, previousKeyword, row.Keyword, previousMappingType, row.MappingType));
        return Task.CompletedTask;
    }

    public Task<(IReadOnlyList<KeywordPageRow> Pages, long Total)> ListPagesAsync(Guid organizationId, Guid websiteId, KeywordMappingFilter filter,
        int offset, int take, CancellationToken ct = default)
    {
        var pages = Mappings.Where(m => m.OrganizationId == organizationId && m.WebsiteId == websiteId && (filter.Status is null || m.Status == filter.Status))
            .GroupBy(m => KeywordUrl.Key(m.PageUrl)).OrderBy(g => g.Key).Select(g => new KeywordPageRow { PageUrl = g.First().PageUrl }).ToList();
        return Task.FromResult(((IReadOnlyList<KeywordPageRow>)pages.Skip(offset).Take(take).ToList(), (long)pages.Count));
    }

    public Task<IReadOnlyList<KeywordMappingRow>> ListByPagesAsync(Guid organizationId, Guid websiteId, IReadOnlyList<string> pageUrlsLower, string? status,
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<KeywordMappingRow>>(Mappings.Where(m => m.OrganizationId == organizationId && m.WebsiteId == websiteId
            && pageUrlsLower.Contains(KeywordUrl.Key(m.PageUrl)) && (status is null || m.Status == status)).ToList());

    public Task<IReadOnlyList<KeywordMappingRow>> ListActiveAsync(Guid organizationId, Guid websiteId, int max, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<KeywordMappingRow>>(Mappings.Where(m => m.OrganizationId == organizationId && m.WebsiteId == websiteId && m.Status == "Active")
            .Take(max).ToList());

    public Task<IReadOnlyList<KeywordSuggestionRow>> SearchKeywordsAsync(Guid organizationId, Guid websiteId, string term, int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<KeywordSuggestionRow>>(Array.Empty<KeywordSuggestionRow>());

    public Task<KeywordMappingCountsRow> GetCountsAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<long> CountActiveByOrganizationAsync(Guid organizationId, CancellationToken ct = default) =>
        Task.FromResult((long)Mappings.Count(m => m.OrganizationId == organizationId && m.Status == "Active"));
    public Task<int> CountAnalyzedPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) => throw new NotSupportedException();

    public Task<(IReadOnlyList<KeywordMappingHistoryRow> Items, long Total)> ListHistoryAsync(Guid organizationId, Guid websiteId, string? pageUrl, int offset,
        int take, CancellationToken ct = default) => throw new NotSupportedException();
}

internal sealed class FakeRun
{
    public Guid Id, Org, Website, Job;
    public string Status = "Pending";
    public int Attempts;
    public string? Error;
}

/// <summary>BE-ON-010: in-memory candidates, review history and run queue (mirrors the SQL contract: unique fingerprint, one active run per audit).</summary>
internal sealed class FakeCannibalizationRepo : ICannibalizationRepository
{
    public readonly List<FakeRun> Runs = new();
    public readonly Dictionary<string, CannibalizationRow> Candidates = new();
    public readonly List<(Guid CandidateId, string Action, string? From, string? To)> History = new();
    public Guid? Org;
    public int UpsertCalls;
    public Guid FindingId = Guid.NewGuid();
    public int FindingUpserts;

    public Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid? requestedBy, DateTimeOffset now,
        CancellationToken ct = default)
    {
        var active = Runs.FirstOrDefault(r => r.Job == crawlJobId && (r.Status == "Pending" || r.Status == "Running"));
        if (active is not null) return Task.FromResult((active.Id, false));
        var id = Guid.NewGuid();
        Runs.Add(new FakeRun { Id = id, Org = organizationId, Website = websiteId, Job = crawlJobId, Status = "Pending" });
        return Task.FromResult((id, true));
    }

    public Task<CannibalizationWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default)
    {
        var r = Runs.FirstOrDefault(x => x.Status == "Pending");
        if (r is null) return Task.FromResult<CannibalizationWorkItem?>(null);
        r.Status = "Running";
        r.Attempts++;
        return Task.FromResult<CannibalizationWorkItem?>(new CannibalizationWorkItem
        {
            Id = r.Id, OrganizationId = r.Org, WebsiteId = r.Website, CrawlJobId = r.Job, AttemptCount = r.Attempts
        });
    }

    private void SetRun(Guid id, string status, string? error)
    {
        var r = Runs.First(x => x.Id == id);
        r.Status = status;
        r.Error = error;
    }

    public Task CompleteAsync(Guid runId, int candidatesFound, DateTimeOffset now, CancellationToken ct = default) { SetRun(runId, "Completed", null); return Task.CompletedTask; }
    public Task RequeueAsync(Guid runId, string errorCode, CancellationToken ct = default) { SetRun(runId, "Pending", errorCode); return Task.CompletedTask; }
    public Task FailAsync(Guid runId, string errorCode, DateTimeOffset now, CancellationToken ct = default) { SetRun(runId, "Failed", errorCode); return Task.CompletedTask; }

    public Task<CannibalizationRunRow?> GetActiveRunAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default)
    {
        var r = Runs.FirstOrDefault(x => x.Job == crawlJobId && (x.Status == "Pending" || x.Status == "Running"));
        return Task.FromResult<CannibalizationRunRow?>(r is null ? null : new CannibalizationRunRow { Id = r.Id, CrawlJobId = r.Job, Status = r.Status });
    }

    public Task UpsertCandidatesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<CandidateUpsert> candidates, DateTimeOffset now,
        CancellationToken ct = default)
    {
        UpsertCalls++;
        Org = organizationId;
        foreach (var c in candidates)
        {
            if (Candidates.TryGetValue(c.Fingerprint, out var existing))
            {
                existing.ImpactLevel = c.ImpactLevel;
                existing.LastDetectedAt = now;
                if (existing.Status == "Resolved") existing.Status = "Open";
                continue;
            }
            var row = new CannibalizationRow
            {
                Id = Guid.NewGuid(), WebsiteId = websiteId, KeywordId = c.KeywordId, Keyword = "kw", CrawlJobId = crawlJobId, Fingerprint = c.Fingerprint,
                Status = "Open", ImpactLevel = c.ImpactLevel, SearchIntent = c.SearchIntent, SimilarityScore = c.SimilarityScore,
                DetectionReason = c.DetectionReason, RecommendedAction = c.RecommendedAction, EvidenceJson = c.EvidenceJson, FirstDetectedAt = now, LastDetectedAt = now
            };
            Candidates[c.Fingerprint] = row;
            History.Add((row.Id, "Detected", null, "Open"));
        }
        return Task.CompletedTask;
    }

    public Task<int> ResolveMissingAsync(Guid organizationId, Guid websiteId, IReadOnlyList<string> detectedFingerprints, DateTimeOffset now,
        CancellationToken ct = default)
    {
        var stale = Candidates.Values.Where(c => (c.Status == "Open" || c.Status == "InReview") && !detectedFingerprints.Contains(c.Fingerprint)).ToList();
        foreach (var c in stale) { History.Add((c.Id, "AutoResolved", c.Status, "Resolved")); c.Status = "Resolved"; }
        return Task.FromResult(stale.Count);
    }

    public Task<(IReadOnlyList<CannibalizationRow> Items, long Total)> ListAsync(Guid organizationId, Guid websiteId, CannibalizationFilter filter, int offset,
        int take, CancellationToken ct = default)
    {
        var rows = Candidates.Values.Where(c => c.WebsiteId == websiteId && (filter.Status is null ? c.Status != "Resolved" : filter.Status == "All" || c.Status == filter.Status)).ToList();
        return Task.FromResult(((IReadOnlyList<CannibalizationRow>)rows.Skip(offset).Take(take).ToList(), (long)rows.Count));
    }

    public Task<CannibalizationRow?> GetAsync(Guid organizationId, Guid websiteId, Guid candidateId, CancellationToken ct = default) =>
        Task.FromResult(Candidates.Values.FirstOrDefault(c => c.Id == candidateId && c.WebsiteId == websiteId && Org == organizationId));

    public Task<IReadOnlyList<CannibalizationHistoryRow>> ListHistoryAsync(Guid organizationId, Guid websiteId, Guid candidateId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CannibalizationHistoryRow>>(History.Where(h => h.CandidateId == candidateId)
            .Select(h => new CannibalizationHistoryRow { Action = h.Action, PreviousStatus = h.From, NewStatus = h.To, ChangedAt = DateTimeOffset.UtcNow }).ToList());

    public Task<IReadOnlyList<CannibalizationCountRow>> CountByIntentAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        throw new NotSupportedException();

    public Task UpdateReviewAsync(Guid organizationId, Guid websiteId, Guid candidateId, string status, string? notes, string action, string previousStatus,
        Guid? userId, DateTimeOffset now, CancellationToken ct = default)
    {
        var c = Candidates.Values.First(x => x.Id == candidateId);
        c.Status = status;
        c.ReviewNotes = notes ?? c.ReviewNotes;
        c.ReviewedBy = userId;
        History.Add((candidateId, action, previousStatus, status));
        return Task.CompletedTask;
    }

    public Task<Guid> UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category, int severity,
        string url, string? evidence, string description, string fingerprint, CancellationToken ct = default)
    {
        FindingUpserts++;
        return Task.FromResult(FindingId);
    }

    public Task SetFindingAsync(Guid organizationId, Guid websiteId, Guid candidateId, Guid findingId, Guid? userId, DateTimeOffset now, CancellationToken ct = default)
    {
        Candidates.Values.First(c => c.Id == candidateId).FindingId = findingId;
        History.Add((candidateId, "FixTaskCreated", null, null));
        return Task.CompletedTask;
    }
}

/// <summary>BE-ON-010: only <c>LoadPagesAsync</c> is used by the cannibalization analysis; it can be made to fail to exercise retry handling.</summary>
internal sealed class FakeKeywordContentRepo : IContentAnalysisRepository
{
    public readonly List<ContentPageRow> Pages = new();
    public Exception? FailWith;

    public Task<IReadOnlyList<ContentPageRow>> LoadPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, bool includeText,
        CancellationToken ct = default)
    {
        if (FailWith is not null) throw FailWith;
        return Task.FromResult<IReadOnlyList<ContentPageRow>>(Pages);
    }

    public Task<IReadOnlyList<ContentPageRow>> LoadPageBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string? afterUrl, Guid? afterId, int take,
        CancellationToken ct = default) => throw new NotSupportedException();
    public Task<IReadOnlyList<ContentPageRow>> LoadPagesByIdsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<Guid> pageIds, bool includeText,
        CancellationToken ct = default) => throw new NotSupportedException();
    public Task<int> CountPagesWithMainContentAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, DateTimeOffset now, string ruleSetVersion,
        CancellationToken ct = default) => throw new NotSupportedException();
    public Task<ContentWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default) => throw new NotSupportedException();
    public Task CompleteAsync(Guid runId, string status, int pagesAnalyzed, int issueCount, string resultsJson, DateTimeOffset completedAt, CancellationToken ct = default) =>
        throw new NotSupportedException();
    public Task FailAsync(Guid runId, string errorCode, DateTimeOffset completedAt, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<ContentRunRow?> GetLatestCompletedAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<ContentRunRow?> GetActiveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<IReadOnlyList<ContentRunRow>> ListLatestPerAuditAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default) =>
        throw new NotSupportedException();
    public Task UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category, int severity, string url,
        string? evidence, string description, string fingerprint, CancellationToken ct = default) => throw new NotSupportedException();
    public Task UpsertPageAnalysesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string analysisVersion, IReadOnlyList<ContentPageAnalysisRow> rows,
        DateTimeOffset now, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<IReadOnlyList<ContentFindingDateRow>> ListFindingDatesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        throw new NotSupportedException();
    public Task<IReadOnlyList<OnPageRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        throw new NotSupportedException();
    public Task<int> SetRuleStatusAsync(Guid organizationId, Guid websiteId, string ruleCode, int status, CancellationToken ct = default) =>
        throw new NotSupportedException();
}

/// <summary>BE-ON-010: provider that either returns canned metrics or is unavailable (throws).</summary>
internal sealed class FakeMetricsProvider : IKeywordMetricsProvider
{
    public bool Unavailable;
    public readonly Dictionary<string, KeywordMetricsDto> Metrics = new(StringComparer.OrdinalIgnoreCase);

    public Task<IReadOnlyDictionary<string, KeywordMetricsDto>> GetMetricsAsync(Guid organizationId, Guid websiteId, IReadOnlyCollection<string> keywords,
        CancellationToken ct = default)
    {
        if (Unavailable) throw new HttpRequestException("provider unavailable");
        return Task.FromResult<IReadOnlyDictionary<string, KeywordMetricsDto>>(Metrics);
    }
}

/// <summary>BE-ON-010: records the review mark requested by "Create Fix Task".</summary>
internal sealed class FakeFixCenter : IFixCenterService
{
    public readonly List<(Guid Finding, string? Note)> Marks = new();

    public Task<ReviewMarkResult> UpsertReviewMarkAsync(Guid organizationId, Guid userId, ProblemSource source, Guid findingId, string? note, Guid? assigneeUserId,
        string? ifMatch, CancellationToken ct = default)
    {
        Marks.Add((findingId, note));
        return Task.FromResult<ReviewMarkResult>(null!);
    }

    public Task<FixCenterSummaryDto> GetSummaryAsync(Guid organizationId, Guid userId, Guid? websiteId, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<PagedResult<FixGroupListItemDto>> ListGroupsAsync(Guid organizationId, FixGroupFilter filter, int page, int pageSize, CancellationToken ct = default) =>
        throw new NotSupportedException();
    public Task<FixGroupDetailDto> GetGroupAsync(Guid organizationId, string ruleCode, Guid? websiteId, int page, int pageSize, CancellationToken ct = default) =>
        throw new NotSupportedException();
    public Task RecordCopyAsync(Guid organizationId, Guid userId, ProblemSource source, Guid findingId, Guid recommendationId, string codeExampleId,
        CancellationToken ct = default) => throw new NotSupportedException();
    public Task ClearReviewMarkAsync(Guid organizationId, Guid userId, ProblemSource source, Guid findingId, string? ifMatch, CancellationToken ct = default) =>
        throw new NotSupportedException();
    public Task<PagedResult<ReviewMarkListItemDto>> ListReviewMarksAsync(Guid organizationId, Guid userId, Guid? websiteId, string? assignee, string? state, int page,
        int pageSize, CancellationToken ct = default) => throw new NotSupportedException();
    public Task<PagedResult<FixActivityDto>> GetActivityAsync(Guid organizationId, ProblemSource source, Guid findingId, int page, int pageSize,
        CancellationToken ct = default) => throw new NotSupportedException();
}
