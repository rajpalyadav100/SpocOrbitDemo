using System.Text.Json;
using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Fixes;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-FIX-001 review marks, copy events and activity: permissions, concurrency, audit content and tenant isolation.</summary>
public class FixCenterServiceTests
{
    private static readonly Guid OrgId = Guid.NewGuid();
    private static readonly Guid WebsiteId = Guid.NewGuid();
    private static readonly Guid Marker = Guid.NewGuid();
    private static readonly Guid Assignee = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid Admin = Guid.NewGuid();

    private static readonly ProblemDetailRow Finding = new()
    {
        Id = Guid.NewGuid(), Source = "Accessibility", WebsiteId = WebsiteId, WebsiteName = "Example", RuleCode = "A11Y_IMAGE_ALT",
        Category = "Accessibility", Severity = 2, Url = "https://example.com/", Description = "d", Fingerprint = "fp-1", IsCurrent = true
    };

    private sealed class Harness
    {
        public FakeFixCenterRepo Center { get; } = new();
        public FakeOrganizationRepo Orgs { get; } = new();
        public FixCenterService Svc { get; }

        public Harness()
        {
            Orgs.Roles[Marker] = (int)OrganizationRole.Member;
            Orgs.Roles[Assignee] = (int)OrganizationRole.Member;
            Orgs.Roles[Stranger] = (int)OrganizationRole.Member;
            Orgs.Roles[Admin] = (int)OrganizationRole.Admin;

            Svc = new FixCenterService(Center, new FakeFixRepo(Center), new FakeFixProblems { Detail = Finding, OwnerOrganizationId = OrgId },
                Orgs, new FakeRuleCatalog(AccessibilityRuleSet.Empty), new FixedClock());
        }

        public Task<ReviewMarkResult> MarkAsync(Guid user, string? note = null, Guid? assignee = null, string? ifMatch = null) =>
            Svc.UpsertReviewMarkAsync(OrgId, user, ProblemSource.Accessibility, Finding.Id, note, assignee, ifMatch);
    }

    [Fact]
    public async Task Mark_CreatesOneActiveMark_AndRepeatingItUnchangedIsIdempotent()
    {
        var h = new Harness();

        var first = await h.MarkAsync(Marker, "Need marketing to confirm", Assignee);
        var again = await h.MarkAsync(Stranger);

        first.Created.Should().BeTrue();
        again.Created.Should().BeFalse();
        again.Mark.MarkId.Should().Be(first.Mark.MarkId);
        h.Center.Marks.Should().ContainSingle();
    }

    [Fact]
    public async Task Mark_AssigneeWhoIsNotAMember_IsRejected()
    {
        var h = new Harness();

        var act = async () => await h.MarkAsync(Marker, assignee: Guid.NewGuid());

        (await act.Should().ThrowAsync<ValidationException>()).Which.Errors["assigneeUserId"][0].Should().StartWith("FIX.ASSIGNEE_NOT_MEMBER");
        h.Center.Marks.Should().BeEmpty();
    }

    [Fact]
    public async Task Update_NeedsTheCurrentETag_Missing428_Stale412_Current200()
    {
        var h = new Harness();
        var created = await h.MarkAsync(Marker, "first note");

        var missing = async () => await h.MarkAsync(Marker, "changed note");
        await missing.Should().ThrowAsync<PreconditionRequiredException>();

        var stale = async () => await h.MarkAsync(Marker, "changed note", ifMatch: "\"AAAAAAAAAAA=\"");
        await stale.Should().ThrowAsync<PreconditionFailedException>();

        var updated = await h.MarkAsync(Marker, "changed note", ifMatch: $"\"{created.Mark.ETag}\"");
        updated.Mark.Note.Should().Be("changed note");
        updated.Mark.ETag.Should().NotBe(created.Mark.ETag);
    }

    [Fact]
    public async Task Clear_IsAllowedForTheMarkerTheAssigneeAndAdmins_ButNotForOtherMembers()
    {
        var h = new Harness();
        var created = await h.MarkAsync(Marker, assignee: Assignee);
        var etag = created.Mark.ETag;

        var denied = async () => await h.Svc.ClearReviewMarkAsync(OrgId, Stranger, ProblemSource.Accessibility, Finding.Id, etag);
        await denied.Should().ThrowAsync<ForbiddenException>();

        await h.Svc.ClearReviewMarkAsync(OrgId, Admin, ProblemSource.Accessibility, Finding.Id, etag);

        h.Center.Marks.Single().State.Should().Be("Cleared");
        h.Center.Audit.Should().Contain(a => a.Action == "ReviewCleared");

        // Re-marking after a clear starts a fresh mark (history is kept).
        (await h.MarkAsync(Assignee)).Created.Should().BeTrue();
        h.Center.Marks.Should().HaveCount(2);
    }

    [Fact]
    public async Task Marking_AnotherOrganizationsProblem_IsNotFound()
    {
        var h = new Harness();

        var act = async () => await h.Svc.UpsertReviewMarkAsync(Guid.NewGuid(), Marker, ProblemSource.Accessibility, Finding.Id, null, null, null);

        await act.Should().ThrowAsync<NotFoundException>();
        h.Center.Marks.Should().BeEmpty();
    }

    [Fact]
    public async Task Audit_NeverContainsNoteText_AndActivityWordingIsServerGenerated()
    {
        var h = new Harness();
        await h.MarkAsync(Marker, "secret customer note", Assignee);

        var details = h.Center.Audit.Single(a => a.Action == "MarkedForReview").DetailsJson;
        var activity = await h.Svc.GetActivityAsync(OrgId, ProblemSource.Accessibility, Finding.Id, 1, 25);

        details.Should().NotContain("secret");
        activity.Items.Should().OnlyContain(i => !i.Text.Contains("secret"));
    }

    private async Task<(Harness Harness, FixRecommendationRow Recommendation)> HarnessWithRecommendationAsync(string fingerprint = "fp-1")
    {
        var h = new Harness();
        var examples = JsonSerializer.Serialize(new[]
        {
            new CodeExampleDto("el-1", "Element 1", "html", "<img>", false, "<img alt=\"[Describe]\">", null,
                new[] { new PlaceholderDto("[Describe]", "hint") }, null)
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        var row = await h.Center.AddRecommendationAsync(OrgId, new NewFixRecommendation(WebsiteId, "Accessibility", Finding.Id, fingerprint,
            "Accessibility", "A11Y_IMAGE_ALT", "fix.a11y.image_alt", 1, "hash", "ContentChange", 60, "Medium", "[]", "Required", "[]", "impact",
            "[]", examples, "{}", "[]", "{}", 1, 1, true, "impact", null, null));
        return (h, row);
    }

    [Fact]
    public async Task Copy_IsAuditedOncePerMinute_WithoutTheCode()
    {
        var (h, rec) = await HarnessWithRecommendationAsync();

        await h.Svc.RecordCopyAsync(OrgId, Marker, ProblemSource.Accessibility, Finding.Id, rec.Id, "el-1");
        await h.Svc.RecordCopyAsync(OrgId, Marker, ProblemSource.Accessibility, Finding.Id, rec.Id, "el-1");

        var copies = h.Center.Audit.Where(a => a.Action == "CodeCopied").ToList();
        copies.Should().ContainSingle();
        copies[0].DetailsJson.Should().NotContain("alt=");
    }

    [Fact]
    public async Task Copy_OfAnUnknownExample_OrOfAnotherProblemsRecommendation_IsRejected()
    {
        var (h, rec) = await HarnessWithRecommendationAsync();
        var (_, other) = await HarnessWithRecommendationAsync(fingerprint: "fp-other");

        var unknownExample = async () => await h.Svc.RecordCopyAsync(OrgId, Marker, ProblemSource.Accessibility, Finding.Id, rec.Id, "el-9");
        await unknownExample.Should().ThrowAsync<ValidationException>();

        var foreign = async () => await h.Svc.RecordCopyAsync(OrgId, Marker, ProblemSource.Accessibility, Finding.Id, other.Id, "el-1");
        await foreign.Should().ThrowAsync<NotFoundException>();
    }
}
