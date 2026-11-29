using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Models.Verification;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Application.Verification;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-FIX-002: a problem cannot be set to Resolved directly, and a run's result is applied only once.</summary>
public class ProblemResolutionServiceTests
{
    private static readonly Guid OrgId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();

    private static readonly ProblemDetailRow Finding = new()
    {
        Id = Guid.NewGuid(), Source = "Seo", WebsiteId = Guid.NewGuid(), WebsiteName = "Example", RuleCode = "SEO_TITLE_MISSING",
        Category = "Content", Severity = 1, Url = "https://example.com/", Description = "d", Fingerprint = "fp-1", IsCurrent = true
    };

    private static VerificationRunRow Run() => new()
    {
        Id = Guid.NewGuid(), OrganizationId = OrgId, Strategy = VerificationStrategy.PageRule, Attempt = 1, CreatedAt = DateTimeOffset.UtcNow
    };

    private sealed class Harness
    {
        public FakeRunRepo Runs { get; } = new();
        public FakeFixCenterRepo Audit { get; } = new();
        public ProblemResolutionService Svc { get; }

        public Harness() => Svc = new ProblemResolutionService(Runs, new FakeFixProblems { Detail = Finding, OwnerOrganizationId = OrgId },
            Audit, NullLogger<ProblemResolutionService>.Instance);
    }

    [Fact]
    public async Task RejectDirectResolve_AuditsTheAttempt_AndAnswers409WithTheVerifyUrl()
    {
        var h = new Harness();

        var ex = (await h.Invoking(x => x.Svc.RejectDirectResolveAsync(OrgId, UserId, ProblemSource.Seo, Finding.Id))
            .Should().ThrowAsync<VerificationRequiredException>()).Which;

        ex.Message.Should().Contain(VerificationRequiredException.ErrorCode);
        ex.VerifyUrl.Should().Be($"/api/v1/problems/Seo/{Finding.Id}/verifications");
        var audit = h.Audit.Audit.Should().ContainSingle().Subject;
        audit.Action.Should().Be(VerificationAuditActions.ResolutionAttemptRejected);
        audit.Fingerprint.Should().Be(Finding.Fingerprint);
        audit.ActorUserId.Should().Be(UserId);
    }

    [Fact]
    public async Task RejectDirectResolve_ForAnotherOrganization_Is404_AndWritesNoAudit()
    {
        var h = new Harness();

        await h.Invoking(x => x.Svc.RejectDirectResolveAsync(Guid.NewGuid(), UserId, ProblemSource.Seo, Finding.Id))
            .Should().ThrowAsync<NotFoundException>();
        h.Audit.Audit.Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyRunResult_PassesTheResultToTheOneAtomicStatement_AndReportsNotAppliedForARepeat()
    {
        var h = new Harness();
        var run = Run();

        var first = await h.Svc.ApplyRunResultAsync(run, RunOutcome.Passed, null, "ok", "{}", null);
        h.Runs.CompleteResult = ResolutionEffect.NotApplied; // the same attempt finishing a second time
        var second = await h.Svc.ApplyRunResultAsync(run, RunOutcome.Passed, null, "ok", "{}", null);

        first.Should().Be(ResolutionEffect.Resolved);
        second.Should().Be(ResolutionEffect.NotApplied);
        h.Runs.Completions.Should().HaveCount(2).And.OnlyContain(c => c.RunId == run.Id && c.Attempt == run.Attempt && c.Outcome == RunOutcome.Passed);
    }
}
