using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Models.AuditSchedule;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Entities.Crawling;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-013 F2.2: the scheduler records skipped/failed runs and disables a schedule after repeated failures.</summary>
public sealed class AuditSchedulerExecutionTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 22, 12, 0, 0, TimeSpan.Zero);

    private static (CrawlSchedulerService svc, FakeSchedules sched, FakeRuns runs, FakeCrawl crawl) Build(int failures = 0)
    {
        var sched = new FakeSchedules(new CrawlScheduleRow
        {
            Id = Guid.NewGuid(), WebsiteId = Guid.NewGuid(), OrganizationId = Guid.NewGuid(), Frequency = (int)CrawlFrequency.Weekly,
            Enabled = true, NextRunAt = Now.AddMinutes(-1), ConsecutiveFailures = failures
        });
        var runs = new FakeRuns();
        var crawl = new FakeCrawl();
        return (new CrawlSchedulerService(sched, crawl, new FixedClock(), NullLogger<CrawlSchedulerService>.Instance, runs), sched, runs, crawl);
    }

    [Fact]
    public async Task Run_CreatedJob_RecordsSuccess()
    {
        var (svc, _, runs, _) = Build();

        await svc.RunDueSchedulesAsync();

        runs.Recorded.Should().ContainSingle().Which.Should().Match<(string Status, bool Disable)>(r => r.Status == "Success" && !r.Disable);
    }

    [Fact]
    public async Task Run_UnverifiedWebsite_RecordsSkippedAndAdvances()
    {
        var (svc, sched, runs, crawl) = Build();
        crawl.Forbidden = true;

        await svc.RunDueSchedulesAsync();

        runs.Recorded.Should().ContainSingle().Which.Status.Should().Be("Skipped");
        sched.Row.NextRunAt.Should().BeAfter(Now);
    }

    [Fact]
    public async Task Run_FailureBelowLimit_KeepsNextRunForRetry()
    {
        var (svc, sched, runs, crawl) = Build(failures: 1);
        var observed = sched.Row.NextRunAt;
        crawl.Fail = true;

        await svc.RunDueSchedulesAsync();

        sched.Row.NextRunAt.Should().Be(observed);
        runs.Recorded.Should().ContainSingle().Which.Should().Match<(string Status, bool Disable)>(r => r.Status == "Failed" && !r.Disable);
    }

    [Fact]
    public async Task Run_FifthConsecutiveFailure_DisablesTheSchedule()
    {
        var (svc, _, runs, crawl) = Build(failures: AuditScheduleRules.MaxConsecutiveFailures - 1);
        crawl.Fail = true;

        await svc.RunDueSchedulesAsync();

        runs.Recorded.Should().ContainSingle().Which.Disable.Should().BeTrue();
    }

    private sealed class FixedClock : IClock { public DateTimeOffset UtcNow => Now; }

    private sealed class FakeSchedules : ICrawlScheduleRepository
    {
        public CrawlScheduleRow Row { get; }
        public FakeSchedules(CrawlScheduleRow row) => Row = row;
        public Task<IReadOnlyList<CrawlScheduleRow>> ListDueAsync(DateTimeOffset now, int limit, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CrawlScheduleRow>>(Row.NextRunAt <= now ? new[] { Row } : Array.Empty<CrawlScheduleRow>());
        public Task<int> TryClaimDueAsync(Guid id, DateTimeOffset observed, DateTimeOffset newNext, DateTimeOffset lastRun, CancellationToken ct = default)
        {
            if (Row.NextRunAt != observed) return Task.FromResult(0);
            Row.NextRunAt = newNext;
            Row.LastRunAt = lastRun;
            return Task.FromResult(1);
        }
        public Task<CrawlScheduleRow?> GetByWebsiteAsync(Guid websiteId, CancellationToken ct = default) => Task.FromResult<CrawlScheduleRow?>(Row);
        public Task UpsertAsync(CrawlSchedule s, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeRuns : IAuditScheduleRepository
    {
        public List<(string Status, bool Disable)> Recorded { get; } = new();
        public Task RecordRunAsync(Guid id, string runStatus, string? error, Guid? jobId, int failures, bool disable, CancellationToken ct = default)
        {
            Recorded.Add((runStatus, disable));
            return Task.CompletedTask;
        }
        public Task<RowPage<AuditScheduleRow>> ListAsync(Guid o, Guid? w, string? s, int p, int ps, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<AuditScheduleRow?> GetAsync(Guid o, Guid id, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<AuditScheduleRow?> GetByWebsiteAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<AuditScheduleRow> UpsertAsync(AuditScheduleSave s, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> SetStatusAsync(Guid o, Guid id, string s, bool e, DateTimeOffset? n, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<RowPage<AuditScheduleExecutionRow>> ListExecutionsAsync(Guid o, Guid id, int p, int ps, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakeCrawl : ICrawlService
    {
        public bool Forbidden { get; set; }
        public bool Fail { get; set; }
        public Task<CrawlJobDto> CreateJobAsync(Guid org, Guid websiteId, CreateCrawlJobInput input, CancellationToken ct = default)
        {
            if (Forbidden) throw new ForbiddenException("unverified");
            if (Fail) throw new InvalidOperationException("transient");
            return Task.FromResult(new CrawlJobDto(Guid.NewGuid(), websiteId, "Pending", Now, null, null, 0, null));
        }
        public Task<CrawlJobDto> CancelJobAsync(Guid o, Guid j, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<CrawlJobDto>> ListJobsAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlStatusDto> GetStatusAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlScheduleDto> SetScheduleAsync(Guid o, Guid w, SetScheduleInput i, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlJobDto> TransitionAsync(Guid o, Guid j, CrawlJobStatus t, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
