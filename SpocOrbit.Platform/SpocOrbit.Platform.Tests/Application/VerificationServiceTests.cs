using SpocOrbit.Platform.Application.Configuration;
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

/// <summary>BE-FIX-002: request validation order, idempotency, the single active run and quotas.</summary>
public class VerificationServiceTests
{
    private static readonly Guid OrgId = Guid.NewGuid();
    private static readonly Guid WebsiteId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();

    private static ProblemDetailRow Finding(string ruleCode = "SEO_TITLE_MISSING", string url = "https://example.com/") => new()
    {
        Id = Guid.NewGuid(), Source = "Seo", WebsiteId = WebsiteId, WebsiteName = "Example", RuleCode = ruleCode, Category = "Content",
        Severity = 1, Url = url, Description = "d", Fingerprint = "fp-" + ruleCode, IsCurrent = true
    };

    private sealed class Harness
    {
        public FakeRunRepo Runs { get; } = new();
        public ProblemDetailRow Detail { get; }
        public VerificationService Svc { get; }

        public Harness(ProblemDetailRow? detail = null, bool verified = true, VerificationOptions? options = null)
        {
            Detail = detail ?? Finding();
            Svc = new VerificationService(new FakeFixProblems { Detail = Detail, OwnerOrganizationId = OrgId },
                new FakeWebsiteRepo(OrgId, WebsiteId, verified), Runs, new FakeEntitlements(true), options ?? new VerificationOptions(),
                new FixedClock(), NullLogger<VerificationService>.Instance);
        }

        public Task<VerificationRequestResultDto> Request(string? key, Guid? findingId = null) =>
            Svc.RequestAsync(OrgId, UserId, ProblemSource.Seo, findingId ?? Detail.Id, key);
    }

    [Fact]
    public async Task Request_WithoutIdempotencyKey_Is428()
    {
        var h = new Harness();

        await h.Invoking(x => x.Request(null)).Should().ThrowAsync<PreconditionRequiredException>();
        await h.Invoking(x => x.Request(new string('k', VerificationLimits.MaxIdempotencyKeyLength + 1))).Should().ThrowAsync<ValidationException>();
        h.Runs.Runs.Should().BeEmpty();
    }

    [Fact]
    public async Task Request_NewKey_QueuesOneRun_AndTheSameKeyReplaysIt()
    {
        var h = new Harness();

        var first = await h.Request("key-1");
        var again = await h.Request("key-1");

        first.Replayed.Should().BeFalse();
        first.Run.Status.Should().Be(VerificationRunStatus.Queued);
        first.Run.Strategy.Should().Be(VerificationStrategy.PageRule);
        first.Run.RuleVersion.Should().Be(VerificationRuleRegistry.SeoRuleVersion);
        again.Replayed.Should().BeTrue();
        again.Run.Id.Should().Be(first.Run.Id);
        h.Runs.Runs.Should().HaveCount(1);
    }

    [Fact]
    public async Task Request_KeyUsedForAnotherProblem_Is422KeyReused()
    {
        var h = new Harness();
        await h.Request("key-1");
        h.Runs.Runs[0].FindingId = Guid.NewGuid(); // the stored run belongs to a different problem

        var ex = (await h.Invoking(x => x.Request("key-1")).Should().ThrowAsync<ValidationException>()).Which;

        ex.Errors["code"].Should().Contain(VerificationErrorCodes.KeyReused);
    }

    [Fact]
    public async Task Request_WhileARunIsActive_ReturnsItInsteadOfStartingAnother()
    {
        var h = new Harness();
        var first = await h.Request("key-1");

        var second = await h.Request("key-2");

        second.AlreadyRunning.Should().BeTrue();
        second.Run.Id.Should().Be(first.Run.Id);
        h.Runs.Runs.Should().HaveCount(1);
    }

    [Fact]
    public async Task Request_ForARuleThatCannotBeRecheckedOnOnePage_Is422NotSupported()
    {
        var h = new Harness(Finding("SEO_NO_INTERNAL_LINKS"));

        var ex = (await h.Invoking(x => x.Request("key-1")).Should().ThrowAsync<ValidationException>()).Which;

        ex.Errors["code"].Should().Contain(VerificationErrorCodes.NotSupported);
        h.Runs.Runs.Should().BeEmpty();
    }

    [Fact]
    public async Task Request_UnverifiedWebsite_OnlyAllowsTheStartPage()
    {
        var h = new Harness(Finding(url: "https://example.com/pricing"), verified: false);

        var ex = (await h.Invoking(x => x.Request("key-1")).Should().ThrowAsync<ValidationException>()).Which;

        ex.Errors["code"].Should().Contain(VerificationErrorCodes.PageNotAllowed);
    }

    [Fact]
    public async Task Request_OverTheWebsiteHourlyQuota_Is429()
    {
        var h = new Harness(options: new VerificationOptions { MaxRequestsPerWebsitePerHour = 30 });
        h.Runs.RequestCount = 30;

        var ex = (await h.Invoking(x => x.Request("key-1")).Should().ThrowAsync<RateLimitedException>()).Which;

        ex.RetryAfterSeconds.Should().BeGreaterThan(0);
        h.Runs.Runs.Should().BeEmpty();
    }

    [Fact]
    public async Task Request_ForAnotherOrganizationsProblem_Is404()
    {
        var h = new Harness();

        await h.Invoking(x => x.Svc.RequestAsync(Guid.NewGuid(), UserId, ProblemSource.Seo, x.Detail.Id, "key-1"))
            .Should().ThrowAsync<NotFoundException>();
    }
}
