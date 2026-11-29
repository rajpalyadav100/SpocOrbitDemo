using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Seo.Recommendations;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-ON-011: recommendation service behaviour (rule generation idempotency, tenant isolation, workflow, versions, bulk) using in-memory fakes (no DB).</summary>
public sealed class RecommendationServiceTests
{
    private sealed class Env
    {
        public readonly Guid Org = Guid.NewGuid();
        public readonly Guid Actor = Guid.NewGuid();
        public readonly RecFakeRepo Repo = new();
        public readonly RecFakeWebsites Sites = new();
        public readonly RecFakeRuns Runs = new();
        public readonly RecFakeFixCenter FixCenter = new();
        public readonly RecFakeRequests Requests = new();
        public readonly Guid Site;
        public readonly RecommendationService Svc;

        public Env()
        {
            Site = Sites.Seed(Org);
            Svc = new RecommendationService(Repo, new RecFakeSettings(), new RecFakeAiUsage(), Requests, Sites, Runs, new RecFakeOrgs(), FixCenter,
                new RecFixedClock(new DateTimeOffset(2026, 11, 9, 0, 0, 0, TimeSpan.Zero)), NullLogger<RecommendationService>.Instance);
        }

        /// <summary>Seeds a stored recommendation with its version 1 (as the SQL repository would have written it).</summary>
        public RecommendationRow Seed(string status = "Pending", string title = "Original")
        {
            var row = new RecommendationRow
            {
                Id = Guid.NewGuid(), OrganizationId = Org, WebsiteId = Site, PageUrl = "https://example.com/a", RecommendationType = "TitleMeta", Priority = "Medium",
                Status = status, Source = "Rule", Title = title, TagsJson = "[]", CurrentVersion = 1, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
            };
            Repo.Rows.Add(row);
            Repo.Versions.Add(new RecommendationVersionRow
            {
                Id = Guid.NewGuid(), RecommendationId = row.Id, VersionNumber = 1, ContentJson = RecommendationJson.Serialize(RecommendationJson.ToContent(row)), Status = status,
                ChangeSummary = "Created", ChangeSource = "Manual", ChangedAt = DateTimeOffset.UtcNow
            });
            return row;
        }

        public CreateRecommendationInput NewInput(string pageUrl = "https://example.com/a", AiSuggestionInput? ai = null, bool fixTask = false, IReadOnlyList<Guid>? findings = null) =>
            new(Site, null, pageUrl, "TitleMeta", "High", "Fix the title", "note", null, null, null, fixTask, findings, ai);
    }

    [Fact]
    public async Task GenerateRules_IsDeterministicIdempotentAndGroupsFindingsPerPageAndType()
    {
        var e = new Env();
        var job = e.Runs.Seed(e.Org, e.Site);
        var page = Guid.NewGuid();
        e.Repo.RuleInputs.AddRange(new[]
        {
            new RuleInputRow { FindingId = Guid.NewGuid(), RuleCode = "SEO_TITLE_SHORT", Severity = 1, CrawlPageId = page, PageUrl = "https://example.com/a", Description = "Title is short." },
            new RuleInputRow { FindingId = Guid.NewGuid(), RuleCode = "SEO_META_DESC_MISSING", Severity = 2, CrawlPageId = page, PageUrl = "https://example.com/a", Description = "No meta description." },
            new RuleInputRow { FindingId = Guid.NewGuid(), RuleCode = "SEO_CANONICAL_MISSING", Severity = 1, CrawlPageId = page, PageUrl = "https://example.com/a" }
        });

        var first = await e.Svc.GenerateRulesAsync(e.Org, e.Actor, e.Site, job.Id);
        var second = await e.Svc.GenerateRulesAsync(e.Org, e.Actor, e.Site, job.Id);

        first.Created.Should().Be(1);
        first.UnmappedFindings.Should().Be(1);
        second.Created.Should().Be(0);
        second.AlreadyExisting.Should().Be(1);
        var rec = e.Repo.Rows.Should().ContainSingle().Subject;
        rec.Source.Should().Be("Rule");
        rec.RecommendationType.Should().Be("TitleMeta");   // title and meta description are one UI type
        rec.Priority.Should().Be("High");                    // highest severity of the grouped findings
        RecommendationJson.Guids(rec.FindingIdsJson).Should().HaveCount(2);
        e.Repo.Versions.Should().ContainSingle();            // version 1 written with the record
    }

    [Fact]
    public async Task GenerateRules_ForAnotherTenantsWebsite_ThrowsNotFound()
    {
        var e = new Env();
        var job = e.Runs.Seed(e.Org, e.Site);

        var act = () => e.Svc.GenerateRulesAsync(Guid.NewGuid(), e.Actor, e.Site, job.Id);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Get_RecommendationOfAnotherTenant_ThrowsNotFound()
    {
        var e = new Env();
        var rec = e.Seed();

        var act = () => e.Svc.GetAsync(Guid.NewGuid(), e.Site, rec.Id);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Create_SetsTheSourceOnTheServerAndStartsPending()
    {
        var e = new Env();

        var manual = await e.Svc.CreateAsync(e.Org, e.Actor, e.NewInput());
        var withAi = await e.Svc.CreateAsync(e.Org, e.Actor, e.NewInput(ai: new AiSuggestionInput("<b>New title</b>", "New meta", "Body")));

        manual.Source.Should().Be("Manual");
        manual.Status.Should().Be("Pending");
        withAi.Source.Should().Be("Ai");                                   // never Rule, whatever the client sends
        withAi.AiSuggestion!.Title.Should().Be("New title");               // plain text only: tags are stripped
        withAi.HasSuggestion.Should().BeTrue();
    }

    [Fact]
    public async Task Create_ForAUrlOutsideTheWebsiteDomain_IsRejected()
    {
        var e = new Env();

        var act = () => e.Svc.CreateAsync(e.Org, e.Actor, e.NewInput(pageUrl: "https://evil.example.net/a"));

        await act.Should().ThrowAsync<ValidationException>();
        e.Repo.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task Create_WithFixTask_CreatesTheFixCenterItemForTheLinkedFinding()
    {
        var e = new Env();
        var finding = new FindingRow { Id = Guid.NewGuid(), RuleCode = "SEO_TITLE_SHORT", Severity = 1, Url = "https://example.com/a" };
        e.Repo.Findings.Add(finding);

        var created = await e.Svc.CreateAsync(e.Org, e.Actor, e.NewInput(fixTask: true, findings: new[] { finding.Id }));

        created.LinkedIssueIds.Should().Equal(finding.Id);
        e.FixCenter.MarkedFindings.Should().Equal(finding.Id);
    }

    [Fact]
    public async Task Approve_ChangesOnlyStateAndAppendsAVersion()
    {
        var e = new Env();
        var rec = e.Seed();

        var result = await e.Svc.TransitionAsync(e.Org, e.Actor, e.Site, rec.Id, RecommendationStatus.Approved, false);

        result.Status.Should().Be("Approved");
        result.Version.Should().Be(2);
        result.Title.Should().Be("Original");              // content untouched: approval is a state change only
        e.Repo.Versions.Should().HaveCount(2);
    }

    [Fact]
    public async Task InvalidTransition_ThrowsConflictAndWritesNothing()
    {
        var e = new Env();
        var rec = e.Seed(status: "Dismissed");

        var act = () => e.Svc.TransitionAsync(e.Org, e.Actor, e.Site, rec.Id, RecommendationStatus.Approved, false);

        await act.Should().ThrowAsync<ConflictException>();
        e.Repo.Versions.Should().ContainSingle();
    }

    [Fact]
    public async Task Update_OfAnApprovedRecommendation_ThrowsConflict()
    {
        var e = new Env();
        var rec = e.Seed(status: "Approved");

        var act = () => e.Svc.UpdateAsync(e.Org, e.Actor, e.Site, rec.Id, new UpdateRecommendationInput(null, null, "Edited", null, null, null, null, false, null, null));

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Restore_CreatesANewVersionAndNeverOverwritesHistory()
    {
        var e = new Env();
        var rec = e.Seed(title: "Original");
        var v1 = e.Repo.Versions.Single();
        var v1Json = v1.ContentJson;

        await e.Svc.UpdateAsync(e.Org, e.Actor, e.Site, rec.Id, new UpdateRecommendationInput(null, null, "Edited", null, null, null, null, false, null, null));
        var restored = await e.Svc.RestoreVersionAsync(e.Org, e.Actor, e.Site, rec.Id, v1.Id);

        restored.Title.Should().Be("Original");
        restored.Version.Should().Be(3);
        e.Repo.Versions.Should().HaveCount(3);
        e.Repo.Versions.Single(v => v.VersionNumber == 1).ContentJson.Should().Be(v1Json);   // the historical version is untouched
        e.Repo.Versions.Single(v => v.VersionNumber == 3).ChangeSummary.Should().Be("Restored from version 1");
    }

    [Fact]
    public async Task Bulk_ReturnsAnIndividualResultForEveryIdAndNeverSkipsFailures()
    {
        var e = new Env();
        var ok = e.Seed();
        var done = e.Seed(status: "Completed");
        var missing = Guid.NewGuid();

        var result = await e.Svc.BulkAsync(e.Org, e.Actor, new BulkRecommendationInput(e.Site, "approve", new[] { ok.Id, done.Id, missing }, null, null));

        result.Total.Should().Be(3);
        result.Succeeded.Should().Be(1);
        result.Failed.Should().Be(2);
        result.Results.Single(i => i.Id == ok.Id).Success.Should().BeTrue();
        result.Results.Where(i => !i.Success).Should().OnlyContain(i => !string.IsNullOrWhiteSpace(i.Error));
        e.Repo.Rows.Single(r => r.Id == ok.Id).Status.Should().Be("Approved");
        e.Repo.Rows.Single(r => r.Id == done.Id).Status.Should().Be("Completed");
    }

    // ---- GAP-31: Idempotency-Key on create / bulk / restore ----

    [Fact]
    public async Task Create_TwiceWithTheSameKey_CreatesOneRecordAndReturnsTheFirstResult()
    {
        var e = new Env();

        var first = await e.Svc.CreateAsync(e.Org, e.Actor, e.NewInput(), "key-1");
        var retry = await e.Svc.CreateAsync(e.Org, e.Actor, e.NewInput(), "key-1");

        e.Repo.Rows.Should().ContainSingle();
        e.Repo.Versions.Should().ContainSingle();
        retry.Id.Should().Be(first.Id);
        retry.Version.Should().Be(first.Version);
    }

    [Fact]
    public async Task Create_SameKeyWithADifferentPayload_ThrowsConflictAndCreatesNothing()
    {
        var e = new Env();
        await e.Svc.CreateAsync(e.Org, e.Actor, e.NewInput(), "key-1");

        var act = () => e.Svc.CreateAsync(e.Org, e.Actor, e.NewInput(pageUrl: "https://example.com/b"), "key-1");

        await act.Should().ThrowAsync<ConflictException>();
        e.Repo.Rows.Should().ContainSingle();
    }

    [Fact]
    public async Task Create_SameKeyInAnotherOrganization_IsNotReplayed()
    {
        var e = new Env();
        var otherOrg = Guid.NewGuid();
        var otherSite = e.Sites.Seed(otherOrg);
        var mine = await e.Svc.CreateAsync(e.Org, e.Actor, e.NewInput(), "key-1");

        var theirs = await e.Svc.CreateAsync(otherOrg, e.Actor, e.NewInput() with { WebsiteId = otherSite }, "key-1");

        theirs.Id.Should().NotBe(mine.Id);
        e.Repo.Rows.Should().HaveCount(2);
    }

    [Fact]
    public async Task Bulk_TwiceWithTheSameKey_AppliesOnceAndReplaysTheFirstResult()
    {
        var e = new Env();
        var rec = e.Seed();
        var input = new BulkRecommendationInput(e.Site, "approve", new[] { rec.Id }, null, null);

        var first = await e.Svc.BulkAsync(e.Org, e.Actor, input, "bulk-1");
        var retry = await e.Svc.BulkAsync(e.Org, e.Actor, input, "bulk-1");

        first.Succeeded.Should().Be(1);
        retry.Should().BeEquivalentTo(first);                          // without the key the retry would report Approved -> Approved as a failure
        e.Repo.Versions.Should().HaveCount(2);                         // seed + one approval, not two
    }

    [Fact]
    public async Task Restore_TwiceWithTheSameKey_AppendsOneVersion()
    {
        var e = new Env();
        var rec = e.Seed(title: "Original");
        var v1 = e.Repo.Versions.Single();
        await e.Svc.UpdateAsync(e.Org, e.Actor, e.Site, rec.Id, new UpdateRecommendationInput(null, null, "Edited", null, null, null, null, false, null, null));

        var first = await e.Svc.RestoreVersionAsync(e.Org, e.Actor, e.Site, rec.Id, v1.Id, "restore-1");
        var retry = await e.Svc.RestoreVersionAsync(e.Org, e.Actor, e.Site, rec.Id, v1.Id, "restore-1");

        retry.Version.Should().Be(first.Version);
        e.Repo.Versions.Should().HaveCount(3);
    }

    // ---- GAP-31: tag filter ----

    [Fact]
    public async Task List_WithTag_ReturnsOnlyRecommendationsCarryingTheTag()
    {
        var e = new Env();
        var tagged = await e.Svc.CreateAsync(e.Org, e.Actor, e.NewInput() with { Tags = new[] { "Homepage" } });
        await e.Svc.CreateAsync(e.Org, e.Actor, e.NewInput() with { Tags = new[] { "blog" } });

        var page = await e.Svc.ListAsync(e.Org, new RecommendationFilter(e.Site, null, null, null, null, null, null, null, null, null, null, null, null, true, " homepage "), 1, 10);

        page.Items.Should().ContainSingle().Which.Id.Should().Be(tagged.Id);
    }

    // ---- GAP-31: expectedImpact ----

    [Fact]
    public async Task GenerateRules_FillsExpectedImpactFromSeverityAndAffectedPageCount()
    {
        var e = new Env();
        var job = e.Runs.Seed(e.Org, e.Site);
        e.Repo.RuleInputs.AddRange(new[]
        {
            new RuleInputRow { FindingId = Guid.NewGuid(), RuleCode = "SEO_META_DESC_MISSING", Severity = 2, CrawlPageId = Guid.NewGuid(), PageUrl = "https://example.com/a" },
            new RuleInputRow { FindingId = Guid.NewGuid(), RuleCode = "SEO_META_DESC_MISSING", Severity = 2, CrawlPageId = Guid.NewGuid(), PageUrl = "https://example.com/b" }
        });

        await e.Svc.GenerateRulesAsync(e.Org, e.Actor, e.Site, job.Id);
        var detail = await e.Svc.GetAsync(e.Org, e.Site, e.Repo.Rows[0].Id);

        detail.ExpectedImpact.Should().Be("High impact: resolves an error-level SEO issue on this page. The same issue affects 2 pages in this audit.");
    }

    [Fact]
    public async Task Create_WithoutLinkedFindings_HasNoExpectedImpact()
    {
        var e = new Env();

        var created = await e.Svc.CreateAsync(e.Org, e.Actor, e.NewInput());

        created.ExpectedImpact.Should().BeNull();                      // the UI hides the impact field
    }
}
