using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Tests.TestSupport;

/// <summary>DG-ON-012: scripted provider. Returns <see cref="Respond"/>'s result per call (Lab and Field lists are exactly what the test supplies) and counts calls.</summary>
internal sealed class FakePerformanceProvider : IPagePerformanceProvider
{
    public bool Configured = true;
    public int Calls;
    public Func<string, PerformanceDevice, PagePerformanceResult> Respond = (_, _) => throw new InvalidOperationException("No response scripted.");

    public string Name => "PageSpeed Insights";
    public bool IsConfigured => Configured;

    public Task<PagePerformanceResult> MeasureAsync(string url, PerformanceDevice device, CancellationToken ct = default)
    {
        Calls++;
        return Task.FromResult(Respond(url, device));
    }

    public static PagePerformanceResult Result(decimal? score, IReadOnlyList<ProviderMetric>? lab = null, IReadOnlyList<ProviderMetric>? field = null, IReadOnlyList<ProviderDiagnostic>? diagnostics = null) =>
        new(PerformanceProviderFailure.None, "PageSpeed Insights", "Lighthouse 12", new DateTimeOffset(2026, 11, 1, 11, 0, 0, TimeSpan.Zero), "formFactor=mobile", score,
            lab ?? Array.Empty<ProviderMetric>(), field ?? Array.Empty<ProviderMetric>(), diagnostics ?? Array.Empty<ProviderDiagnostic>());
}

internal sealed class PerfFakeVerification : IWebsiteVerificationService
{
    public Task EnsureVerifiedAsync(Guid org, Guid websiteId, CancellationToken ct = default) => Task.CompletedTask;
    public Task<VerificationChallenge> IssueTokenAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotImplementedException();
    public Task<VerificationStatusDto> GetStatusAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotImplementedException();
    public Task<VerificationStatusDto> VerifyAsync(Guid o, Guid w, Guid? a, CancellationToken ct = default) => throw new NotImplementedException();
    public Task RevokeAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotImplementedException();
}

/// <summary>In-memory performance store with the same contract as the SQL repository: one active audit per website, targets per page and device, metrics unique per audit/page/device/type/metric,
/// issues unique per audit/page/device/rule and recommendations unique per fingerprint. Only the members the service tests use are implemented; list reads that run SQL-side joins return empty.</summary>
internal sealed class FakePerformanceRepo : IPerformanceRepository
{
    private readonly Guid _org;
    private readonly Guid _site;
    public readonly Guid Job = Guid.NewGuid();
    public readonly List<PerformancePageRow> Pages = new();
    public readonly List<PerformanceAuditRow> Audits = new();
    public readonly List<PerformanceTargetRow> Targets = new();
    public readonly Dictionary<Guid, string?> TargetErrors = new();
    public readonly List<PerformanceMetricInsert> Metrics = new();
    public readonly List<PerformanceIssueRow> Issues = new();
    public readonly List<PerformanceRecommendationRow> Recommendations = new();
    private readonly HashSet<string> _fingerprints = new();

    public FakePerformanceRepo(Guid org, Guid site)
    {
        _org = org;
        _site = site;
    }

    public PerformancePageRow AddPage(string path)
    {
        var page = new PerformancePageRow { CrawlPageId = Guid.NewGuid(), CrawlJobId = Job, Url = "https://example.com" + path };
        Pages.Add(page);
        return page;
    }

    public Task<Guid?> GetLatestCompletedCrawlJobIdAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        Task.FromResult<Guid?>(organizationId == _org && websiteId == _site ? Job : null);

    public Task<IReadOnlyList<PerformancePageRow>> ListEligiblePagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<Guid>? pageIds, int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PerformancePageRow>>(organizationId == _org && websiteId == _site && crawlJobId == Job
            ? Pages.Where(p => pageIds is null || pageIds.Contains(p.CrawlPageId)).Take(take).ToList()
            : new List<PerformancePageRow>());

    public Task<PerformancePageRow?> GetPageAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, CancellationToken ct = default) =>
        Task.FromResult(organizationId == _org && websiteId == _site ? Pages.FirstOrDefault(p => p.CrawlPageId == crawlPageId) : null);

    public Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string scope, string devices, string provider,
        IReadOnlyList<PerformanceTargetInsert> targets, Guid? requestedBy, DateTimeOffset now, CancellationToken ct = default)
    {
        var active = Audits.FirstOrDefault(a => a.Status is PerformanceAuditStatuses.Pending or PerformanceAuditStatuses.Running);
        if (active is not null) return Task.FromResult((active.Id, false));

        var audit = new PerformanceAuditRow { Id = Guid.NewGuid(), WebsiteId = websiteId, CrawlJobId = crawlJobId, Scope = scope, Devices = devices, Provider = provider, TargetsTotal = targets.Count, RequestedAt = now };
        Audits.Add(audit);
        foreach (var t in targets) Targets.Add(new PerformanceTargetRow { Id = Guid.NewGuid(), AuditId = audit.Id, CrawlPageId = t.CrawlPageId, PageUrl = t.PageUrl, Device = t.Device });
        return Task.FromResult((audit.Id, true));
    }

    public Task<PerformanceWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default)
    {
        var audit = Audits.FirstOrDefault(a => a.Status == PerformanceAuditStatuses.Pending);
        if (audit is null) return Task.FromResult<PerformanceWorkItem?>(null);
        audit.Status = PerformanceAuditStatuses.Running;
        return Task.FromResult<PerformanceWorkItem?>(new PerformanceWorkItem { Id = audit.Id, OrganizationId = _org, WebsiteId = audit.WebsiteId, CrawlJobId = audit.CrawlJobId, AttemptCount = 1 });
    }

    public Task<IReadOnlyList<PerformanceTargetRow>> ListPendingTargetsAsync(Guid organizationId, Guid auditId, int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PerformanceTargetRow>>(Targets.Where(t => t.AuditId == auditId && t.Status == PerformanceTargetStatuses.Pending).Take(take).ToList());

    public Task CompleteTargetAsync(Guid organizationId, Guid targetId, string status, string? errorCode, string? providerVersion, DateTimeOffset? measuredAt, string? diagnosticsJson, int attempts, CancellationToken ct = default)
    {
        var t = Targets.First(x => x.Id == targetId);
        t.Status = status;
        t.AttemptCount = attempts;
        TargetErrors[targetId] = errorCode;
        return Task.CompletedTask;
    }

    public Task<PerformanceTargetCounts> CountTargetsAsync(Guid organizationId, Guid auditId, CancellationToken ct = default)
    {
        var mine = Targets.Where(t => t.AuditId == auditId).ToList();
        return Task.FromResult(new PerformanceTargetCounts { Total = mine.Count, Pending = mine.Count(t => t.Status == PerformanceTargetStatuses.Pending), Failed = mine.Count(t => t.Status == PerformanceTargetStatuses.Failed) });
    }

    public Task UpdateProgressAsync(Guid auditId, int done, int failed, DateTimeOffset now, CancellationToken ct = default) => Task.CompletedTask;

    public Task CompleteAsync(Guid auditId, string status, int done, int failed, DateTimeOffset completedAt, CancellationToken ct = default)
    {
        var a = Audits.First(x => x.Id == auditId);
        a.Status = status;
        a.TargetsDone = done;
        a.TargetsFailed = failed;
        a.CompletedAt = completedAt;
        return Task.CompletedTask;
    }

    public Task RequeueAsync(Guid auditId, string errorCode, CancellationToken ct = default) { Audits.First(x => x.Id == auditId).Status = PerformanceAuditStatuses.Pending; return Task.CompletedTask; }
    public Task FailAsync(Guid auditId, string errorCode, DateTimeOffset completedAt, CancellationToken ct = default) { Audits.First(x => x.Id == auditId).Status = PerformanceAuditStatuses.Failed; return Task.CompletedTask; }

    public Task SaveMetricsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<PerformanceMetricInsert> metrics, CancellationToken ct = default)
    {
        foreach (var m in metrics)
        {
            if (!Metrics.Any(x => x.AuditId == m.AuditId && x.CrawlPageId == m.CrawlPageId && x.Device == m.Device && x.MeasurementType == m.MeasurementType && x.MetricCode == m.MetricCode)) Metrics.Add(m);
        }
        return Task.CompletedTask;
    }

    public Task SaveIssuesAsync(Guid organizationId, Guid websiteId, IReadOnlyList<PerformanceIssueInsert> issues, CancellationToken ct = default)
    {
        foreach (var i in issues)
        {
            if (Issues.Any(x => x.AuditId == i.AuditId && x.CrawlPageId == i.CrawlPageId && x.Device == i.Device && x.RuleCode == i.RuleCode)) continue;
            Issues.Add(new PerformanceIssueRow
            {
                Id = Guid.NewGuid(), AuditId = i.AuditId, CrawlPageId = i.CrawlPageId, PageUrl = i.PageUrl, Device = i.Device, RuleCode = i.RuleCode, RuleVersion = i.RuleVersion, Title = i.Title, Kind = i.Kind,
                MetricCode = i.MetricCode, Severity = i.Severity, EvidenceJson = i.EvidenceJson, Source = i.Source, SavingsMs = i.SavingsMs, SavingsBytes = i.SavingsBytes, DetectedAt = i.DetectedAt
            });
        }
        return Task.CompletedTask;
    }

    public Task<bool> TryAddRecommendationAsync(Guid organizationId, PerformanceRecommendationInsert r, DateTimeOffset now, CancellationToken ct = default)
    {
        if (!_fingerprints.Add(r.Fingerprint)) return Task.FromResult(false);
        Recommendations.Add(new PerformanceRecommendationRow
        {
            Id = Guid.NewGuid(), WebsiteId = r.WebsiteId, AuditId = r.AuditId, CrawlPageId = r.CrawlPageId, PageUrl = r.PageUrl, IssueId = r.IssueId, MetricCode = r.MetricCode, Category = r.Category, RuleCode = r.RuleCode,
            Title = r.Title, Description = r.Description, SuggestedAction = r.SuggestedAction, Priority = r.Priority, Effort = r.Effort, EstimatedSavingsMs = r.EstimatedSavingsMs,
            EstimatedSavingsBytes = r.EstimatedSavingsBytes, CreatedAt = now, UpdatedAt = now
        });
        return Task.FromResult(true);
    }

    public Task<bool> TrySetAiExplanationAsync(Guid organizationId, Guid recommendationId, string explanationJson, DateTimeOffset now, CancellationToken ct = default)
    {
        var rec = Recommendations.First(r => r.Id == recommendationId);
        if (rec.AiExplanationJson is not null) return Task.FromResult(false);
        rec.AiExplanationJson = explanationJson;
        return Task.FromResult(true);
    }

    public Task<PerformanceAuditRow?> GetAuditAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default) =>
        Task.FromResult(organizationId == _org && websiteId == _site ? Audits.FirstOrDefault(a => a.Id == auditId) : null);

    public Task<IReadOnlyList<PerformanceAuditRow>> ListAuditsAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PerformanceAuditRow>>(organizationId == _org && websiteId == _site ? Audits.AsEnumerable().Reverse().Take(take).ToList() : new List<PerformanceAuditRow>());

    public Task<PerformanceAuditRow?> GetLatestAuditAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        Task.FromResult(organizationId == _org && websiteId == _site ? Audits.LastOrDefault() : null);

    public Task<IReadOnlyList<PerformanceTargetStatusRow>> ListTargetStatusesAsync(Guid organizationId, Guid auditId, int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PerformanceTargetStatusRow>>(Targets.Where(t => t.AuditId == auditId)
            .Select(t => new PerformanceTargetStatusRow { CrawlPageId = t.CrawlPageId, PageUrl = t.PageUrl, Device = t.Device, Status = t.Status, ErrorCode = TargetErrors.GetValueOrDefault(t.Id) }).ToList());

    public Task<string?> GetTargetDiagnosticsAsync(Guid organizationId, Guid auditId, Guid crawlPageId, string device, CancellationToken ct = default) => Task.FromResult<string?>(null);

    public Task<(IReadOnlyList<PerformancePageListRow> Items, long Total)> ListPagesAsync(Guid organizationId, Guid websiteId, PerformancePageFilter filter, int offset, int take, CancellationToken ct = default) =>
        Task.FromResult<(IReadOnlyList<PerformancePageListRow>, long)>((Array.Empty<PerformancePageListRow>(), 0));

    public Task<IReadOnlyList<PerformanceMetricRow>> ListLatestMetricsForPageAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, Guid? auditId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PerformanceMetricRow>>(Metrics.Where(m => m.CrawlPageId == crawlPageId && (auditId is null || m.AuditId == auditId)).Select(m => new PerformanceMetricRow
        {
            Id = Guid.NewGuid(), AuditId = m.AuditId, CrawlPageId = m.CrawlPageId, PageUrl = m.PageUrl, MeasurementType = m.MeasurementType, Provider = m.Provider, ProviderVersion = m.ProviderVersion, Device = m.Device,
            MetricCode = m.MetricCode, MetricName = m.MetricName, MetricValue = m.MetricValue, MetricUnit = m.MetricUnit, Rating = m.Rating, MeasuredAt = m.MeasuredAt, TestConditions = m.TestConditions
        }).ToList());

    public Task<(IReadOnlyList<PerformanceMetricRow> Items, long Total)> ListMetricHistoryAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, PerformanceMetricFilter filter, int offset, int take, CancellationToken ct = default) =>
        Task.FromResult<(IReadOnlyList<PerformanceMetricRow>, long)>((Array.Empty<PerformanceMetricRow>(), 0));
    public Task<IReadOnlyList<PerformanceMetricSummaryRow>> ListMetricSummaryAsync(Guid organizationId, Guid websiteId, Guid? auditId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PerformanceMetricSummaryRow>>(Array.Empty<PerformanceMetricSummaryRow>());
    public Task<IReadOnlyList<PerformanceTrendRow>> ListScoreTrendAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PerformanceTrendRow>>(Array.Empty<PerformanceTrendRow>());
    /// <summary>Rows returned by the Core Web Vitals reads (the SQL aggregation itself is not simulated); the last filter received is kept for assertions.</summary>
    public readonly List<PerformanceCwvCardRow> CwvCards = new();
    public readonly List<PerformanceCwvTrendRow> CwvTrend = new();
    public PerformanceCwvFilter? LastCwvFilter;

    public Task<IReadOnlyList<PerformanceCwvCardRow>> ListCwvCardsAsync(Guid organizationId, Guid websiteId, PerformanceCwvFilter filter, CancellationToken ct = default)
    {
        LastCwvFilter = filter;
        return Task.FromResult<IReadOnlyList<PerformanceCwvCardRow>>(CwvCards.ToList());
    }

    public Task<IReadOnlyList<PerformanceCwvTrendRow>> ListCwvTrendAsync(Guid organizationId, Guid websiteId, PerformanceCwvFilter filter, int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PerformanceCwvTrendRow>>(CwvTrend.ToList());

    public Task<int> CountPagesMeasuredAsync(Guid organizationId, Guid websiteId, Guid? auditId, CancellationToken ct = default) => Task.FromResult(Metrics.Select(m => m.CrawlPageId).Distinct().Count());
    public Task<DateTimeOffset?> GetLastMeasuredAtAsync(Guid organizationId, Guid websiteId, Guid? crawlPageId, Guid? auditId, CancellationToken ct = default) => Task.FromResult<DateTimeOffset?>(Metrics.Count == 0 ? null : Metrics.Max(m => m.MeasuredAt));

    public Task<(IReadOnlyList<PerformanceIssueRow> Items, long Total)> ListIssuesAsync(Guid organizationId, Guid websiteId, Guid? crawlPageId, Guid? auditId, int offset, int take, CancellationToken ct = default) =>
        Task.FromResult<(IReadOnlyList<PerformanceIssueRow>, long)>((Issues, Issues.Count));

    public Task<IReadOnlyList<PerformanceIssueRow>> ListAuditIssuesAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid? crawlPageId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PerformanceIssueRow>>(Issues.Where(i => i.AuditId == auditId && (crawlPageId is null || i.CrawlPageId == crawlPageId))
            .OrderByDescending(i => i.SavingsMs ?? 0).ToList());

    public Task<int> CountIssuesAsync(Guid organizationId, Guid websiteId, Guid? crawlPageId, Guid? auditId, CancellationToken ct = default) => Task.FromResult(Issues.Count);

    public Task<(IReadOnlyList<PerformanceRecommendationRow> Items, long Total)> ListRecommendationsAsync(Guid organizationId, Guid websiteId, PerformanceRecommendationFilter filter, int offset, int take, CancellationToken ct = default) =>
        Task.FromResult<(IReadOnlyList<PerformanceRecommendationRow>, long)>((Recommendations, Recommendations.Count));

    public Task<PerformanceRecommendationRow?> GetRecommendationAsync(Guid organizationId, Guid websiteId, Guid recommendationId, CancellationToken ct = default) =>
        Task.FromResult(organizationId == _org && websiteId == _site ? Recommendations.FirstOrDefault(r => r.Id == recommendationId) : null);

    public Task<int> CountRecommendationsAsync(Guid organizationId, Guid websiteId, Guid? crawlPageId, Guid? auditId, CancellationToken ct = default) => Task.FromResult(Recommendations.Count);
}
