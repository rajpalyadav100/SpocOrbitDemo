using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.StructuredData;
using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Tests.TestSupport;

/// <summary>BE-ON-009 in-memory repository (no DB): honours the idempotency contract (entities unique per page and entity key, findings unique by fingerprint,
/// one active run per audit) and can simulate a page-level or a run-level failure.</summary>
internal sealed class FakeStructuredDataRepo : IStructuredDataRepository
{
    private readonly Guid _org;
    private readonly Guid _site;
    private readonly Dictionary<Guid, int> _attempts = new();

    public readonly List<StructuredDataFactsRow> Facts = new();
    public readonly List<StructuredDataRunRow> Runs = new();
    public readonly Dictionary<(Guid Page, string Key), (Guid Id, StructuredDataEntityUpsert Row)> Entities = new();

    /// <summary>fingerprint -> (rule code, status 0=Open 1=Resolved 2=Ignored).</summary>
    public readonly Dictionary<string, (string RuleCode, int Status)> Findings = new();

    /// <summary>GAP-18: unified status by rule code, written by <see cref="FakeIssueStatusService"/>.</summary>
    public readonly Dictionary<string, string> ReviewStatuses = new();

    public Guid? FailUpsertForPage;
    public bool FailLoadingFacts;
    public int AttemptOf(Guid runId) => _attempts.GetValueOrDefault(runId);

    public FakeStructuredDataRepo(Guid org, Guid site)
    {
        _org = org;
        _site = site;
    }

    public Task<int> CountPagesWithFactsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) => Task.FromResult(Facts.Count);

    public Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, DateTimeOffset now, string validatorVersion, string ruleSetVersion,
        CancellationToken ct = default)
    {
        var active = Runs.FirstOrDefault(r => r.Status is "Pending" or "Running");
        if (active is not null) return Task.FromResult((active.Id, false));
        var run = new StructuredDataRunRow { Id = Guid.NewGuid(), CrawlJobId = crawlJobId, ValidatorVersion = validatorVersion, RuleSetVersion = ruleSetVersion, Status = "Pending", RequestedAt = now };
        Runs.Add(run);
        return Task.FromResult((run.Id, true));
    }

    public Task<StructuredDataWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default)
    {
        var run = Runs.FirstOrDefault(r => r.Status == "Pending");
        if (run is null) return Task.FromResult<StructuredDataWorkItem?>(null);
        run.Status = "Running";
        _attempts[run.Id] = _attempts.GetValueOrDefault(run.Id) + 1;
        return Task.FromResult<StructuredDataWorkItem?>(new StructuredDataWorkItem
        {
            Id = run.Id, OrganizationId = _org, WebsiteId = _site, CrawlJobId = run.CrawlJobId, AttemptCount = _attempts[run.Id]
        });
    }

    public Task UpdateProgressAsync(Guid runId, string phase, int pagesTotal, int pagesProcessed, int pagesFailed, int entityCount, DateTimeOffset now, CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task CompleteAsync(Guid runId, string status, int issueCount, string resultsJson, DateTimeOffset completedAt, CancellationToken ct = default)
    {
        var run = Runs.First(r => r.Id == runId);
        run.Status = status;
        run.IssueCount = issueCount;
        run.ResultsJson = resultsJson;
        run.CompletedAt = completedAt;
        return Task.CompletedTask;
    }

    public Task RequeueAsync(Guid runId, string errorCode, CancellationToken ct = default)
    {
        Runs.First(r => r.Id == runId).Status = "Pending";
        return Task.CompletedTask;
    }

    public Task FailAsync(Guid runId, string errorCode, DateTimeOffset completedAt, CancellationToken ct = default)
    {
        Runs.First(r => r.Id == runId).Status = "Failed";
        return Task.CompletedTask;
    }

    public Task<StructuredDataRunRow?> GetLatestCompletedAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        Task.FromResult(Runs.LastOrDefault(r => r.Status is "Completed" or "CompletedWithErrors"));

    public Task<StructuredDataRunRow?> GetActiveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        Task.FromResult(Runs.FirstOrDefault(r => r.Status is "Pending" or "Running"));

    public Task<IReadOnlyList<StructuredDataRunRow>> ListLatestPerAuditAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<StructuredDataRunRow>>(Runs.Where(r => r.Status is "Completed" or "CompletedWithErrors").ToList());

    public Task<IReadOnlyList<StructuredDataFactsRow>> LoadFactsBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid? afterPageId, int take, CancellationToken ct = default)
    {
        if (FailLoadingFacts) throw new InvalidOperationException("transient database failure");
        var batch = Facts.OrderBy(f => f.CrawlPageId).Where(f => afterPageId is null || f.CrawlPageId.CompareTo(afterPageId.Value) > 0).Take(take).ToList();
        return Task.FromResult<IReadOnlyList<StructuredDataFactsRow>>(batch);
    }

    public Task<IReadOnlyDictionary<string, Guid>> UpsertEntitiesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<StructuredDataEntityUpsert> rows,
        DateTimeOffset now, CancellationToken ct = default)
    {
        var ids = new Dictionary<string, Guid>();
        foreach (var row in rows)
        {
            if (row.CrawlPageId == FailUpsertForPage) throw new InvalidOperationException("page persistence failed");
            var key = (row.CrawlPageId, row.EntityKey);
            var id = Entities.TryGetValue(key, out var existing) ? existing.Id : Guid.NewGuid();
            Entities[key] = (id, row);
            ids[row.EntityKey] = id;
        }
        return Task.FromResult<IReadOnlyDictionary<string, Guid>>(ids);
    }

    public Task UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category, int severity, string url,
        string? evidence, string description, string fingerprint, CancellationToken ct = default)
    {
        Findings[fingerprint] = (ruleCode, Findings.TryGetValue(fingerprint, out var f) ? f.Status : 0);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<StructuredDataFindingDateRow>> ListFindingDatesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<StructuredDataFindingDateRow>>(Array.Empty<StructuredDataFindingDateRow>());

    public Task<IReadOnlyList<StructuredDataRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<StructuredDataRuleStatusRow>>(Findings.GroupBy(f => f.Value.RuleCode).Select(g => new StructuredDataRuleStatusRow
        {
            RuleCode = g.Key, OpenCount = g.Count(x => x.Value.Status == 0), ResolvedCount = g.Count(x => x.Value.Status == 1), IgnoredCount = g.Count(x => x.Value.Status == 2),
            ReviewStatus = ReviewStatuses.GetValueOrDefault(g.Key)
        }).ToList());

    public Task<int> SetRuleStatusAsync(Guid organizationId, Guid websiteId, string ruleCode, int status, CancellationToken ct = default)
    {
        var keys = Findings.Where(f => f.Value.RuleCode == ruleCode && f.Value.Status != 1).Select(f => f.Key).ToList();
        foreach (var k in keys) Findings[k] = (ruleCode, status);
        return Task.FromResult(keys.Count);
    }

    public Task<StructuredDataSummaryRow> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        Task.FromResult(new StructuredDataSummaryRow
        {
            PagesAnalyzed = Facts.Count, PagesWithStructuredData = Entities.Keys.Select(k => k.Page).Distinct().Count(), TotalEntities = Entities.Count,
            ValidEntities = Entities.Values.Count(e => e.Row.ValidationStatus == 0), WarningEntities = Entities.Values.Count(e => e.Row.ValidationStatus == 2),
            InvalidEntities = Entities.Values.Count(e => e.Row.ValidationStatus == 3), NotValidatedEntities = Entities.Values.Count(e => e.Row.ValidationStatus == 1)
        });

    public Task<IReadOnlyList<StructuredDataCountRow>> ListSchemaTypeCountsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<StructuredDataCountRow>>(Entities.Values.GroupBy(e => e.Row.SchemaType ?? "Unknown")
            .Select(g => new StructuredDataCountRow { Key = g.Key, Count = g.Count() }).ToList());

    public Task<IReadOnlyList<StructuredDataCountRow>> ListSourceCountsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<StructuredDataCountRow>>(Entities.Values.GroupBy(e => (e.Row.ValidationSource, e.Row.ValidatorVersion))
            .Select(g => new StructuredDataCountRow { Key = g.Key.ValidationSource, Extra = g.Key.ValidatorVersion, Count = g.Count() }).ToList());

    public Task<PagedResult<StructuredDataPageRow>> ListPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, StructuredDataPageFilter filter, int offset, int take,
        CancellationToken ct = default) =>
        Task.FromResult(new PagedResult<StructuredDataPageRow>(Array.Empty<StructuredDataPageRow>(), 1, take, 0));

    public Task<PagedResult<StructuredDataEntityRow>> ListEntitiesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, StructuredDataEntityFilter filter, int offset, int take,
        CancellationToken ct = default)
    {
        // GAP-07: serves seeded rows by offset/take (in their seeded order) so the export's batching can be exercised; the SQL filters are not simulated.
        var page = EntityRows.Skip(offset).Take(take).ToList();
        return Task.FromResult(new PagedResult<StructuredDataEntityRow>(page, offset / Math.Max(1, take) + 1, take, EntityRows.Count));
    }

    /// <summary>GAP-07: rows returned by <see cref="ListEntitiesAsync"/>.</summary>
    public readonly List<StructuredDataEntityRow> EntityRows = new();

    public Task<StructuredDataEntityRow?> GetEntityAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid entityId, CancellationToken ct = default) =>
        Task.FromResult<StructuredDataEntityRow?>(Entities.Values.Where(e => e.Id == entityId).Select(e => new StructuredDataEntityRow
        {
            Id = e.Id, CrawlPageId = e.Row.CrawlPageId, PageUrl = e.Row.PageUrl, SourceFormat = e.Row.SourceFormat, SchemaType = e.Row.SchemaType,
            ParsingStatus = e.Row.ParsingStatus, ValidationStatus = e.Row.ValidationStatus, RichResultStatus = e.Row.RichResultStatus,
            ValidationSource = e.Row.ValidationSource, ValidatorVersion = e.Row.ValidatorVersion, NormalizedData = e.Row.NormalizedData
        }).FirstOrDefault());
}
