using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Entities.Crawling;
using SpocOrbit.Platform.Domain.Enum;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-013 F1.1: snapshot creation after a successful audit (and only then), idempotent, with lifecycle transitions.</summary>
public sealed class AuditSnapshotServiceTests
{
    private static readonly Guid Org = Guid.NewGuid();
    private static readonly Guid Site = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);

    private static CrawlJobRow Job(CrawlJobStatus status, Guid? scheduleId = null) => new()
    {
        Id = Guid.NewGuid(), OrganizationId = Org, WebsiteId = Site, Status = (int)status, ScheduleId = scheduleId, RuleSetVersion = "1.0.0",
        PagesCrawled = 8, PagesDiscovered = 10, StartedAt = Now.AddMinutes(-5), CompletedAt = Now
    };

    private static (AuditSnapshotService svc, FakeSnapshots repo) Build(CrawlJobRow? job, Guid? createdId)
    {
        var repo = new FakeSnapshots { CreateReturns = createdId };
        return (new AuditSnapshotService(repo, new FakeJobs(job), new FixedClock(), NullLogger<AuditSnapshotService>.Instance), repo);
    }

    [Fact]
    public async Task CreateForCompletedJob_StoresSnapshotAndRecordsNewIssueTransition()
    {
        var job = Job(CrawlJobStatus.Completed);
        var (svc, repo) = Build(job, Guid.NewGuid());
        repo.Present.Add(new LifecyclePresentIssue("fp1", Guid.NewGuid(), "RULE", "https://example.com/"));

        await svc.CreateForCompletedJobAsync(Org, Site, job.Id);

        var created = repo.Created.Should().ContainSingle().Subject;
        created.CrawlJobId.Should().Be(job.Id);
        created.SnapshotType.Should().Be("Manual");
        created.RuleSetVersion.Should().Be("1.0.0");
        created.PagesCrawled.Should().Be(8);
        repo.Saved.Should().ContainSingle().Which.State.Classification.Should().Be("New");
    }

    [Fact]
    public async Task CreateForCompletedJob_ScheduledJob_IsTypedScheduled()
    {
        var job = Job(CrawlJobStatus.Completed, scheduleId: Guid.NewGuid());
        var (svc, repo) = Build(job, Guid.NewGuid());

        await svc.CreateForCompletedJobAsync(Org, Site, job.Id);

        repo.Created.Should().ContainSingle().Which.SnapshotType.Should().Be("Scheduled");
    }

    [Theory]
    [InlineData(CrawlJobStatus.Failed)]
    [InlineData(CrawlJobStatus.Cancelled)]
    public async Task CreateForCompletedJob_FailedOrCancelledAudit_CreatesNoSnapshot(CrawlJobStatus status)
    {
        var job = Job(status);
        var (svc, repo) = Build(job, Guid.NewGuid());

        await svc.CreateForCompletedJobAsync(Org, Site, job.Id);

        repo.Created.Should().BeEmpty();
        repo.Saved.Should().BeEmpty();
    }

    [Fact]
    public async Task CreateForCompletedJob_AlreadySnapshotted_IsANoOp()
    {
        var job = Job(CrawlJobStatus.Completed);
        var (svc, repo) = Build(job, createdId: null);

        await svc.CreateForCompletedJobAsync(Org, Site, job.Id);

        repo.Saved.Should().BeEmpty("a repeated call must not record the transitions twice");
    }

    [Fact]
    public async Task CreateForCompletedJob_ModuleDidNotFinish_ItsAbsentIssuesStayOpen_FinishedModulesResolve()
    {
        // GAP-38: Metadata failed or timed out, so its open issue is absent from the snapshot without being fixed.
        var job = Job(CrawlJobStatus.Completed);
        var (svc, repo) = Build(job, Guid.NewGuid());
        repo.Absent.Add(new LifecycleStateRow { WebsiteId = Site, Fingerprint = "fp-meta", RuleCode = "META-001", Classification = "Persistent" });
        repo.Absent.Add(new LifecycleStateRow { WebsiteId = Site, Fingerprint = "fp-tech", RuleCode = "TECH-001", Classification = "Persistent" });

        await svc.CreateForCompletedJobAsync(Org, Site, job.Id, finishedModules: new HashSet<string> { PostCrawlModules.TechnicalSeo });

        var resolved = repo.Saved.Should().ContainSingle().Subject;
        resolved.State.Fingerprint.Should().Be("fp-tech");
        resolved.State.Classification.Should().Be("Resolved");
        repo.Saved.Should().NotContain(t => t.State.Fingerprint == "fp-meta");
    }

    private sealed class FixedClock : IClock { public DateTimeOffset UtcNow => Now; }

    private sealed class FakeSnapshots : IAuditSnapshotRepository
    {
        public Guid? CreateReturns { get; set; }
        public List<NewSnapshot> Created { get; } = new();
        public List<LifecyclePresentIssue> Present { get; } = new();
        public List<LifecycleTransition> Saved { get; } = new();
        /// <summary>GAP-38: the resolvable absent states the repository returns.</summary>
        public List<LifecycleStateRow> Absent { get; } = new();

        public Task<Guid?> CreateSnapshotAsync(NewSnapshot snapshot, CancellationToken ct = default)
        {
            Created.Add(snapshot);
            return Task.FromResult(CreateReturns);
        }
        public Task<IReadOnlyList<LifecyclePresentIssue>> GetPresentIssuesAsync(Guid o, Guid s, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<LifecyclePresentIssue>>(Present);
        public Task<IReadOnlyList<LifecycleStateRow>> GetStatesForSnapshotAsync(Guid o, Guid w, Guid s, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<LifecycleStateRow>>(Array.Empty<LifecycleStateRow>());
        public Task<IReadOnlyList<LifecycleStateRow>> GetResolvableAbsentStatesAsync(Guid o, Guid w, Guid s, Guid j, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<LifecycleStateRow>>(Absent);
        public Task SaveTransitionsAsync(Guid o, IReadOnlyList<LifecycleTransition> t, DateTimeOffset now, CancellationToken ct = default)
        {
            Saved.AddRange(t);
            return Task.CompletedTask;
        }
        public Task TouchPresentAsync(Guid o, Guid w, Guid s, Guid j, DateTimeOffset now, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeJobs : ICrawlJobRepository
    {
        private readonly CrawlJobRow? _job;
        public FakeJobs(CrawlJobRow? job) => _job = job;
        public Task<CrawlJobRow?> GetAsync(Guid o, Guid j, CancellationToken ct = default) => Task.FromResult(_job);
        public Task AddAsync(CrawlJob job, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlJobRow?> GetByIdempotencyKeyAsync(Guid w, string k, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlJobRow?> GetActiveByWebsiteAsync(Guid w, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlJobRow?> GetLatestByWebsiteAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlJobRow?> GetLatestCompletedByWebsiteAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<CrawlJobRow>> ListByWebsiteAsync(Guid o, Guid w, int l, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> TransitionStatusAsync(Guid jobId, int from, int to, DateTimeOffset? s, DateTimeOffset? c, string? e, Guid? leaseOwner, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlJobRow?> ClaimNextPendingAsync(DateTimeOffset s, int leaseSeconds, int staleMinutes, CancellationToken ct = default) => throw new NotSupportedException();
        public Task SetPagesCrawledAsync(Guid jobId, int pages, Guid? leaseOwner, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
