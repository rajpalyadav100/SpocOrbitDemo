using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.AuditNotifications;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Notifications;
using SpocOrbit.Platform.Application.Models.Organizations;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Entities.Identity;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>
/// DG-ON-018: crawl completion email report — final-state trigger, scheduled/manual opt-in, waiting for the post-crawl run, outcome
/// mapping, admin-only failure reports, tenant isolation, one email per recipient and job, provider failure recorded (not thrown),
/// no duplicate one-line notice, and an escaped template that never fabricates metrics. In-memory fakes, no DB or mail provider.
/// </summary>
public sealed class CrawlReportNotificationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 21, 10, 0, 0, TimeSpan.Zero);

    private readonly Guid _org = Guid.NewGuid();
    private readonly Guid _site = Guid.NewGuid();
    private readonly Guid _admin = Guid.NewGuid();
    private readonly Guid _member = Guid.NewGuid();
    private readonly FakePrefs _prefs = new();
    private readonly FakeDeliveries _deliveries = new();
    private readonly FakeEmail _email = new();
    private readonly FakePostRuns _postRuns = new();
    private readonly FakeMembers _members;

    public CrawlReportNotificationTests()
    {
        _members = new FakeMembers(
            new MemberRow { UserId = _admin, Email = "admin@example.com", DisplayName = "Ada Admin", Role = (int)OrganizationRole.Admin },
            new MemberRow { UserId = _member, Email = "member@example.com", DisplayName = "Max Member", Role = (int)OrganizationRole.Member });
    }

    private CrawlJobRow Job(CrawlJobStatus status = CrawlJobStatus.Completed, Guid? scheduleId = null, string? stopReason = nameof(CrawlStopReason.Completed)) => new()
    {
        Id = Guid.NewGuid(), OrganizationId = _org, WebsiteId = _site, Status = (int)status, ScheduleId = scheduleId, StopReason = stopReason,
        RequestedAt = Now, StartedAt = Now, CompletedAt = Now.AddMinutes(5), PagesDiscovered = 12, PagesCrawled = 10, UrlsFound = 12, UrlsDuplicate = 2
    };

    private bool _emailIncluded = true;

    private AuditNotificationService Service(params CrawlJobRow[] jobs) =>
        new(_prefs, _deliveries, _members, new FakeWebsiteRepo(_org, _site), new FakeCrawlJobs(jobs), _email, new FixedClock(),
            NullLogger<AuditNotificationService>.Instance, _postRuns, new OnPageReportExportOptions { FrontendUrl = "https://app.example.com/" },
            new EmailOptions(), new FakeEntitlements(_emailIncluded));

    private void OptIn(Guid user, bool manual = true, bool scheduled = false) =>
        _prefs.Rows[user] = new AuditNotificationPreferenceRow { ReportOnManualCompletion = manual, ReportOnScheduledCompletion = scheduled };

    // ---------------- trigger and preferences ----------------

    [Fact]
    public async Task NotifyCrawlReport_PlanWithoutNotificationEmails_SendsAndReservesNothing()
    {
        // PLAN-FREE-001: Free has no email_notifications feature, so an opted-in member still gets no email.
        OptIn(_member);
        _emailIncluded = false;
        var job = Job();

        await Service(job).NotifyCrawlReportAsync(_org, _site, job.Id);

        _email.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task NotifyCrawlReport_CompletedManualCrawlOptedIn_SendsOneReportWithLink_AndARepeatIsDeduped()
    {
        OptIn(_member);
        var job = Job();
        var svc = Service(job);

        await svc.NotifyCrawlReportAsync(_org, _site, job.Id);
        await svc.NotifyCrawlReportAsync(_org, _site, job.Id);

        var mail = _email.Sent.Should().ContainSingle().Subject;
        mail.ToEmail.Should().Be("member@example.com");
        mail.Subject.Should().Be("Crawl completed: Example");
        mail.HtmlBody.Should().Contain($"https://app.example.com/on-page-seo/crawl-discovery?websiteId={_site}").And.Contain("View Crawl Report");
        mail.TextBody.Should().Contain("Manual crawl");
        _deliveries.Reserved.Should().ContainSingle().Which.Key.Should().Be($"CrawlReport:{job.Id}");
        _deliveries.Delivered.Should().HaveCount(1);
    }

    [Fact]
    public async Task NotifyCrawlReport_ScheduledCrawl_RespectsTheScheduledToggleIndependently_AndDefaultsSendNothing()
    {
        OptIn(_member, manual: true, scheduled: false); // admin has no row: defaults are off
        var job = Job(scheduleId: Guid.NewGuid());

        await Service(job).NotifyCrawlReportAsync(_org, _site, job.Id);

        _email.Sent.Should().BeEmpty();
        _deliveries.Reserved.Should().BeEmpty();
    }

    [Theory]
    [InlineData(CrawlJobStatus.Pending)]
    [InlineData(CrawlJobStatus.Running)]
    [InlineData(CrawlJobStatus.Cancelled)]
    public async Task NotifyCrawlReport_JobNotFinal_SendsNothing(CrawlJobStatus status)
    {
        OptIn(_member);
        var job = Job(status);

        await Service(job).NotifyCrawlReportAsync(_org, _site, job.Id);

        _email.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task NotifyCrawlReport_WaitsForThePostCrawlRun_ThenReportsEachSelectedModulesActualResults()
    {
        OptIn(_member);
        var job = Job();
        SeedPostRun(job);
        var svc = Service(job);

        await svc.NotifyCrawlReportAsync(_org, _site, job.Id);
        _email.Sent.Should().BeEmpty();

        _postRuns.Row!.Stage = PostCrawlStages.Done;
        _postRuns.Row.Status = PostCrawlStatuses.Completed;
        await svc.NotifyCrawlReportAsync(_org, _site, job.Id);

        var text = _email.Sent.Should().ContainSingle().Subject.TextBody;
        text.Should().Contain($"{Name(PostCrawlModules.Metadata)}: Completed - 44 pages analysed · 6 metadata issues, 2 heading issues")
            .And.Contain($"{Name(PostCrawlModules.ContentQuality)}: Still processing")
            .And.Contain($"{Name(PostCrawlModules.Sitemaps)}: Skipped - No sitemap.")
            .And.Contain($"{Name(PostCrawlModules.Recommendations)}: Not run");
    }

    [Fact]
    public async Task NotifyJobFinished_WithSelectedModules_WaitsForThePostCrawlRun_ThenSendsOneEmailWithModuleResults()
    {
        var job = Job();
        SeedPostRun(job);
        var svc = Service(job);

        await svc.NotifyJobFinishedAsync(_org, _site, job.Id); // crawl just finished: modules still running
        _email.Sent.Should().BeEmpty();

        _postRuns.Row!.Stage = PostCrawlStages.Done;
        _postRuns.Row.Status = PostCrawlStatuses.Completed;
        await svc.NotifyJobFinishedAsync(_org, _site, job.Id); // post-crawl worker: run is Done

        _email.Sent.Should().HaveCount(2); // admin + member, one email each
        _email.Sent[0].HtmlBody.Should().Contain("Audit modules").And.Contain("6 metadata issues, 2 heading issues");
    }

    /// <summary>Metadata completed with results, Content queued and still processing, Sitemaps declined, Recommendations never started.</summary>
    private void SeedPostRun(CrawlJobRow job)
    {
        _postRuns.Row = new PostCrawlRunRow
        {
            OrganizationId = _org, WebsiteId = _site, CrawlJobId = job.Id, Stage = PostCrawlStages.WaitingForAnalyses, Status = PostCrawlStatuses.Pending,
            ModulesJson = "[\"Metadata\",\"ContentQuality\",\"Sitemaps\",\"Recommendations\"]",
            ResultsJson = "[{\"module\":\"Metadata\",\"outcome\":\"Started\"},{\"module\":\"ContentQuality\",\"outcome\":\"Started\"}," +
                          "{\"module\":\"Sitemaps\",\"outcome\":\"Skipped\",\"message\":\"No sitemap.\"}]"
        };
        _prefs.ModuleResults.Add(new CrawlModuleResultRow { Module = PostCrawlModules.Metadata, Status = "Completed", PagesAnalyzed = 44, Issues = 8, Extra1 = 6, Extra2 = 2 });
        _prefs.ModuleResults.Add(new CrawlModuleResultRow { Module = PostCrawlModules.ContentQuality, Status = "Running" });
    }

    [Fact]
    public async Task NotifyCrawlReport_FailedCrawl_GoesToOptedInAdministratorsOnly()
    {
        OptIn(_member);
        OptIn(_admin);
        var job = Job(CrawlJobStatus.Failed, stopReason: null);

        await Service(job).NotifyCrawlReportAsync(_org, _site, job.Id);

        var mail = _email.Sent.Should().ContainSingle().Subject;
        mail.ToEmail.Should().Be("admin@example.com");
        mail.Subject.Should().StartWith("Crawl failed");
    }

    [Fact]
    public async Task NotifyCrawlReport_AnotherOrganizationsJob_SendsNothing()
    {
        OptIn(_member);
        var job = Job();

        await Service(job).NotifyCrawlReportAsync(Guid.NewGuid(), _site, job.Id);

        _email.Sent.Should().BeEmpty();
        _deliveries.Reserved.Should().BeEmpty();
    }

    [Fact]
    public async Task NotifyCrawlReport_ProviderFailure_IsRecordedAsFailed_AndNotThrown()
    {
        OptIn(_member);
        _email.Fail = true;
        var job = Job();

        var act = () => Service(job).NotifyCrawlReportAsync(_org, _site, job.Id);

        await act.Should().NotThrowAsync();
        _deliveries.Failed.Should().HaveCount(1);
        _deliveries.Delivered.Should().BeEmpty();
        job.Status.Should().Be((int)CrawlJobStatus.Completed);
    }

    [Fact]
    public async Task NotifyJobFinished_MemberReceivingTheReport_DoesNotAlsoGetTheOneLineCompletedNotice()
    {
        OptIn(_member);                                            // gets the report instead
        _prefs.Rows[_admin] = new AuditNotificationPreferenceRow(); // no report: keeps the existing notice
        var job = Job();

        await Service(job).NotifyJobFinishedAsync(_org, _site, job.Id);

        _email.Sent.Select(m => m.ToEmail).Should().Equal("admin@example.com");
    }

    [Fact]
    public async Task NotifyJobFinished_SeveralEventsForOneCrawl_SendOneBrandedEmailPerMember_AndNeverTwice()
    {
        _prefs.Counts = new LifecycleCountsRow { NewIssues = 3, ResolvedIssues = 1 };
        var job = Job(stopReason: nameof(CrawlStopReason.PageLimitReached));
        job.PagesFailed = 2; // partial + new issues + resolved issues + plan limit: four events, one email each
        var svc = Service(job);

        await svc.NotifyJobFinishedAsync(_org, _site, job.Id);
        await svc.NotifyJobFinishedAsync(_org, _site, job.Id);

        _email.Sent.Select(m => m.ToEmail).Should().BeEquivalentTo(new[] { "admin@example.com", "member@example.com" });
        var mail = _email.Sent[0];
        mail.Subject.Should().Be("Crawl stopped at your plan's page limit: Example");
        mail.HtmlBody.Should().Contain(CrawlReportEmailTemplate.Tagline).And.Contain("View Crawl Report");
        mail.TextBody.Should().Contain("Changes since the previous crawl: 3 new, 1 resolved, 0 regressed").And.Contain("Failed pages: 2");
    }

    // ---------------- outcome mapping ----------------

    [Theory]
    [InlineData(CrawlJobStatus.Completed, "Completed", 0, null, CrawlReportOutcome.Completed)]
    [InlineData(CrawlJobStatus.Completed, "Completed", 3, null, CrawlReportOutcome.Partial)]
    [InlineData(CrawlJobStatus.Completed, "Completed", 0, PostCrawlStatuses.CompletedWithErrors, CrawlReportOutcome.Partial)]
    [InlineData(CrawlJobStatus.Completed, "PageLimitReached", 0, null, CrawlReportOutcome.StoppedAtPlanLimit)]
    [InlineData(CrawlJobStatus.Completed, "TimeLimit", 0, null, CrawlReportOutcome.Stopped)]
    [InlineData(CrawlJobStatus.Failed, null, 0, null, CrawlReportOutcome.Failed)]
    public void ResolveReportOutcome_MapsThePersistedFinalState(CrawlJobStatus status, string? stopReason, int failedPages, string? postRunStatus,
        CrawlReportOutcome expected)
    {
        var job = Job(status, stopReason: stopReason);
        job.PagesFailed = failedPages;
        var postRun = postRunStatus is null ? null : new PostCrawlRunRow { Stage = PostCrawlStages.Done, Status = postRunStatus };

        AuditNotificationService.ResolveReportOutcome(job, postRun).Should().Be(expected);
    }

    // ---------------- template ----------------

    [Fact]
    public void Template_EscapesDynamicValues_AndShowsUnrecordedMetricsAsUnavailable_WithoutAScoreSection()
    {
        var model = new CrawlReportModel("<b>Shop</b>", "https://shop.example/?a=1&b=2", Guid.NewGuid(), true, CrawlReportOutcome.Completed,
            Now, Now.AddMinutes(3), 5, null, 5, 0, null, null, null, null, Array.Empty<CrawlReportModuleLine>(),
            "https://app.example.com/on-page-seo/crawl-discovery?websiteId=x", null);

        var (subject, html, text) = CrawlReportEmailTemplate.Build(model, "https://app.example.com", null);

        subject.Should().Be("Crawl completed: <b>Shop</b>");
        html.Should().Contain("&lt;b&gt;Shop&lt;/b&gt;").And.NotContain("<b>Shop</b>").And.Contain("a=1&amp;b=2");
        html.Should().Contain("https://app.example.com/brand/spocorbit-logo.png").And.Contain(CrawlReportEmailTemplate.Tagline);
        text.Should().Contain("Unique eligible URLs: Unavailable").And.Contain("Duplicate URLs: Unavailable").And.Contain("Scheduled crawl");
        text.Should().NotContain("SEO health score").And.NotContain("Issues detected").And.NotContain("Top issues"); // GAP-16: no top issues, no section
    }

    // ---------------- GAP-16: top issues ----------------

    [Fact]
    public async Task NotifyCrawlReport_SnapshotHasIssues_EmailListsTopIssuesInOrderWithTitleSeverityAndPages()
    {
        OptIn(_member);
        _prefs.TopIssues.Add(new CrawlReportTopIssueRow { RuleCode = "SEO_TITLE_MISSING", Severity = 2, AffectedPages = 12, Occurrences = 12 });
        _prefs.TopIssues.Add(new CrawlReportTopIssueRow { RuleCode = "CONTENT-001", Severity = 1, AffectedPages = 1, Occurrences = 1 });
        _prefs.TopIssues.Add(new CrawlReportTopIssueRow { RuleCode = "SEO_ROBOTS_MISSING", Severity = 0, AffectedPages = 0, Occurrences = 1 });
        var job = Job();

        await Service(job).NotifyCrawlReportAsync(_org, _site, job.Id);

        var mail = _email.Sent.Should().ContainSingle().Subject;
        mail.TextBody.Should().Contain("Top issues\n1. Title missing (High) - 12 pages\n2. Thin Content (Medium) - 1 page\n3. Robots missing (Low) - Site-wide\n");
        mail.HtmlBody.Should().Contain("Top issues").And.Contain("Title missing");
    }

    [Fact]
    public async Task NotifyCrawlReport_FailedCrawl_DoesNotReadOrShowTopIssues()
    {
        OptIn(_admin);
        _prefs.TopIssues.Add(new CrawlReportTopIssueRow { RuleCode = "SEO_TITLE_MISSING", Severity = 2, AffectedPages = 3, Occurrences = 3 });
        var job = Job(CrawlJobStatus.Failed, stopReason: null);

        await Service(job).NotifyCrawlReportAsync(_org, _site, job.Id);

        _email.Sent.Should().ContainSingle().Subject.TextBody.Should().NotContain("Top issues");
        _prefs.TopIssuesRead.Should().BeFalse();
    }

    private static string Name(string code) => PostCrawlModules.Registry.First(d => d.Code == code).Name;

    // ---------------- fakes ----------------

    private sealed class FixedClock : IClock { public DateTimeOffset UtcNow => Now; }

    private sealed class FakeEmail : IEmailSender
    {
        public bool Fail;
        public readonly List<EmailMessage> Sent = new();
        public Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken ct = default)
        {
            if (Fail) return Task.FromResult(new EmailSendResult(false, null, "provider down"));
            Sent.Add(message);
            return Task.FromResult(new EmailSendResult(true, "msg-1", null));
        }
    }

    /// <summary>Per-user preferences (a missing row returns the defaults, as the repository does) and no snapshot.</summary>
    private sealed class FakePrefs : IAuditNotificationRepository
    {
        public readonly Dictionary<Guid, AuditNotificationPreferenceRow> Rows = new();
        public LifecycleCountsRow Counts = new();
        public Task<AuditNotificationPreferenceRow> GetPreferencesAsync(Guid organizationId, Guid userId, CancellationToken ct = default) =>
            Task.FromResult(Rows.TryGetValue(userId, out var p) ? p : new AuditNotificationPreferenceRow());
        public Task<LifecycleCountsRow> GetJobLifecycleCountsAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default) =>
            Task.FromResult(Counts);
        public Task<CrawlReportSummaryRow?> GetJobReportSummaryAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
            Task.FromResult<CrawlReportSummaryRow?>(null);
        public readonly List<CrawlModuleResultRow> ModuleResults = new();
        public Task<IReadOnlyList<CrawlModuleResultRow>> GetJobModuleResultsAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CrawlModuleResultRow>>(ModuleResults);
        /// <summary>GAP-16: the snapshot's grouped issue rows, already in repository order; records whether they were read.</summary>
        public readonly List<CrawlReportTopIssueRow> TopIssues = new();
        public bool TopIssuesRead;
        public Task<IReadOnlyList<CrawlReportTopIssueRow>> GetJobTopIssuesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int limit, CancellationToken ct = default)
        {
            TopIssuesRead = true;
            return Task.FromResult<IReadOnlyList<CrawlReportTopIssueRow>>(TopIssues.Take(limit).ToList());
        }
        public Task<AuditNotificationPreferenceRow> UpsertPreferencesAsync(Guid organizationId, Guid userId, AuditNotificationPreferenceRow preferences, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<RetryableDeliveryRow>> ListRetryableAsync(int maxAttempts, DateTimeOffset failedBefore, int limit, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> TryBeginRetryAsync(Guid deliveryId, int expectedAttempt, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<RowPage<AuditNotificationHistoryRow>> ListHistoryAsync(Guid organizationId, Guid? websiteId, string? status, int page, int pageSize, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakePostRuns : IPostCrawlRunRepository
    {
        public PostCrawlRunRow? Row;
        public Task<PostCrawlRunRow?> GetByJobAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default) =>
            Task.FromResult(Row is not null && Row.OrganizationId == organizationId && Row.CrawlJobId == crawlJobId ? Row : null);
        public Task<bool> TryCreateAsync(PostCrawlRunRow run, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<PostCrawlRunRow?> ClaimNextDueAsync(DateTimeOffset now, DateTimeOffset leaseUntil, CancellationToken ct = default) => throw new NotSupportedException();
        public Task SaveAsync(Guid id, string stage, string status, string? resultsJson, int attemptCount, DateTimeOffset nextAttemptAt, DateTimeOffset? completedAt, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> CountActiveModuleRunsAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default) => throw new NotSupportedException();
    }

    /// <summary>Delivery records with the SQL contract that matters here: one reservation per (user, dedupe key).</summary>
    private sealed class FakeDeliveries : IReportingRepository
    {
        public readonly List<(Guid User, string Key)> Reserved = new();
        public readonly List<Guid> Delivered = new();
        public readonly List<Guid> Failed = new();

        public Task<Guid?> TryReserveDeliveryAsync(Guid organizationId, Guid websiteId, Guid userId, ReportDeliveryType type, string dedupKey, Guid? weeklyReportId, Guid? comparisonId, CancellationToken ct = default)
        {
            if (Reserved.Contains((userId, dedupKey))) return Task.FromResult<Guid?>(null);
            Reserved.Add((userId, dedupKey));
            return Task.FromResult<Guid?>(Guid.NewGuid());
        }
        public Task MarkDeliveredAsync(Guid deliveryId, string? providerMessageId, CancellationToken ct = default) { Delivered.Add(deliveryId); return Task.CompletedTask; }
        public Task MarkFailedAsync(Guid deliveryId, string error, CancellationToken ct = default) { Failed.Add(deliveryId); return Task.CompletedTask; }

        public Task<WeeklyReportRow?> GetLastReportAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<WeeklyReportRow> SaveReportAsync(Guid organizationId, Guid websiteId, Guid? comparisonId, DateTimeOffset periodStart, DateTimeOffset periodEnd, int newCount, int resolvedCount,
            int regressedCount, int unchangedCount, bool hasCriticalIssues, string summary, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<WeeklyReportRow>> ListReportsAsync(Guid organizationId, Guid websiteId, int limit, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<WeeklyReportRow?> GetReportByIdAsync(Guid organizationId, Guid reportId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<DeliveryStatusDto>> ListDeliveriesForReportAsync(Guid organizationId, Guid weeklyReportId, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakeMembers : IOrganizationRepository
    {
        private readonly MemberRow[] _members;
        public FakeMembers(params MemberRow[] members) => _members = members;
        public Task<IReadOnlyList<MemberRow>> GetMembersAsync(Guid organizationId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<MemberRow>>(_members);

        public Task AddAsync(Organization organization, CancellationToken ct = default) => throw new NotSupportedException();
        public Task AddMemberAsync(OrganizationUser membership, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Organization?> GetByIdAsync(Guid id, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<OrganizationListRow>> ListForUserAsync(Guid userId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int?> GetMemberRoleAsync(Guid organizationId, Guid userId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateMemberRoleAsync(Guid organizationId, Guid userId, int role, CancellationToken ct = default) => throw new NotSupportedException();
        public Task RemoveMemberAsync(Guid organizationId, Guid userId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> CountByRoleAsync(Guid organizationId, int role, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
