using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Cms;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Recommendations;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>
/// BE-ON-015: CMS change workflow with in-memory fakes (no DB, no network): exact preview, hash-bound approval, stale/conflict rejection, idempotent apply,
/// worker publishing (only a CMS-confirmed value is Applied), partial batches, tenant isolation and rollback safety.
/// </summary>
public sealed class CmsChangeServiceTests
{
    private const string TitleKey = "pages:7|PageTitle";
    private const string MetaKey = "pages:7|MetaDescription";

    private sealed class Env
    {
        public readonly Guid Org = Guid.NewGuid();
        public readonly Guid User = Guid.NewGuid();
        public readonly CmsFakeAdapter Adapter = new();
        public readonly CmsFakeChanges Changes = new();
        public readonly CmsFakeConnections Connections = new();
        public readonly CmsFakeAudit Audit = new();
        public readonly CmsFakeSecrets Secrets = new();
        public readonly RecFakeEntitlements Entitlements = new();
        public readonly RecFakeRepo Recs = new();
        public readonly RecFakeWebsites Sites = new();
        public readonly CmsTestClock Clock = new(new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero));
        public readonly Guid Site;
        public readonly CmsConnectionRow Connection;
        public readonly CmsChangeService Svc;

        public Env()
        {
            Site = Sites.Seed(Org, "https://example.com");
            Secrets.Values["wp1"] = "user:application-password";
            Adapter.Fields[TitleKey] = "Old title";
            Adapter.Fields[MetaKey] = "Old meta";
            Connection = new CmsConnectionRow
            {
                Id = Guid.NewGuid(), OrganizationId = Org, WebsiteId = Site, Provider = "WordPress", Name = "Main", SiteIdentifier = "https://example.com",
                CredentialRef = "wp1", Status = nameof(CmsConnectionStatus.Connected), CreatedBy = User, CreatedAt = Clock.UtcNow, UpdatedAt = Clock.UtcNow
            };
            Connections.Rows.Add(Connection);

            var recommendations = new RecommendationService(Recs, new RecFakeSettings(), new RecFakeAiUsage(), new RecFakeRequests(), Sites, new RecFakeRuns(), new RecFakeOrgs(), new RecFakeFixCenter(),
                Clock, NullLogger<RecommendationService>.Instance);
            Svc = new CmsChangeService(Changes, Connections, Audit, Recs, recommendations, Sites, new CmsProviderRegistry(new ICmsProviderAdapter[] { Adapter }), Secrets,
                Entitlements, new CmsOptions(), Clock, NullLogger<CmsChangeService>.Instance);
        }

        public RecommendationRow SeedRecommendation(string status = "Approved", string? title = "New title", string? meta = null)
        {
            var row = new RecommendationRow
            {
                Id = Guid.NewGuid(), OrganizationId = Org, WebsiteId = Site, PageUrl = "https://example.com/about", RecommendationType = "TitleMeta", Priority = "High",
                Status = status, Source = "Ai", Title = "Improve title", TagsJson = "[]", CurrentVersion = 1, CreatedAt = Clock.UtcNow, UpdatedAt = Clock.UtcNow,
                AiSuggestionJson = RecommendationJson.Serialize(new StoredAiSuggestion(title, meta, null, null, Clock.UtcNow))
            };
            Recs.Rows.Add(row);
            Recs.Versions.Add(new RecommendationVersionRow
            {
                Id = Guid.NewGuid(), RecommendationId = row.Id, VersionNumber = 1, ContentJson = RecommendationJson.Serialize(RecommendationJson.ToContent(row)), Status = status,
                ChangeSummary = "Created", ChangeSource = "Manual", ChangedAt = Clock.UtcNow
            });
            return row;
        }

        public Task<CmsPreviewResultDto> PreviewAsync(params Guid[] recommendationIds) =>
            Svc.PreviewAsync(Org, User, new CmsPreviewInput(Site, Connection.Id, recommendationIds.Select(i => new CmsPreviewItemInput(i, null)).ToList()));

        public Task<CmsApprovalDto> ApproveAsync(IEnumerable<CmsChangeDto> changes, bool confirmed = true) =>
            Svc.ApproveAsync(Org, User, new CmsApproveInput(Site, changes.Select(c => new CmsApprovalItemInput(c.Id, c.PreviewVersion)).ToList(), confirmed));

        public Task<CmsApplyResultDto> ApplyAsync(CmsApprovalDto approval, string? key = null) =>
            Svc.ApplyAsync(Org, User, new CmsApplyInput(Site, approval.ApprovalId, approval.Changes.Select(c => c.Id).ToList(), key));

        /// <summary>Preview, approve and queue the recommendation's changes; the worker has not run yet.</summary>
        public async Task<CmsApprovalDto> QueueAsync(RecommendationRow rec)
        {
            var preview = await PreviewAsync(rec.Id);
            var approval = await ApproveAsync(preview.Changes);
            await ApplyAsync(approval);
            return approval;
        }

        public Task<int> RunWorkerAsync() => Svc.ProcessPendingAsync(TimeSpan.FromMinutes(1), 10);

        public CmsChangeRow Row(Guid id) => Changes.Rows.Single(r => r.Id == id);
    }

    // ---------------- preview ----------------

    [Fact]
    public async Task Preview_ForApprovedRecommendation_StoresExactBeforeAndAfterAndPublishesNothing()
    {
        var e = new Env();
        var rec = e.SeedRecommendation();

        var result = await e.PreviewAsync(rec.Id);

        var change = result.Changes.Should().ContainSingle().Subject;
        change.BeforeValue.Should().Be("Old title");
        change.ProposedValue.Should().Be("New title");
        change.Status.Should().Be(nameof(CmsChangeStatus.PendingApproval));
        change.PreviewVersion.Should().NotBeNullOrEmpty();
        change.Difference.Changed.Should().BeTrue();
        e.Adapter.Writes.Should().BeEmpty("a preview never publishes");
        e.Audit.Entries.Should().Contain(a => a.Action == CmsAuditActions.PreviewGenerated);
    }

    [Fact]
    public async Task Preview_ForRecommendationThatIsNotApproved_IsSkippedAndNotStored()
    {
        var e = new Env();
        var rec = e.SeedRecommendation(status: "Pending");

        var result = await e.PreviewAsync(rec.Id);

        result.Changes.Should().BeEmpty();
        result.Skipped.Should().ContainSingle();
        e.Changes.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_ForAnotherTenant_IsNotFound()
    {
        var e = new Env();
        var change = (await e.PreviewAsync(e.SeedRecommendation().Id)).Changes.Single();

        var act = () => e.Svc.GetAsync(Guid.NewGuid(), e.Site, change.Id);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    // ---------------- approval ----------------

    [Fact]
    public async Task Approve_WithoutExplicitConfirmation_IsRejected()
    {
        var e = new Env();
        var preview = await e.PreviewAsync(e.SeedRecommendation().Id);

        var act = () => e.ApproveAsync(preview.Changes, confirmed: false);

        await act.Should().ThrowAsync<ValidationException>();
        e.Changes.Rows.Single().Status.Should().Be(nameof(CmsChangeStatus.PendingApproval));
    }

    [Fact]
    public async Task Approve_WithPreviewVersionThatDoesNotMatch_IsRejected()
    {
        var e = new Env();
        var change = (await e.PreviewAsync(e.SeedRecommendation().Id)).Changes.Single();

        var act = () => e.Svc.ApproveAsync(e.Org, e.User, new CmsApproveInput(e.Site, new[] { new CmsApprovalItemInput(change.Id, "not-the-previewed-version") }, true));

        await act.Should().ThrowAsync<ConflictException>();
        e.Changes.Rows.Single().Status.Should().Be(nameof(CmsChangeStatus.PendingApproval));
    }

    [Fact]
    public async Task Approve_WhenPreviewHasExpired_RequiresRefresh()
    {
        var e = new Env();
        var preview = await e.PreviewAsync(e.SeedRecommendation().Id);
        e.Clock.UtcNow = e.Clock.UtcNow.AddMinutes(31);

        var act = () => e.ApproveAsync(preview.Changes);

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Approve_WhenCmsValueChangedSincePreview_DetectsConflictAndNeverApproves()
    {
        var e = new Env();
        var preview = await e.PreviewAsync(e.SeedRecommendation().Id);
        e.Adapter.Fields[TitleKey] = "Edited in the CMS meanwhile";

        var act = () => e.ApproveAsync(preview.Changes);

        await act.Should().ThrowAsync<ConflictException>();
        var row = e.Changes.Rows.Single();
        row.Status.Should().Be(nameof(CmsChangeStatus.ConflictDetected));
        row.ApprovedValue.Should().BeNull();
        e.Audit.Entries.Should().Contain(a => a.Action == CmsAuditActions.PublishingConflict);
    }

    [Fact]
    public async Task Preview_AfterConflict_RefreshesTheChangeAndRequiresNewApproval()
    {
        var e = new Env();
        var rec = e.SeedRecommendation();
        var first = (await e.PreviewAsync(rec.Id)).Changes.Single();
        e.Adapter.Fields[TitleKey] = "Edited in the CMS meanwhile";
        await Assert.ThrowsAsync<ConflictException>(() => e.ApproveAsync(new[] { first }));

        var refreshed = (await e.PreviewAsync(rec.Id)).Changes.Single();

        refreshed.Id.Should().Be(first.Id, "the open change is refreshed, not duplicated");
        refreshed.BeforeValue.Should().Be("Edited in the CMS meanwhile");
        refreshed.PreviewVersion.Should().NotBe(first.PreviewVersion);
        refreshed.Status.Should().Be(nameof(CmsChangeStatus.PendingApproval));
        e.Audit.Entries.Should().Contain(a => a.Action == CmsAuditActions.PreviewRefreshed);
    }

    // ---------------- apply ----------------

    [Fact]
    public async Task Apply_ForChangeThatWasNotApprovedInThisApproval_IsRejected()
    {
        var e = new Env();
        var change = (await e.PreviewAsync(e.SeedRecommendation().Id)).Changes.Single();

        var act = () => e.Svc.ApplyAsync(e.Org, e.User, new CmsApplyInput(e.Site, Guid.NewGuid(), new[] { change.Id }, null));

        await act.Should().ThrowAsync<ConflictException>();
        e.Changes.Rows.Single().Status.Should().Be(nameof(CmsChangeStatus.PendingApproval));
        e.Entitlements.Recorded.Should().BeEmpty();
    }

    [Fact]
    public async Task Apply_WithSameIdempotencyKey_QueuesAndMetersOnlyOnce()
    {
        var e = new Env();
        var approval = await e.ApproveAsync((await e.PreviewAsync(e.SeedRecommendation().Id)).Changes);

        var first = await e.ApplyAsync(approval, "key-1");
        var second = await e.ApplyAsync(approval, "key-1");

        second.Changes.Select(c => c.Id).Should().BeEquivalentTo(first.Changes.Select(c => c.Id));
        e.Changes.Rows.Single().Status.Should().Be(nameof(CmsChangeStatus.Queued));
        e.Entitlements.Recorded.Should().Equal(1L);
    }

    [Fact]
    public async Task Apply_TwiceWithoutKey_DoesNotQueueTheSameChangeAgain()
    {
        var e = new Env();
        var approval = await e.ApproveAsync((await e.PreviewAsync(e.SeedRecommendation().Id)).Changes);
        await e.ApplyAsync(approval);

        var act = () => e.ApplyAsync(approval);

        await act.Should().ThrowAsync<ConflictException>();
        e.Entitlements.Recorded.Should().Equal(1L);
    }

    // ---------------- publishing (worker) ----------------

    [Fact]
    public async Task Worker_PublishesOnlyTheApprovedValue_MarksAppliedAndCompletesTheRecommendation()
    {
        var e = new Env();
        var rec = e.SeedRecommendation();
        var approval = await e.QueueAsync(rec);

        var processed = await e.RunWorkerAsync();

        processed.Should().Be(1);
        var row = e.Row(approval.Changes.Single().Id);
        row.Status.Should().Be(nameof(CmsChangeStatus.Applied));
        row.AppliedAt.Should().NotBeNull();
        e.Adapter.Writes.Should().ContainSingle().Which.Value.Should().Be("New title");
        e.Recs.Rows.Single(r => r.Id == rec.Id).Status.Should().Be(nameof(RecommendationStatus.Completed));
        e.Audit.Entries.Should().Contain(a => a.Action == CmsAuditActions.PublishingSucceeded && a.AfterValue == "New title");
    }

    [Fact]
    public async Task Worker_WhenCmsDoesNotConfirmTheApprovedValue_MarksFailedNotAppliedAndRefundsUsage()
    {
        var e = new Env();
        var rec = e.SeedRecommendation();
        var approval = await e.QueueAsync(rec);
        e.Adapter.WriteEcho = "Something the CMS stored instead";

        await e.RunWorkerAsync();

        var row = e.Row(approval.Changes.Single().Id);
        row.Status.Should().Be(nameof(CmsChangeStatus.Failed));
        row.AppliedAt.Should().BeNull();
        e.Entitlements.Recorded.Should().Equal(1L, -1L);
        e.Recs.Rows.Single(r => r.Id == rec.Id).Status.Should().Be(nameof(RecommendationStatus.Approved));
    }

    [Fact]
    public async Task Worker_WhenCmsValueChangedAfterApproval_DetectsConflictAndNeverOverwrites()
    {
        var e = new Env();
        var approval = await e.QueueAsync(e.SeedRecommendation());
        e.Adapter.Fields[TitleKey] = "Edited after approval";

        await e.RunWorkerAsync();

        e.Row(approval.Changes.Single().Id).Status.Should().Be(nameof(CmsChangeStatus.ConflictDetected));
        e.Row(approval.Changes.Single().Id).ApprovedValue.Should().BeNull("the stale approval is invalidated");
        e.Adapter.Writes.Should().BeEmpty();
        e.Adapter.Fields[TitleKey].Should().Be("Edited after approval");
    }

    [Fact]
    public async Task Worker_WhenWriteTimesOut_FailsWithoutBlindRetry()
    {
        var e = new Env();
        var approval = await e.QueueAsync(e.SeedRecommendation());
        e.Adapter.WriteError = CmsErrorKind.Timeout;

        await e.RunWorkerAsync();
        var second = await e.RunWorkerAsync();

        e.Row(approval.Changes.Single().Id).Status.Should().Be(nameof(CmsChangeStatus.Failed));
        e.Adapter.Writes.Should().ContainSingle("a write with an unknown outcome is not retried automatically");
        second.Should().Be(0);
    }

    [Fact]
    public async Task Worker_PartialBatch_RecordsEachResultSeparately()
    {
        var e = new Env();
        var rec = e.SeedRecommendation(title: "New title", meta: "New meta");
        e.Adapter.WriteError = CmsErrorKind.Rejected;
        e.Adapter.WriteErrorOnlyFor = CmsChangeType.MetaDescription;
        var approval = await e.QueueAsync(rec);

        await e.RunWorkerAsync();

        e.Changes.Rows.Single(r => r.ChangeType == nameof(CmsChangeType.PageTitle)).Status.Should().Be(nameof(CmsChangeStatus.Applied));
        e.Changes.Rows.Single(r => r.ChangeType == nameof(CmsChangeType.MetaDescription)).Status.Should().Be(nameof(CmsChangeStatus.Failed));
        e.Audit.Entries.Should().Contain(a => a.Action == CmsAuditActions.PublishingPartiallySucceeded);
        e.Recs.Rows.Single(r => r.Id == rec.Id).Status.Should().Be(nameof(RecommendationStatus.Approved), "the recommendation completes only when every change is applied");

        var status = await e.Svc.GetStatusAsync(e.Org, e.Site, approval.Changes.First().Id);
        status.Batch.BatchStatus.Should().Be(nameof(CmsChangeStatus.PartiallyApplied));
    }

    // ---------------- rollback ----------------

    private static async Task<Guid> AppliedChangeAsync(Env e)
    {
        var approval = await e.QueueAsync(e.SeedRecommendation());
        await e.RunWorkerAsync();
        return approval.Changes.Single().Id;
    }

    [Fact]
    public async Task Rollback_WhenCmsStillHoldsTheAppliedValue_RestoresTheRecordedBeforeValue()
    {
        var e = new Env();
        var id = await AppliedChangeAsync(e);

        var result = await e.Svc.RollbackAsync(e.Org, e.User, new CmsRollbackInput(e.Site, id, true));

        result.Status.Should().Be(nameof(CmsChangeStatus.RolledBack));
        e.Adapter.Fields[TitleKey].Should().Be("Old title");
        e.Audit.Entries.Should().Contain(a => a.Action == CmsAuditActions.RollbackSucceeded);
    }

    [Fact]
    public async Task Rollback_WhenCmsWasChangedIndependently_IsBlockedAndWritesNothing()
    {
        var e = new Env();
        var id = await AppliedChangeAsync(e);
        e.Adapter.Fields[TitleKey] = "Someone else changed it";
        var writesBefore = e.Adapter.Writes.Count;

        var act = () => e.Svc.RollbackAsync(e.Org, e.User, new CmsRollbackInput(e.Site, id, true));

        await act.Should().ThrowAsync<ConflictException>();
        e.Adapter.Writes.Should().HaveCount(writesBefore);
        e.Row(id).Status.Should().Be(nameof(CmsChangeStatus.Applied));
        e.Audit.Entries.Should().Contain(a => a.Action == CmsAuditActions.RollbackBlocked);
    }

    [Fact]
    public async Task Rollback_WhenProviderDoesNotSupportIt_IsRejectedNeverSimulated()
    {
        var e = new Env();
        var id = await AppliedChangeAsync(e);
        e.Adapter.SupportsRollback = false;

        var act = () => e.Svc.RollbackAsync(e.Org, e.User, new CmsRollbackInput(e.Site, id, true));

        await act.Should().ThrowAsync<ConflictException>();
        e.Row(id).Status.Should().Be(nameof(CmsChangeStatus.Applied));
    }
}
