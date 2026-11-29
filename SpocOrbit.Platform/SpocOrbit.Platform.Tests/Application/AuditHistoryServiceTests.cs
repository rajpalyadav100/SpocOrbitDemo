using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Entities.Websites;
using SpocOrbit.Platform.Domain.Exceptions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-013 F1.4/F1.6: tenant/website-scoped comparison with no duplicates, and review status kept apart from the lifecycle classification.
/// GAP-18: the unified issue status workflow (validation, tenant scope, GAP-10 Fixed rule, finding mirror mapping, idempotent repeat).</summary>
public sealed class AuditHistoryServiceTests
{
    private static readonly Guid Org = Guid.NewGuid();
    private static readonly Guid Site = Guid.NewGuid();
    private static readonly Guid User = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);

    private static SnapshotRow Snapshot(Guid website, int daysAgo) => new()
    {
        Id = Guid.NewGuid(), OrganizationId = Org, WebsiteId = website, CrawlJobId = Guid.NewGuid(), RuleSetVersion = "1.0.0",
        SnapshotCreatedAt = Now.AddDays(-daysAgo)
    };

    private static (AuditHistoryService svc, FakeHistory history, FakeSnapshots snapshots) Build() => Build(new FakeIssueStatusRepo());

    private static (AuditHistoryService svc, FakeHistory history, FakeSnapshots snapshots) Build(FakeIssueStatusRepo issueStatus)
    {
        var history = new FakeHistory();
        var snapshots = new FakeSnapshots();
        return (new AuditHistoryService(history, snapshots, new FakeWebsites(), issueStatus, new FixedClock(), NullLogger<AuditHistoryService>.Instance),
            history, snapshots);
    }

    [Fact]
    public async Task Compare_SnapshotNotVisibleToTenant_ThrowsNotFound()
    {
        var (svc, history, _) = Build();
        var mine = Snapshot(Site, 2);
        history.Snapshots[mine.Id] = mine;

        var act = () => svc.CompareAsync(Org, User, Site, mine.Id, Guid.NewGuid()); // the other id is another tenant's (or missing)

        await act.Should().ThrowAsync<NotFoundException>();
        history.Saved.Should().BeEmpty();
    }

    [Fact]
    public async Task Compare_SnapshotsOfDifferentWebsites_IsRejected()
    {
        var (svc, history, _) = Build();
        var a = Snapshot(Site, 2);
        var b = Snapshot(Guid.NewGuid(), 1);
        history.Snapshots[a.Id] = a;
        history.Snapshots[b.Id] = b;

        var act = () => svc.CompareAsync(Org, User, Site, a.Id, b.Id);

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task Compare_NewPair_IsStoredOnceAndARepeatReturnsTheStoredComparison()
    {
        var (svc, history, _) = Build();
        var a = Snapshot(Site, 2);
        var b = Snapshot(Site, 1);
        history.Snapshots[a.Id] = a;
        history.Snapshots[b.Id] = b;

        var first = await svc.CompareAsync(Org, User, Site, a.Id, b.Id);
        var second = await svc.CompareAsync(Org, User, Site, a.Id, b.Id);

        history.Saved.Should().ContainSingle("the pair is persisted once");
        second.Id.Should().Be(first.Id);
        first.Comparison.FromSnapshotId.Should().Be(a.Id);
        first.Comparison.ToSnapshotId.Should().Be(b.Id);
    }

    [Fact]
    public async Task Compare_SnapshotsGivenNewestFirst_AreStoredOldestFirst()
    {
        var (svc, history, _) = Build();
        var older = Snapshot(Site, 2);
        var newer = Snapshot(Site, 1);
        history.Snapshots[older.Id] = older;
        history.Snapshots[newer.Id] = newer;

        var result = await svc.CompareAsync(Org, User, Site, newer.Id, older.Id);
        var repeat = await svc.CompareAsync(Org, User, Site, older.Id, newer.Id);

        result.Comparison.FromSnapshotId.Should().Be(older.Id);
        result.Comparison.ToSnapshotId.Should().Be(newer.Id);
        repeat.Id.Should().Be(result.Id);
        history.Saved.Should().ContainSingle("both orders resolve to the same stored pair");
    }

    [Fact]
    public async Task UpdateReviewStatus_ChangesOnlyTheReviewDecision_ThroughTheUnifiedWorkflowWithTheActor()
    {
        var issueStatus = new FakeIssueStatusRepo { Counts = new IssueStatusTargetCountsRow { OpenFindings = 1, Issues = 1 } };
        var (svc, history, _) = Build(issueStatus);
        var findingId = Guid.NewGuid();
        history.States[findingId] = new LifecycleStateRow
        {
            WebsiteId = Site, Fingerprint = "fp1", FindingId = findingId, RuleCode = "RULE", Classification = "Regressed", ReviewStatus = "None"
        };

        var item = await svc.UpdateReviewStatusAsync(Org, User, Site, findingId, "Accepted");

        item.Classification.Should().Be("Regressed");
        item.ReviewStatus.Should().Be("Accepted");
        issueStatus.Applied.Should().ContainSingle().Which.Should().Be((IssueStatusTarget.ForFinding(findingId), "Accepted", 0, User));
    }

    [Fact]
    public async Task UpdateReviewStatus_SameStatusAgainOrLegacyNoneAsOpen_IsIdempotent()
    {
        var issueStatus = new FakeIssueStatusRepo { Counts = new IssueStatusTargetCountsRow { OpenFindings = 1, Issues = 1 } };
        var (svc, history, _) = Build(issueStatus);
        var findingId = Guid.NewGuid();
        history.States[findingId] = new LifecycleStateRow { WebsiteId = Site, Fingerprint = "fp1", FindingId = findingId, RuleCode = "RULE", ReviewStatus = "None" };

        var item = await svc.UpdateReviewStatusAsync(Org, User, Site, findingId, "Open");

        item.ReviewStatus.Should().Be("Open", "the legacy None reads as Open");
        issueStatus.Applied.Should().BeEmpty();
    }

    [Fact]
    public async Task SetIssueStatus_RuleIgnored_IsAppliedRuleWideAndMirroredToFindingsAsIgnored()
    {
        var issueStatus = new FakeIssueStatusRepo { Counts = new IssueStatusTargetCountsRow { OpenFindings = 2, IgnoredFindings = 1, Issues = 3 } };
        var (svc, _, _) = Build(issueStatus);

        var result = await svc.SetIssueStatusAsync(Org, User, Site, IssueStatusTarget.ForRule("SD-007"), "ignored");

        result.Status.Should().Be("Ignored");
        result.Findings.Should().Be(3);
        issueStatus.Applied.Should().ContainSingle().Which.Should().Be((IssueStatusTarget.ForRule("SD-007"), "Ignored", 2, User));
    }

    [Theory]
    [InlineData("InReview")]
    [InlineData("Accepted")]
    [InlineData("Fixed")]
    public async Task SetIssueStatus_NonIgnoredStatus_KeepsTheFindingOpen(string status)
    {
        var issueStatus = new FakeIssueStatusRepo { Counts = new IssueStatusTargetCountsRow { OpenFindings = 1, Issues = 1 } };
        var (svc, _, _) = Build(issueStatus);

        await svc.SetIssueStatusAsync(Org, User, Site, IssueStatusTarget.ForRule("LINK-001"), status);

        issueStatus.Applied.Should().ContainSingle().Which.FindingStatus.Should().Be(0, "only Ignored maps to seo_findings.status 2; Resolved is never written");
    }

    [Theory]
    [InlineData("Resolved")]
    [InlineData("IgnoredThisRun")]
    [InlineData("Unknown")]
    public async Task SetIssueStatus_NotAUnifiedStatus_IsRejected(string status)
    {
        var issueStatus = new FakeIssueStatusRepo { Counts = new IssueStatusTargetCountsRow { OpenFindings = 1, Issues = 1 } };
        var (svc, _, _) = Build(issueStatus);

        var act = () => svc.SetIssueStatusAsync(Org, User, Site, IssueStatusTarget.ForRule("LINK-001"), status);

        await act.Should().ThrowAsync<ValidationException>();
        issueStatus.Applied.Should().BeEmpty();
    }

    [Fact]
    public async Task SetIssueStatus_FindingNotInThisTenantOrWebsite_ThrowsNotFound()
    {
        var issueStatus = new FakeIssueStatusRepo(); // the repository filters organization and website: nothing matches
        var (svc, _, _) = Build(issueStatus);

        var act = () => svc.SetIssueStatusAsync(Org, User, Site, IssueStatusTarget.ForFinding(Guid.NewGuid()), "Ignored");

        await act.Should().ThrowAsync<NotFoundException>();
        issueStatus.Applied.Should().BeEmpty();
    }

    [Fact]
    public async Task SetIssueStatus_FixedOnAnIssueIgnoredWebsiteWide_ThrowsConflict()
    {
        var issueStatus = new FakeIssueStatusRepo { Counts = new IssueStatusTargetCountsRow { IgnoredFindings = 2, Issues = 2 } };
        var (svc, _, _) = Build(issueStatus);

        var act = () => svc.SetIssueStatusAsync(Org, User, Site, IssueStatusTarget.ForRule("LINK-001"), "Fixed");

        await act.Should().ThrowAsync<ConflictException>();
        issueStatus.Applied.Should().BeEmpty();
    }

    [Fact]
    public async Task UpdateReviewStatus_IssueOfAnotherWebsite_ThrowsNotFound()
    {
        var (svc, history, _) = Build();
        var findingId = Guid.NewGuid();
        history.States[findingId] = new LifecycleStateRow { WebsiteId = Guid.NewGuid(), Fingerprint = "fp1", FindingId = findingId };

        var act = () => svc.UpdateReviewStatusAsync(Org, User, Site, findingId, "Ignored");

        await act.Should().ThrowAsync<NotFoundException>();
    }

    private sealed class FixedClock : IClock { public DateTimeOffset UtcNow => Now; }

    private sealed class FakeIssueStatusRepo : IIssueStatusRepository
    {
        public IssueStatusTargetCountsRow Counts { get; init; } = new();
        public List<(IssueStatusTarget Target, string Status, int FindingStatus, Guid User)> Applied { get; } = new();

        public Task<IssueStatusTargetCountsRow> GetTargetCountsAsync(Guid o, Guid w, IssueStatusTarget target, CancellationToken ct = default) =>
            Task.FromResult(Counts);

        public Task<IssueStatusApplyRow> ApplyAsync(Guid o, Guid w, IssueStatusTarget target, string status, int findingStatus, Guid userId, DateTimeOffset now,
            CancellationToken ct = default)
        {
            Applied.Add((target, status, findingStatus, userId));
            return Task.FromResult(new IssueStatusApplyRow { Findings = Counts.OpenFindings + Counts.IgnoredFindings, Issues = Counts.Issues });
        }
    }

    // ---- Design gap 6: CSV downloads and lifecycle filters ----

    private static async Task<string> RenderAsync(AuditHistoryExportDto export)
    {
        using var ms = new MemoryStream();
        await export.WriteAsync(ms, CancellationToken.None);
        return System.Text.Encoding.UTF8.GetString(ms.ToArray());
    }

    [Fact]
    public async Task ExportSnapshot_WritesEveryStoredIssue_NeutralisesFormulas_AndIsScopedToTheWebsite()
    {
        var (svc, history, _) = Build();
        var snap = Snapshot(Site, 1);
        snap.SnapshotName = "Audit 12 Nov";
        history.Snapshots[snap.Id] = snap;
        for (var i = 0; i < 501; i++)
        {
            history.Issues.Add(new SnapshotIssueRow { RuleCode = "META-001", Severity = 2, Category = "Content", PageUrl = $"https://example.com/{i}", Fingerprint = $"f{i}" });
        }
        history.Issues[0].Description = "=HYPERLINK(\"x\")";

        var export = await svc.ExportSnapshotAsync(Org, Site, snap.Id);
        var lines = (await RenderAsync(export)).TrimEnd().Split('\n');

        export.FileName.Should().Be("audit-snapshot-Audit-12-Nov.csv");
        lines[0].Should().StartWith("Rule,Rule version,Category,Severity");
        lines.Should().HaveCount(502, "the header plus every issue, across export pages");
        lines[1].Should().Contain("High").And.Contain("\"'=HYPERLINK(\"\"x\"\")\"");
        await svc.Invoking(s => s.ExportSnapshotAsync(Org, Guid.NewGuid(), snap.Id)).Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task ExportHistory_UsesTheListFilters_AndWritesOneLinePerSnapshot()
    {
        var (svc, history, _) = Build();
        var a = Snapshot(Site, 1);
        var b = Snapshot(Site, 2);
        history.Snapshots[a.Id] = a;
        history.Snapshots[b.Id] = b;
        var filter = new AuditHistoryFilter(1, 10, "blog", "Completed", null, null, null, "created", "desc");

        var csv = await RenderAsync(await svc.ExportHistoryAsync(Org, Site, filter));

        csv.TrimEnd().Split('\n').Should().HaveCount(3);
        history.HistoryFilters.Should().OnlyContain(f => f.Search == "blog" && f.Status == "Completed" && f.SortBy == "created");
    }

    [Fact]
    public async Task ListLifecycle_PassesTheNewFilters_AndLabelsSeverityAndCategory()
    {
        var (svc, history, _) = Build();
        history.Lifecycle.Add(new LifecycleStateRow { FindingId = Guid.NewGuid(), RuleCode = "LINK-001", Classification = "New", Severity = 2, Category = 2 });
        history.Lifecycle.Add(new LifecycleStateRow { FindingId = Guid.NewGuid(), RuleCode = "OLD", Classification = "New" });
        var filter = new LifecycleFilter(1, 25, null, null, null, "High", "Links", Now.AddDays(-7), Now, "severity", "asc");

        var page = await svc.ListLifecycleAsync(Org, Site, filter);

        history.LastLifecycleFilter.Should().Be(filter);
        page.Items[0].Severity.Should().Be("High");
        page.Items[0].Category.Should().Be("Links");
        page.Items[1].Severity.Should().BeNull("a state without a current finding has no severity");
    }

    [Fact]
    public void LifecycleValidator_RejectsUnknownSortSeverityCategoryAndReversedRange()
    {
        var v = new SpocOrbit.Platform.Application.Queries.ListIssueLifecycle.ListIssueLifecycleRequestValidator();
        var ok = new SpocOrbit.Platform.Application.Queries.ListIssueLifecycle.ListIssueLifecycleRequest
        {
            WebsiteId = Site, Severity = "High", Category = "Links", SortBy = "firstDetected", SortDirection = "asc", From = Now.AddDays(-1), To = Now
        };
        v.Validate(ok).IsValid.Should().BeTrue();
        v.Validate(new SpocOrbit.Platform.Application.Queries.ListIssueLifecycle.ListIssueLifecycleRequest { WebsiteId = Site, SortBy = "page_url; DROP" }).IsValid.Should().BeFalse();
        v.Validate(new SpocOrbit.Platform.Application.Queries.ListIssueLifecycle.ListIssueLifecycleRequest { WebsiteId = Site, Severity = "Urgent" }).IsValid.Should().BeFalse();
        v.Validate(new SpocOrbit.Platform.Application.Queries.ListIssueLifecycle.ListIssueLifecycleRequest { WebsiteId = Site, Category = "Speed" }).IsValid.Should().BeFalse();
        v.Validate(new SpocOrbit.Platform.Application.Queries.ListIssueLifecycle.ListIssueLifecycleRequest { WebsiteId = Site, From = Now, To = Now.AddDays(-1) }).IsValid.Should().BeFalse();
    }

    private sealed class FakeSnapshots : IAuditSnapshotRepository
    {
        public List<LifecycleTransition> Saved { get; } = new();
        public Task SaveTransitionsAsync(Guid o, IReadOnlyList<LifecycleTransition> t, DateTimeOffset now, CancellationToken ct = default)
        {
            Saved.AddRange(t);
            return Task.CompletedTask;
        }
        public Task<Guid?> CreateSnapshotAsync(NewSnapshot s, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<LifecyclePresentIssue>> GetPresentIssuesAsync(Guid o, Guid s, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<LifecycleStateRow>> GetStatesForSnapshotAsync(Guid o, Guid w, Guid s, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<LifecycleStateRow>> GetResolvableAbsentStatesAsync(Guid o, Guid w, Guid s, Guid j, CancellationToken ct = default) => throw new NotSupportedException();
        public Task TouchPresentAsync(Guid o, Guid w, Guid s, Guid j, DateTimeOffset now, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakeHistory : IAuditHistoryRepository
    {
        public Dictionary<Guid, SnapshotRow> Snapshots { get; } = new();
        public Dictionary<Guid, LifecycleStateRow> States { get; } = new();
        public List<ComparisonRow> Saved { get; } = new();

        public Task<SnapshotRow?> GetSnapshotAsync(Guid o, Guid id, CancellationToken ct = default) =>
            Task.FromResult(Snapshots.TryGetValue(id, out var s) ? s : null);
        public Task<LifecycleStateRow?> GetStateByFindingAsync(Guid o, Guid findingId, CancellationToken ct = default) =>
            Task.FromResult(States.TryGetValue(findingId, out var s) ? s : null);
        public Task<ComparisonRow?> GetComparisonByPairAsync(Guid o, Guid from, Guid to, CancellationToken ct = default) =>
            Task.FromResult(Saved.FirstOrDefault(c => c.FromSnapshotId == from && c.ToSnapshotId == to));
        public Task<ComparisonRow> SaveComparisonAsync(Guid o, Guid? userId, AuditComparisonResult r, decimal? delta, string json, CancellationToken ct = default)
        {
            var row = new ComparisonRow
            {
                Id = Guid.NewGuid(), WebsiteId = r.WebsiteId, FromSnapshotId = r.FromSnapshotId, ToSnapshotId = r.ToSnapshotId, ResultJson = json,
                CreatedAt = Now
            };
            Saved.Add(row);
            return Task.FromResult(row);
        }
        public Task<IReadOnlyList<SnapshotIssueRow>> GetAllSnapshotIssuesAsync(Guid o, Guid id, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SnapshotIssueRow>>(Array.Empty<SnapshotIssueRow>());
        public Task<IReadOnlyList<SnapshotPageRow>> GetAllSnapshotPagesAsync(Guid o, Guid id, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SnapshotPageRow>>(Array.Empty<SnapshotPageRow>());
        public Task<IReadOnlyList<string>> GetPreviouslySeenFingerprintsAsync(Guid o, Guid w, Guid from, Guid to, DateTimeOffset at, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());

        // Design gap 6: in-memory paging for the CSV exports and the lifecycle list.
        public List<SnapshotIssueRow> Issues { get; } = new();
        public List<LifecycleStateRow> Lifecycle { get; } = new();
        public List<AuditHistoryFilter> HistoryFilters { get; } = new();
        public LifecycleFilter? LastLifecycleFilter { get; private set; }

        public Task<RowPage<SnapshotRow>> ListSnapshotsAsync(Guid o, Guid w, AuditHistoryFilter f, CancellationToken ct = default)
        {
            HistoryFilters.Add(f);
            var all = Snapshots.Values.Where(x => x.OrganizationId == o && x.WebsiteId == w).OrderByDescending(x => x.SnapshotCreatedAt).ToList();
            return Task.FromResult(new RowPage<SnapshotRow>(all.Skip((f.Page - 1) * f.PageSize).Take(f.PageSize).ToList(), all.Count));
        }
        public Task<RowPage<SnapshotIssueRow>> ListSnapshotIssuesAsync(Guid o, Guid id, SnapshotIssueFilter f, CancellationToken ct = default) =>
            Task.FromResult(new RowPage<SnapshotIssueRow>(Issues.Skip((f.Page - 1) * f.PageSize).Take(f.PageSize).ToList(), Issues.Count));
        public Task<RowPage<SnapshotPageRow>> ListSnapshotPagesAsync(Guid o, Guid id, int p, int s, string? q, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<RowPage<SnapshotRecommendationRow>> ListSnapshotRecommendationsAsync(Guid o, Guid id, int p, int s, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<LifecycleEventRow>> ListEventsForJobAsync(Guid o, Guid j, int l, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<RowPage<ComparisonRow>> ListComparisonsAsync(Guid o, Guid w, int p, int s, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ComparisonRow?> GetComparisonAsync(Guid o, Guid id, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<RowPage<LifecycleStateRow>> ListLifecycleAsync(Guid o, Guid w, LifecycleFilter f, CancellationToken ct = default)
        {
            LastLifecycleFilter = f;
            return Task.FromResult(new RowPage<LifecycleStateRow>(Lifecycle, Lifecycle.Count));
        }
        public Task<IReadOnlyList<LifecycleEventRow>> ListEventsForIssueAsync(Guid o, Guid w, string fp, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<AuditRunStatsRow> GetAuditRunStatsAsync(Guid o, Guid w, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<LifecycleCountsRow> GetLifecycleCountsAsync(Guid o, Guid w, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<TrendRow>> GetTrendAsync(Guid o, Guid w, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<DistributionRow>> GetLifecycleDistributionAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<SnapshotRow?> GetLatestSnapshotAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakeWebsites : IWebsiteRepository
    {
        public Task<WebsiteRow?> GetAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
            Task.FromResult<WebsiteRow?>(new WebsiteRow { Id = websiteId, OrganizationId = organizationId, Name = "example.com", Url = "https://example.com" });
        public Task AddAsync(Website website, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<WebsiteRow>> ListAsync(Guid o, bool a, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> UrlExistsAsync(Guid o, string u, Guid? e, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateAsync(Guid o, Guid w, string n, string u, int s, int v, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateVerificationStatusAsync(Guid o, Guid w, int v, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateRenderModeAsync(Guid o, Guid w, int r, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> CountActiveAsync(Guid o, CancellationToken ct = default) => throw new NotSupportedException();
        public Task DeleteAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
