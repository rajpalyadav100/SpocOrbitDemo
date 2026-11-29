using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.AuditNotifications;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>
/// DG-ON-XXX: automatic post-crawl analyses — scheduling with the website's selection, starting every selected analysis (one declining
/// never stops the others), and generating recommendations only after the queued analyses finished. In-memory fakes, no DB.
/// </summary>
public sealed class PostCrawlAnalysisServiceTests
{
    private static readonly Guid Org = Guid.NewGuid();
    private static readonly Guid Site = Guid.NewGuid();

    private sealed class Env
    {
        public readonly FakeRuns Runs = new();
        public readonly FakeCrawlConfigRepo Configs = new();
        public readonly FakeStarter Starter = new();
        public readonly Clock Clock = new() { UtcNow = new DateTimeOffset(2026, 11, 21, 10, 0, 0, TimeSpan.Zero) };
        public readonly FakeReportNotifications Notifications = new();
        public readonly FakeSnapshots Snapshots;
        public readonly FakeRegressionEngine Regression;
        public readonly FakeReporting Reporting;
        public readonly FakeModuleRuns ModuleRuns = new();
        public readonly PostCrawlAnalysisService Svc;

        public Env(PostCrawlAnalysisOptions? options = null)
        {
            Snapshots = new FakeSnapshots(Runs, Notifications);
            Regression = new FakeRegressionEngine(Runs, Snapshots);
            Reporting = new FakeReporting(Runs, Snapshots, Notifications);
            Svc = new PostCrawlAnalysisService(Runs, Configs, Starter, options ?? new PostCrawlAnalysisOptions(), Clock,
                NullLogger<PostCrawlAnalysisService>.Instance, Notifications, Snapshots, Regression, Reporting, ModuleRuns);
        }
    }

    [Fact]
    public async Task Schedule_WithoutSelection_UsesDefaultsWithoutPerformance_AndIsIdempotentPerCrawl()
    {
        var e = new Env();
        var job = Guid.NewGuid();

        // GAP-33: both calls report that the job has a post-crawl run (the second finds the existing one).
        (await e.Svc.ScheduleAsync(Org, Site, job)).Should().BeTrue();
        (await e.Svc.ScheduleAsync(Org, Site, job)).Should().BeTrue();

        var run = e.Runs.Rows.Should().ContainSingle().Subject;
        JsonSerializer.Deserialize<List<string>>(run.ModulesJson).Should().Equal(PostCrawlModules.Defaults).And.NotContain(PostCrawlModules.PagePerformance);
    }

    [Fact]
    public async Task Schedule_WithEmptySelection_SchedulesNothing()
    {
        var e = new Env();
        e.Configs.Seed(Org, Site, c => c.PostCrawlModulesJson = "[]");

        (await e.Svc.ScheduleAsync(Org, Site, Guid.NewGuid())).Should().BeFalse(); // GAP-33: no run, so the crawl takes the snapshot

        e.Runs.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task Process_StartsEverySelectedAnalysis_EvenAfterOneDeclines_ThenWaitsBeforeRecommendations()
    {
        var e = new Env();
        e.Starter.Declines[PostCrawlModules.Sitemaps] = "This audit has no sitemap.";
        await e.Svc.ScheduleAsync(Org, Site, Guid.NewGuid());

        await e.Svc.ProcessNextAsync();

        e.Starter.Started.Should().Equal(PostCrawlModules.Defaults.Where(m => m != PostCrawlModules.Recommendations));
        var run = e.Runs.Rows.Single();
        run.Stage.Should().Be(PostCrawlStages.WaitingForAnalyses);
        run.Status.Should().Be(PostCrawlStatuses.Pending);
        run.ResultsJson.Should().Contain("This audit has no sitemap.");
    }

    [Fact]
    public async Task Process_GeneratesRecommendationsOnlyAfterQueuedAnalysesFinished_ThenCompletes()
    {
        var e = new Env();
        await e.Svc.ScheduleAsync(Org, Site, Guid.NewGuid());
        await e.Svc.ProcessNextAsync(); // stage 1

        e.Runs.ActiveModuleRuns = 2;
        e.Clock.UtcNow = e.Clock.UtcNow.AddMinutes(1);
        await e.Svc.ProcessNextAsync();
        e.Starter.Started.Should().NotContain(PostCrawlModules.Recommendations);
        e.Runs.Rows.Single().Stage.Should().Be(PostCrawlStages.WaitingForAnalyses);

        e.Runs.ActiveModuleRuns = 0;
        e.Clock.UtcNow = e.Clock.UtcNow.AddMinutes(1);
        await e.Svc.ProcessNextAsync();

        e.Starter.Started.Should().ContainSingle(m => m == PostCrawlModules.Recommendations);
        e.Runs.Rows.Single().Status.Should().Be(PostCrawlStatuses.Completed);
        e.Runs.Rows.Single().Stage.Should().Be(PostCrawlStages.Done);
    }

    [Fact]
    public async Task Process_ModuleFailure_IsRecorded_AndRunCompletesWithErrors()
    {
        var e = new Env();
        e.Configs.Seed(Org, Site, c => c.PostCrawlModulesJson = "[\"Metadata\",\"Recommendations\"]");
        e.Starter.Failures.Add(PostCrawlModules.Metadata);
        await e.Svc.ScheduleAsync(Org, Site, Guid.NewGuid());

        await e.Svc.ProcessNextAsync();
        e.Clock.UtcNow = e.Clock.UtcNow.AddMinutes(1);
        await e.Svc.ProcessNextAsync();

        e.Starter.Started.Should().Equal(PostCrawlModules.Metadata, PostCrawlModules.Recommendations);
        e.Runs.Rows.Single().Status.Should().Be(PostCrawlStatuses.CompletedWithErrors);
    }

    [Fact]
    public async Task Process_WithoutRecommendations_StillWaitsForQueuedAnalysesBeforeFinishing()
    {
        var e = new Env();
        e.Configs.Seed(Org, Site, c => c.PostCrawlModulesJson = "[\"LinksImages\"]");
        await e.Svc.ScheduleAsync(Org, Site, Guid.NewGuid());
        await e.Svc.ProcessNextAsync(); // stage 1

        e.Runs.ActiveModuleRuns = 1;
        e.Clock.UtcNow = e.Clock.UtcNow.AddMinutes(1);
        await e.Svc.ProcessNextAsync();
        e.Runs.Rows.Single().Stage.Should().Be(PostCrawlStages.WaitingForAnalyses);
        e.Notifications.Reports.Should().BeEmpty();

        e.Runs.ActiveModuleRuns = 0;
        e.Clock.UtcNow = e.Clock.UtcNow.AddMinutes(1);
        await e.Svc.ProcessNextAsync();
        e.Runs.Rows.Single().Stage.Should().Be(PostCrawlStages.Done);
    }

    [Fact]
    public async Task Process_RequestsTheCrawlReportOnlyOnceTheRunIsDone()
    {
        var e = new Env();
        e.Configs.Seed(Org, Site, c => c.PostCrawlModulesJson = "[\"Metadata\"]");
        var job = Guid.NewGuid();
        await e.Svc.ScheduleAsync(Org, Site, job);

        await e.Svc.ProcessNextAsync(); // stage 1: modules started, outcomes not final yet
        e.Notifications.Reports.Should().BeEmpty();

        e.Clock.UtcNow = e.Clock.UtcNow.AddMinutes(1);
        await e.Svc.ProcessNextAsync(); // Done

        e.Runs.Rows.Single().Stage.Should().Be(PostCrawlStages.Done);
        e.Notifications.Reports.Should().Equal(job);
    }

    // ---- GAP-33: the audit snapshot is taken once the analyses finished ----

    [Fact]
    public async Task Process_TakesAuditSnapshotOnlyAfterAnalysesFinished_BeforeDoneAndTheCrawlReport()
    {
        var e = new Env();
        e.Configs.Seed(Org, Site, c => c.PostCrawlModulesJson = "[\"Metadata\"]");
        var job = Guid.NewGuid();
        await e.Svc.ScheduleAsync(Org, Site, job);

        await e.Svc.ProcessNextAsync(); // stage 1: modules started, findings not written yet
        e.Runs.ActiveModuleRuns = 1;
        e.Clock.UtcNow = e.Clock.UtcNow.AddMinutes(1);
        await e.Svc.ProcessNextAsync(); // still waiting
        e.Snapshots.Calls.Should().BeEmpty();

        e.Runs.ActiveModuleRuns = 0;
        e.Clock.UtcNow = e.Clock.UtcNow.AddMinutes(1);
        await e.Svc.ProcessNextAsync(); // analyses finished

        var call = e.Snapshots.Calls.Should().ContainSingle().Subject;
        call.Should().Be((Org, Site, job, PostCrawlStages.WaitingForAnalyses, 0)); // before Done was saved and before any report
        e.Notifications.Reports.Should().Equal(job);
    }

    [Fact]
    public async Task Process_GivingUpAfterRepeatedFailures_StillComparesSnapshotsAndReportsBeforeTheCrawlReport()
    {
        var e = new Env(new PostCrawlAnalysisOptions { MaxAttempts = 1 });
        e.Configs.Seed(Org, Site, c => c.PostCrawlModulesJson = "[\"Metadata\"]");
        var job = Guid.NewGuid();
        await e.Svc.ScheduleAsync(Org, Site, job);
        await e.Svc.ProcessNextAsync(); // stage 1

        e.Runs.ThrowOnCount = true;
        e.Clock.UtcNow = e.Clock.UtcNow.AddMinutes(1);
        await e.Svc.ProcessNextAsync(); // fails and gives up

        e.Runs.Rows.Single().Status.Should().Be(PostCrawlStatuses.Failed);
        e.Snapshots.Calls.Should().ContainSingle().Which.ReportsBefore.Should().Be(0);
        // GAP-37: the comparison comes before the snapshot; alerts/weekly report after it and before the crawl report.
        e.Regression.Calls.Should().ContainSingle().Which.SnapshotsBefore.Should().Be(0);
        var reporting = e.Reporting.Calls.Should().ContainSingle().Subject;
        reporting.SnapshotsBefore.Should().Be(1);
        reporting.ReportsBefore.Should().Be(0);
        e.Notifications.Reports.Should().Equal(job);
    }

    // ---- GAP-37: the regression comparison and its alerts/weekly report wait for the post-crawl analyses ----

    [Fact]
    public async Task Process_ComparesBeforeSnapshot_AndReportsAfterDone_OnlyOnceAnalysesFinished()
    {
        var e = new Env();
        e.Configs.Seed(Org, Site, c => c.PostCrawlModulesJson = "[\"Metadata\"]");
        var job = Guid.NewGuid();
        await e.Svc.ScheduleAsync(Org, Site, job);

        await e.Svc.ProcessNextAsync(); // stage 1: modules started, findings not written yet
        e.Runs.ActiveModuleRuns = 1;
        e.Clock.UtcNow = e.Clock.UtcNow.AddMinutes(1);
        await e.Svc.ProcessNextAsync(); // still waiting
        e.Regression.Calls.Should().BeEmpty();
        e.Reporting.Calls.Should().BeEmpty();

        e.Runs.ActiveModuleRuns = 0;
        e.Clock.UtcNow = e.Clock.UtcNow.AddMinutes(1);
        await e.Svc.ProcessNextAsync(); // analyses finished

        // comparison -> snapshot -> Done -> alerts/weekly report -> crawl report
        e.Regression.Calls.Should().ContainSingle().Which.Should().Be((Org, Site, job, PostCrawlStages.WaitingForAnalyses, 0));
        e.Reporting.Calls.Should().ContainSingle().Which.Should().Be((Site, PostCrawlStages.Done, 1, 0));
        e.Notifications.Reports.Should().Equal(job);
    }

    [Fact]
    public async Task Process_FailureAfterComparison_RetryComparesSameJobAgain_AndReportsOnce()
    {
        var e = new Env();
        e.Configs.Seed(Org, Site, c => c.PostCrawlModulesJson = "[\"Metadata\"]");
        var job = Guid.NewGuid();
        await e.Svc.ScheduleAsync(Org, Site, job);
        await e.Svc.ProcessNextAsync(); // stage 1

        e.Runs.ThrowOnSaveDoneOnce = true; // comparison and snapshot ran, then saving Done fails
        e.Clock.UtcNow = e.Clock.UtcNow.AddMinutes(1);
        await e.Svc.ProcessNextAsync();
        e.Runs.Rows.Single().Stage.Should().Be(PostCrawlStages.WaitingForAnalyses);
        e.Reporting.Calls.Should().BeEmpty();

        e.Clock.UtcNow = e.Clock.UtcNow.AddMinutes(1);
        await e.Svc.ProcessNextAsync(); // retry

        // Both comparisons target the same job; the comparison is replaced per job, so the re-run is safe.
        e.Regression.Calls.Select(c => c.Job).Should().Equal(job, job);
        e.Reporting.Calls.Should().ContainSingle();
        e.Runs.Rows.Single().Stage.Should().Be(PostCrawlStages.Done);
        e.Notifications.Reports.Should().Equal(job);
    }

    // ---- GAP-38: only modules that finished may resolve their issues ----

    [Fact]
    public async Task Process_MetadataFailsAndContentTimesOut_OnlyFinishedModulesArePassedToComparisonAndSnapshot()
    {
        var e = new Env(new PostCrawlAnalysisOptions { MaxWaitMinutes = 1 });
        e.Configs.Seed(Org, Site, c => c.PostCrawlModulesJson = "[\"TechnicalSeo\",\"Metadata\",\"ContentQuality\"]");
        e.Starter.Failures.Add(PostCrawlModules.Metadata);
        e.ModuleRuns.Rows.Add(new CrawlModuleResultRow { Module = PostCrawlModules.TechnicalSeo, Status = "Completed" });
        e.ModuleRuns.Rows.Add(new CrawlModuleResultRow { Module = PostCrawlModules.ContentQuality, Status = "Running" });
        await e.Svc.ScheduleAsync(Org, Site, Guid.NewGuid());
        await e.Svc.ProcessNextAsync(); // stage 1: Metadata fails to start

        e.Runs.ActiveModuleRuns = 1; // ContentQuality still running when MaxWaitMinutes runs out
        e.Clock.UtcNow = e.Clock.UtcNow.AddMinutes(2);
        await e.Svc.ProcessNextAsync();

        e.Regression.FinishedModules.Should().ContainSingle().Which.Should().BeEquivalentTo(new[] { PostCrawlModules.TechnicalSeo });
        e.Snapshots.FinishedModules.Should().ContainSingle().Which.Should().BeEquivalentTo(new[] { PostCrawlModules.TechnicalSeo });
    }

    // ---- fakes ----

    /// <summary>GAP-38: each module's own run for the job; only the module-results read is used.</summary>
    private sealed class FakeModuleRuns : IAuditNotificationRepository
    {
        public readonly List<CrawlModuleResultRow> Rows = new();
        public Task<IReadOnlyList<CrawlModuleResultRow>> GetJobModuleResultsAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CrawlModuleResultRow>>(Rows);
        public Task<IReadOnlyList<CrawlReportTopIssueRow>> GetJobTopIssuesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int limit, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<AuditNotificationPreferenceRow> GetPreferencesAsync(Guid organizationId, Guid userId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<AuditNotificationPreferenceRow> UpsertPreferencesAsync(Guid organizationId, Guid userId, AuditNotificationPreferenceRow preferences, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<LifecycleCountsRow> GetJobLifecycleCountsAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlReportSummaryRow?> GetJobReportSummaryAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<RetryableDeliveryRow>> ListRetryableAsync(int maxAttempts, DateTimeOffset failedBefore, int limit, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> TryBeginRetryAsync(Guid deliveryId, int expectedAttempt, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<RowPage<AuditNotificationHistoryRow>> ListHistoryAsync(Guid organizationId, Guid? websiteId, string? status, int page, int pageSize, CancellationToken ct = default) => throw new NotSupportedException();
    }

    /// <summary>GAP-37: records each comparison request with the run's stage and the number of snapshots already taken.</summary>
    private sealed class FakeRegressionEngine : IRegressionEngine
    {
        private readonly FakeRuns _runs;
        private readonly FakeSnapshots _snapshots;
        public readonly List<(Guid Org, Guid Site, Guid Job, string Stage, int SnapshotsBefore)> Calls = new();
        /// <summary>GAP-38: the finished modules passed with each call.</summary>
        public readonly List<IReadOnlySet<string>?> FinishedModules = new();

        public FakeRegressionEngine(FakeRuns runs, FakeSnapshots snapshots) => (_runs, _snapshots) = (runs, snapshots);

        public Task RunComparisonAsync(Guid o, Guid w, Guid crawlJobId, CancellationToken ct = default, IReadOnlySet<string>? finishedModules = null)
        {
            FinishedModules.Add(finishedModules);
            Calls.Add((o, w, crawlJobId, _runs.Rows.Single(r => r.CrawlJobId == crawlJobId).Stage, _snapshots.Calls.Count));
            return Task.CompletedTask;
        }

        public Task<SpocOrbit.Platform.Application.Models.Monitoring.ComparisonSummaryDto?> GetLatestAsync(Guid o, Guid w, CancellationToken ct = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<SpocOrbit.Platform.Application.Models.Monitoring.ComparisonSummaryDto>> GetHistoryAsync(Guid o, Guid w, int limit, CancellationToken ct = default) =>
            throw new NotSupportedException();
        public Task<SpocOrbit.Platform.Application.Models.Monitoring.ComparisonDetailDto> GetDetailAsync(Guid o, Guid w, Guid comparisonId, string? c, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    /// <summary>GAP-37: records each alerts/weekly-report request with the run's stage and the snapshots/reports already done.</summary>
    private sealed class FakeReporting : IReportingService
    {
        private readonly FakeRuns _runs;
        private readonly FakeSnapshots _snapshots;
        private readonly FakeReportNotifications _notifications;
        public readonly List<(Guid Site, string Stage, int SnapshotsBefore, int ReportsBefore)> Calls = new();

        public FakeReporting(FakeRuns runs, FakeSnapshots snapshots, FakeReportNotifications notifications) =>
            (_runs, _snapshots, _notifications) = (runs, snapshots, notifications);

        public Task ProcessComparisonAsync(Guid o, Guid websiteId, CancellationToken ct = default)
        {
            Calls.Add((websiteId, _runs.Rows.Single(r => r.WebsiteId == websiteId).Stage, _snapshots.Calls.Count, _notifications.Reports.Count));
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<SpocOrbit.Platform.Application.Models.Notifications.WeeklyReportDto>> GetReportsAsync(Guid o, Guid w, int limit, CancellationToken ct = default) =>
            throw new NotSupportedException();
        public Task<SpocOrbit.Platform.Application.Models.Notifications.WeeklyReportDto> GetReportAsync(Guid o, Guid reportId, CancellationToken ct = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<SpocOrbit.Platform.Application.Models.Notifications.DeliveryStatusDto>> GetDeliveryStatusAsync(Guid o, Guid reportId, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    /// <summary>GAP-33: records each snapshot request with the run's stage and the number of reports already sent at that moment.</summary>
    private sealed class FakeSnapshots : IAuditSnapshotService
    {
        private readonly FakeRuns _runs;
        private readonly FakeReportNotifications _notifications;
        public readonly List<(Guid Org, Guid Site, Guid Job, string Stage, int ReportsBefore)> Calls = new();
        /// <summary>GAP-38: the finished modules passed with each call.</summary>
        public readonly List<IReadOnlySet<string>?> FinishedModules = new();

        public FakeSnapshots(FakeRuns runs, FakeReportNotifications notifications) => (_runs, _notifications) = (runs, notifications);

        public Task CreateForCompletedJobAsync(Guid o, Guid w, Guid crawlJobId, CancellationToken ct = default, IReadOnlySet<string>? finishedModules = null)
        {
            FinishedModules.Add(finishedModules);
            Calls.Add((o, w, crawlJobId, _runs.Rows.Single(r => r.CrawlJobId == crawlJobId).Stage, _notifications.Reports.Count));
            return Task.CompletedTask;
        }
    }

    private sealed class Clock : IClock { public DateTimeOffset UtcNow { get; set; } }

    private sealed class FakeStarter : IPostCrawlModuleStarter
    {
        public readonly List<string> Started = new();
        public readonly Dictionary<string, string> Declines = new();
        public readonly HashSet<string> Failures = new();

        public Task<PostCrawlModuleOutcome> StartAsync(string module, PostCrawlTarget target, CancellationToken ct = default)
        {
            Started.Add(module);
            return Task.FromResult(
                Declines.TryGetValue(module, out var why) ? new PostCrawlModuleOutcome(module, PostCrawlModuleOutcome.Skipped, why)
                : Failures.Contains(module) ? new PostCrawlModuleOutcome(module, PostCrawlModuleOutcome.Failed, "boom")
                : new PostCrawlModuleOutcome(module, PostCrawlModuleOutcome.Started, null));
        }
    }

    private sealed class FakeRuns : IPostCrawlRunRepository
    {
        public readonly List<PostCrawlRunRow> Rows = new();
        public int ActiveModuleRuns;
        /// <summary>GAP-33: simulates an infrastructure failure while waiting for the analyses.</summary>
        public bool ThrowOnCount;
        /// <summary>GAP-37: simulates a failure while saving Done (after the comparison and snapshot); fails once.</summary>
        public bool ThrowOnSaveDoneOnce;

        public Task<bool> TryCreateAsync(PostCrawlRunRow run, CancellationToken ct = default)
        {
            if (Rows.Any(r => r.CrawlJobId == run.CrawlJobId)) return Task.FromResult(false);
            Rows.Add(run);
            return Task.FromResult(true);
        }

        public Task<PostCrawlRunRow?> ClaimNextDueAsync(DateTimeOffset now, DateTimeOffset leaseUntil, CancellationToken ct = default)
        {
            var due = Rows.Where(r => r.Status == PostCrawlStatuses.Pending && r.NextAttemptAt <= now).OrderBy(r => r.NextAttemptAt).FirstOrDefault();
            if (due is not null) due.Status = PostCrawlStatuses.Running;
            return Task.FromResult(due);
        }

        public Task SaveAsync(Guid id, string stage, string status, string? resultsJson, int attemptCount, DateTimeOffset nextAttemptAt,
            DateTimeOffset? completedAt, CancellationToken ct = default)
        {
            if (ThrowOnSaveDoneOnce && stage == PostCrawlStages.Done)
            {
                ThrowOnSaveDoneOnce = false;
                throw new InvalidOperationException("database unavailable");
            }
            var row = Rows.Single(r => r.Id == id);
            (row.Stage, row.Status, row.ResultsJson, row.AttemptCount, row.NextAttemptAt) = (stage, status, resultsJson, attemptCount, nextAttemptAt);
            return Task.CompletedTask;
        }

        public Task<int> CountActiveModuleRunsAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default) =>
            ThrowOnCount ? throw new InvalidOperationException("database unavailable") : Task.FromResult(ActiveModuleRuns);

        public Task<PostCrawlRunRow?> GetByJobAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default) =>
            Task.FromResult(Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.CrawlJobId == crawlJobId));
    }

    /// <summary>DG-ON-018: records which crawl jobs the report was requested for.</summary>
    private sealed class FakeReportNotifications : IAuditNotificationService
    {
        public readonly List<Guid> Reports = new();
        public Task NotifyCrawlReportAsync(Guid o, Guid w, Guid j, CancellationToken ct = default) { Reports.Add(j); return Task.CompletedTask; }
        public Task NotifyJobFinishedAsync(Guid o, Guid w, Guid j, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyScheduledRunAsync(Guid o, Guid w, Guid s, Guid j, CancellationToken ct = default) => Task.CompletedTask;
        public Task<int> RetryFailedDeliveriesAsync(int m, TimeSpan w, int b, CancellationToken ct = default) => Task.FromResult(0);
        public Task<SpocOrbit.Platform.Application.Models.AuditNotifications.AuditNotificationPreferencesDto> GetPreferencesAsync(Guid o, Guid u, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<SpocOrbit.Platform.Application.Models.AuditNotifications.AuditNotificationPreferencesDto> UpdatePreferencesAsync(Guid o, Guid u,
            SpocOrbit.Platform.Application.Models.AuditNotifications.AuditNotificationPreferencesDto p, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<SpocOrbit.Platform.Application.Core.PagedResult<SpocOrbit.Platform.Application.Models.AuditNotifications.AuditNotificationHistoryDto>> ListHistoryAsync(
            Guid o, Guid? w, string? s, int p, int ps, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
