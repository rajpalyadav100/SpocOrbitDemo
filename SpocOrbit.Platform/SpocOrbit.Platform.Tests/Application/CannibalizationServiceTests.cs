using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-ON-010.4/.5: analysis runs (queue, idempotency, retry, no overwrite on failure), candidate lifecycle and Create Fix Task. In-memory fakes, no database.</summary>
public sealed class CannibalizationServiceTests
{
    private static readonly Guid Org = Guid.NewGuid();
    private static readonly Guid Site = Guid.NewGuid();
    private static readonly Guid User = Guid.NewGuid();
    private static readonly Guid Audit = Guid.NewGuid();
    private static readonly Guid Kw = Guid.NewGuid();
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(10);

    private sealed class Rig
    {
        public readonly FakeCannibalizationRepo Candidates = new();
        public readonly FakeKeywordRepo Mappings = new();
        public readonly FakeKeywordContentRepo Content = new();
        public readonly FakeCrawlRunRepo Runs = new();
        public readonly FakeFixCenter FixCenter = new();
        public readonly FakeMetricsProvider Metrics = new();
        public CannibalizationService Svc = null!;
    }

    private static Rig Build(int maxAttempts = 3, int auditStatus = (int)CrawlJobStatus.Completed)
    {
        var rig = new Rig();
        rig.Runs.Jobs.Add(new CrawlJobRow { Id = Audit, WebsiteId = Site, OrganizationId = Org, Status = auditStatus });
        rig.Svc = new CannibalizationService(rig.Candidates, rig.Mappings, rig.Content, rig.Runs, new FakeWebsiteRepo(Org, Site), rig.FixCenter, rig.Metrics,
            new CannibalizationOptions { MaxAttempts = maxAttempts }, new FixedClock(), NullLogger<CannibalizationService>.Instance);
        return rig;
    }

    private static void MapDuplicatePrimaries(Rig rig)
    {
        foreach (var url in new[] { "https://example.com/products/seo-audit", "https://example.com/blog/seo-audit-guide" })
        {
            rig.Mappings.Mappings.Add(new KeywordMappingRow
            {
                Id = Guid.NewGuid(), OrganizationId = Org, WebsiteId = Site, KeywordId = Kw, Keyword = "seo audit", PageUrl = url,
                MappingType = "Primary", Status = "Active", Source = "Manual"
            });
        }
    }

    private static async Task<CannibalizationRow> SeedCandidateAsync(Rig rig)
    {
        MapDuplicatePrimaries(rig);
        await rig.Svc.RunAsync(Org, User, Site, Audit);
        await rig.Svc.ProcessPendingAsync(Lease);
        return rig.Candidates.Candidates.Values.Single();
    }

    // ---- run queue ----

    [Fact]
    public async Task Run_AuditNotCompleted_ThrowsConflict()
    {
        var rig = Build(auditStatus: (int)CrawlJobStatus.Running);

        var act = () => rig.Svc.RunAsync(Org, User, Site, Audit);

        await act.Should().ThrowAsync<ConflictException>();
        rig.Candidates.Runs.Should().BeEmpty();
    }

    [Fact]
    public async Task Run_OtherOrganization_ThrowsNotFound()
    {
        var rig = Build();

        var act = () => rig.Svc.RunAsync(Guid.NewGuid(), User, Site, Audit);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Run_TwiceForTheSameAudit_ReusesTheQueuedRun()
    {
        var rig = Build();

        var first = await rig.Svc.RunAsync(Org, User, Site, Audit);
        var second = await rig.Svc.RunAsync(Org, User, Site, Audit);

        first.AlreadyInProgress.Should().BeFalse();
        second.AlreadyInProgress.Should().BeTrue();
        second.RunId.Should().Be(first.RunId);
        rig.Candidates.Runs.Should().HaveCount(1);
    }

    // ---- processing ----

    [Fact]
    public async Task Process_DuplicatePrimaries_PersistsALabelledOpenCandidate()
    {
        var rig = Build();
        var candidate = await SeedCandidateAsync(rig);

        rig.Candidates.Runs.Single().Status.Should().Be("Completed");
        candidate.Status.Should().Be("Open");
        candidate.DetectionReason.Should().NotBeNullOrWhiteSpace();

        var list = await rig.Svc.ListAsync(Org, Site, new CannibalizationFilter(null, null, null, null, null, null, null, null, false), 1, 10);
        var item = list.Items.Should().ContainSingle().Subject;
        item.Label.Should().Be("Potential candidate");
        item.Limitations.Should().Contain("not a confirmed");
        item.CompetingPages.Should().HaveCount(2);
    }

    [Fact]
    public async Task Process_NoMappingsOnReprocess_ResolvesThePreviouslyDetectedCandidate()
    {
        var rig = Build();
        var candidate = await SeedCandidateAsync(rig);
        rig.Mappings.Mappings.Clear();

        await rig.Svc.RunAsync(Org, User, Site, Audit);
        var handled = await rig.Svc.ProcessPendingAsync(Lease);

        handled.Should().Be(1);
        candidate.Status.Should().Be("Resolved");
        rig.Candidates.History.Should().Contain(h => h.CandidateId == candidate.Id && h.Action == "AutoResolved");
    }

    [Fact]
    public async Task Process_ProviderUnavailable_StillCompletesWithoutRankData()
    {
        var rig = Build();
        rig.Metrics.Unavailable = true;

        await SeedCandidateAsync(rig);

        rig.Candidates.Runs.Single().Status.Should().Be("Completed");
    }

    [Fact]
    public async Task Process_NothingQueued_ReturnsZero()
    {
        var rig = Build();

        (await rig.Svc.ProcessPendingAsync(Lease)).Should().Be(0);
    }

    [Fact]
    public async Task Process_TransientFailure_RequeuesThenFailsAfterMaxAttempts_WithoutTouchingEarlierResults()
    {
        var rig = Build(maxAttempts: 2);
        var candidate = await SeedCandidateAsync(rig);
        var upsertsBefore = rig.Candidates.UpsertCalls;
        rig.Content.FailWith = new InvalidOperationException("db timeout");

        await rig.Svc.RunAsync(Org, User, Site, Audit);
        await rig.Svc.ProcessPendingAsync(Lease);
        // GAP-13: copy the values; the fake updates the same run object in place on the second pass.
        var (firstStatus, firstError) = (rig.Candidates.Runs.Last().Status, rig.Candidates.Runs.Last().Error);
        await rig.Svc.ProcessPendingAsync(Lease);
        var afterSecond = rig.Candidates.Runs.Last();

        firstStatus.Should().Be("Pending");
        firstError.Should().Be("TRANSIENT_ERROR");
        afterSecond.Status.Should().Be("Failed");
        afterSecond.Error.Should().Be("ANALYSIS_FAILED");
        rig.Candidates.UpsertCalls.Should().Be(upsertsBefore, "a failed analysis never overwrites previous results");
        candidate.Status.Should().Be("Open");
    }

    // ---- lifecycle ----

    [Fact]
    public async Task UpdateStatus_ValidTransition_UpdatesStatusNotesAndHistory()
    {
        var rig = Build();
        var candidate = await SeedCandidateAsync(rig);

        var result = await rig.Svc.UpdateStatusAsync(Org, User, Site, candidate.Id, "Accepted", "needs a decision");

        result.Status.Should().Be("Accepted");
        candidate.ReviewNotes.Should().Be("needs a decision");
        candidate.ReviewedBy.Should().Be(User);
        rig.Candidates.History.Should().Contain(h => h.CandidateId == candidate.Id && h.Action == "StatusChanged" && h.From == "Open" && h.To == "Accepted");
    }

    [Fact]
    public async Task UpdateStatus_InvalidTransition_ThrowsConflict()
    {
        var rig = Build();
        var candidate = await SeedCandidateAsync(rig);

        var act = () => rig.Svc.UpdateStatusAsync(Org, User, Site, candidate.Id, "Resolved", null);

        await act.Should().ThrowAsync<ConflictException>();
        candidate.Status.Should().Be("Open");
    }

    [Fact]
    public async Task UpdateStatus_OtherOrganization_ThrowsNotFound()
    {
        var rig = Build();
        var candidate = await SeedCandidateAsync(rig);

        var act = () => rig.Svc.UpdateStatusAsync(Guid.NewGuid(), User, Site, candidate.Id, "Accepted", null);

        await act.Should().ThrowAsync<NotFoundException>();
        candidate.Status.Should().Be("Open");
    }

    [Fact]
    public async Task CreateFixTask_IsIdempotent_AndOnlyCreatesAReviewMark()
    {
        var rig = Build();
        var candidate = await SeedCandidateAsync(rig);

        var first = await rig.Svc.CreateFixTaskAsync(Org, User, Site, candidate.Id, "please review", null);
        var second = await rig.Svc.CreateFixTaskAsync(Org, User, Site, candidate.Id, "please review", null);

        first.Created.Should().BeTrue();
        second.Created.Should().BeFalse();
        second.FindingId.Should().Be(first.FindingId);
        rig.FixCenter.Marks.Should().ContainSingle().Which.Note.Should().Be("please review");
        rig.Candidates.FindingUpserts.Should().Be(1);
    }
}
