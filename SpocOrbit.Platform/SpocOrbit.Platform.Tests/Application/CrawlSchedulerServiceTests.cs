using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Entities.Crawling;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>
/// Unit tests for the DG-CRAWL-002 weekly scheduler logic using in-memory fakes (no host, no DB).
/// Real timer/host behaviour and DB-level claim atomicity are covered by integration tests.
/// </summary>
public sealed class CrawlSchedulerServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 22, 12, 0, 0, TimeSpan.Zero);

    private static (CrawlSchedulerService svc, FakeSchedules sched, FakeCrawl crawl) Build()
    {
        var sched = new FakeSchedules();
        var crawl = new FakeCrawl();
        var svc = new CrawlSchedulerService(sched, crawl, new FixedClock(Now), NullLogger<CrawlSchedulerService>.Instance);
        return (svc, sched, crawl);
    }

    private static CrawlScheduleRow Due(Guid org, Guid website, CrawlFrequency freq = CrawlFrequency.Weekly, bool enabled = true, DateTimeOffset? next = null)
        => new()
        {
            Id = Guid.NewGuid(), WebsiteId = website, OrganizationId = org,
            Frequency = (int)freq, Enabled = enabled, NextRunAt = next ?? Now.AddMinutes(-1)
        };

    [Fact]
    public async Task Run_DueWeekly_CreatesOneJob_AndAdvancesNextRunByAWeek()
    {
        var (svc, sched, crawl) = Build();
        var s = Due(Guid.NewGuid(), Guid.NewGuid());
        sched.Rows.Add(s);
        var due = s.NextRunAt!.Value; // GAP-13: captured before the run; the fake advances this same row in place

        var created = await svc.RunDueSchedulesAsync();

        created.Should().Be(1);
        crawl.Created.Should().ContainSingle();
        sched.Rows[0].NextRunAt.Should().Be(due.AddDays(7)); // weekly
    }

    [Fact]
    public async Task Run_DueMonthly_CreatesOneJob_AndAdvancesNextRunByAMonth()
    {
        // GAP-30: due on the chosen day (the 22nd, 11:59 UTC); the next run is the same day and time next month.
        var (svc, sched, crawl) = Build();
        var s = Due(Guid.NewGuid(), Guid.NewGuid(), CrawlFrequency.Monthly);
        s.DayOfMonth = 22;
        s.TimeOfDay = new TimeSpan(11, 59, 0);
        sched.Rows.Add(s);

        var created = await svc.RunDueSchedulesAsync();

        created.Should().Be(1);
        crawl.Created.Should().ContainSingle();
        sched.Rows[0].NextRunAt.Should().Be(new DateTimeOffset(2026, 9, 22, 11, 59, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task Run_Twice_DoesNotDuplicateWork()
    {
        // Simulates two scheduler executions: same idempotency key + claim guard => one job.
        var (svc, sched, crawl) = Build();
        sched.Rows.Add(Due(Guid.NewGuid(), Guid.NewGuid()));

        await svc.RunDueSchedulesAsync();
        var again = await svc.RunDueSchedulesAsync(); // next_run already advanced -> no longer due

        again.Should().Be(0);
        crawl.Created.Should().ContainSingle();
    }

    [Fact]
    public async Task Run_ConcurrentClaim_OnlyOneAdvances()
    {
        var (svc, sched, crawl) = Build();
        var s = Due(Guid.NewGuid(), Guid.NewGuid());
        sched.Rows.Add(s);
        sched.FailClaimOnce = true; // first claim attempt returns 0 (another worker won)

        var created = await svc.RunDueSchedulesAsync();

        created.Should().Be(0);               // this worker didn't claim
        crawl.Created.Should().ContainSingle(); // job creation is idempotent (same key) — one job total
    }

    [Fact]
    public async Task Run_UnverifiedSite_SkipsJob_ButStillAdvances()
    {
        var (svc, sched, crawl) = Build();
        sched.Rows.Add(Due(Guid.NewGuid(), Guid.NewGuid()));
        crawl.ThrowForbidden = true;

        var created = await svc.RunDueSchedulesAsync();

        created.Should().Be(1);                // schedule advanced
        crawl.Created.Should().BeEmpty();      // but no job (site unverified)
    }

    [Fact]
    public async Task Run_OneScheduleFails_OthersStillProcessed()
    {
        var (svc, sched, crawl) = Build();
        var bad = Due(Guid.NewGuid(), Guid.NewGuid());
        var good = Due(Guid.NewGuid(), Guid.NewGuid());
        sched.Rows.Add(bad);
        sched.Rows.Add(good);
        crawl.ThrowTransientForWebsite = bad.WebsiteId;

        var created = await svc.RunDueSchedulesAsync();

        created.Should().Be(1);                 // good one processed
        crawl.Created.Should().ContainSingle().Which.Should().Be(good.WebsiteId);
    }

    [Fact]
    public async Task Run_MonthlyScanLimitReached_SkipsAndAdvances_WithoutRetrying()
    {
        // BILL-XXX: scheduled scans count against monthly_scans; over quota the occurrence is skipped, not retried every tick.
        var (svc, sched, crawl) = Build();
        var s = Due(Guid.NewGuid(), Guid.NewGuid());
        sched.Rows.Add(s);
        var due = s.NextRunAt!.Value; // GAP-13: captured before the run; the fake advances this same row in place
        crawl.ThrowEntitlement = true;

        var created = await svc.RunDueSchedulesAsync();

        created.Should().Be(1);                                      // schedule advanced (skip recorded)
        crawl.Created.Should().BeEmpty();
        sched.Rows[0].NextRunAt.Should().Be(due.AddDays(7));
    }

    // ---- fakes ----

    private sealed class FixedClock : IClock
    {
        public FixedClock(DateTimeOffset now) => UtcNow = now;
        public DateTimeOffset UtcNow { get; }
    }

    private sealed class FakeSchedules : ICrawlScheduleRepository
    {
        public readonly List<CrawlScheduleRow> Rows = new();
        public bool FailClaimOnce;

        public Task<IReadOnlyList<CrawlScheduleRow>> ListDueAsync(DateTimeOffset now, int limit, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<CrawlScheduleRow>>(
                Rows.Where(r => r.Enabled && r.Frequency != 0 && r.NextRunAt is not null && r.NextRunAt <= now).ToList());

        public Task<int> TryClaimDueAsync(Guid scheduleId, DateTimeOffset observed, DateTimeOffset newNext, DateTimeOffset lastRun, CancellationToken ct = default)
        {
            if (FailClaimOnce) { FailClaimOnce = false; return Task.FromResult(0); }
            var row = Rows.FirstOrDefault(r => r.Id == scheduleId && r.NextRunAt == observed);
            if (row is null) return Task.FromResult(0);
            row.NextRunAt = newNext; row.LastRunAt = lastRun;
            return Task.FromResult(1);
        }

        public Task<CrawlScheduleRow?> GetByWebsiteAsync(Guid websiteId, CancellationToken ct = default)
            => Task.FromResult(Rows.FirstOrDefault(r => r.WebsiteId == websiteId));
        public Task UpsertAsync(CrawlSchedule s, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeCrawl : ICrawlService
    {
        public readonly List<Guid> Created = new();
        public bool ThrowForbidden;
        public bool ThrowEntitlement;
        public Guid? ThrowTransientForWebsite;

        public Task<CrawlJobDto> CreateJobAsync(Guid org, Guid websiteId, CreateCrawlJobInput input, CancellationToken ct = default)
        {
            if (ThrowForbidden) throw new ForbiddenException("unverified");
            if (ThrowEntitlement) throw new EntitlementException("monthly_scans", 4, 4, "Monthly scan limit reached.");
            if (ThrowTransientForWebsite == websiteId) throw new InvalidOperationException("transient");
            Created.Add(websiteId);
            return Task.FromResult(new CrawlJobDto(Guid.NewGuid(), websiteId, "Pending", DateTimeOffset.UtcNow, null, null, 0, null));
        }
        public Task<CrawlJobDto> CancelJobAsync(Guid o, Guid j, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<CrawlJobDto>> ListJobsAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<CrawlStatusDto> GetStatusAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<CrawlScheduleDto> SetScheduleAsync(Guid o, Guid w, SetScheduleInput i, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<CrawlJobDto> TransitionAsync(Guid o, Guid j, CrawlJobStatus t, CancellationToken ct = default) => throw new NotImplementedException();
    }
}
