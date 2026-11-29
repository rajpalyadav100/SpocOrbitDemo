using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Verification;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Application.Verification;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-FIX-002: the re-check outcomes (pass / fail / each inconclusive reason), retries and the cache hint.</summary>
public class VerificationExecutionTests
{
    private static readonly Guid OrgId = Guid.NewGuid();
    private static readonly Guid WebsiteId = Guid.NewGuid();
    private const string PageUrl = "https://example.com/pricing";

    private const string AxeViolationJson =
        """
        { "testEngine": { "name": "axe-core", "version": "4.13.0" },
          "violations": [ { "id": "color-contrast", "impact": "serious", "tags": ["wcag2aa"],
                            "nodes": [ { "html": "<p>Hi</p>", "target": ["p.muted"] } ] } ],
          "incomplete": [] }
        """;

    private const string AxeCleanJson = """{ "testEngine": { "name": "axe-core", "version": "4.13.0" }, "violations": [], "incomplete": [] }""";

    private static VerificationRunRow SeoRun(int attempt = 3) => new()
    {
        Id = Guid.NewGuid(), OrganizationId = OrgId, WebsiteId = WebsiteId, Source = "Seo", FindingId = Guid.NewGuid(),
        Fingerprint = "fp", RuleCode = "SEO_TITLE_MISSING", Strategy = VerificationStrategy.PageRule, RuleVersion = "seo-1", Url = PageUrl,
        Status = VerificationRunStatus.Running, Attempt = attempt, MaxAttempts = 3, RequestedByUserId = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow
    };

    private static VerificationRunRow AxeRun() => new()
    {
        Id = Guid.NewGuid(), OrganizationId = OrgId, WebsiteId = WebsiteId, Source = "Accessibility", FindingId = Guid.NewGuid(),
        Fingerprint = AxeResultMapper.Fingerprint(WebsiteId, UrlNormalizer.Normalize(PageUrl)!, "A11Y_COLOR_CONTRAST", A11yReviewType.Automated),
        RuleCode = "A11Y_COLOR_CONTRAST", Strategy = VerificationStrategy.AxeRule, RuleVersion = "axe-1", Url = PageUrl,
        Status = VerificationRunStatus.Running, Attempt = 3, MaxAttempts = 3, RequestedByUserId = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow
    };

    private sealed class Harness
    {
        public FakeRunRepo Runs { get; } = new();
        public FakeResolution Resolution { get; } = new();
        public VerificationExecutionService Svc { get; }

        public Harness(FetchedPage? page = null, ISeoRuleEngine? engine = null, IBrowserPageRenderer? renderer = null)
        {
            var rules = new AccessibilityRuleSet(new[] { FakeRuleCatalog.Rule("color-contrast", "A11Y_COLOR_CONTRAST", "Contrast") });
            Svc = new VerificationExecutionService(new FakeWebsiteRepo(OrgId, WebsiteId, verified: true),
                new FakeFetcherResolver(page ?? new FetchedPage(PageUrl, 200, "<html></html>", null)), engine ?? new FakeSeoEngine(),
                renderer ?? new FakeAxeRenderer(AxeCleanJson), new FakeRuleCatalog(rules), new AccessibilityOptions(), Runs, Resolution,
                new VerificationOptions(), NullLogger<VerificationExecutionService>.Instance);
        }
    }

    [Fact]
    public async Task PageRule_RuleNoLongerFires_Passes()
    {
        var h = new Harness();

        await h.Svc.ExecuteAsync(SeoRun());

        h.Resolution.Applied.Should().ContainSingle().Which.Outcome.Should().Be(RunOutcome.Passed);
    }

    [Fact]
    public async Task PageRule_RuleStillFires_Fails()
    {
        var h = new Harness(engine: new FakeSeoEngine("SEO_TITLE_MISSING"));

        await h.Svc.ExecuteAsync(SeoRun());

        var applied = h.Resolution.Applied.Should().ContainSingle().Subject;
        applied.Outcome.Should().Be(RunOutcome.Failed);
        applied.Reason.Should().Be(VerificationReason.StillDetected);
    }

    [Theory]
    [InlineData(404, VerificationReason.PageStatusError)]
    [InlineData(403, VerificationReason.BlockedBySite)]
    public async Task PageRule_ErrorStatus_IsInconclusive_NeverAPass(int status, string reason)
    {
        var h = new Harness(new FetchedPage(PageUrl, status, null, null));

        await h.Svc.ExecuteAsync(SeoRun());

        var applied = h.Resolution.Applied.Should().ContainSingle().Subject;
        applied.Outcome.Should().Be(RunOutcome.Inconclusive);
        applied.Reason.Should().Be(reason);
    }

    [Fact]
    public async Task PageRule_RedirectToAnotherSite_IsInconclusive()
    {
        var h = new Harness(new FetchedPage("https://elsewhere.example.net/", 200, "<html></html>", null));

        await h.Svc.ExecuteAsync(SeoRun());

        h.Resolution.Applied.Should().ContainSingle().Which.Reason.Should().Be(VerificationReason.PageRedirectedOffDomain);
    }

    [Fact]
    public async Task PageRule_FetchFailure_IsRequeuedWhileAttemptsRemain_ThenInconclusive()
    {
        var failing = new FetchedPage(PageUrl, null, null, "Timed out.");

        var retry = new Harness(failing);
        var run = SeoRun(attempt: 1);
        await retry.Svc.ExecuteAsync(run);
        retry.Runs.Requeued.Should().ContainSingle().Which.RunId.Should().Be(run.Id);
        retry.Resolution.Applied.Should().BeEmpty();

        var lastAttempt = new Harness(failing);
        await lastAttempt.Svc.ExecuteAsync(SeoRun(attempt: 3));
        lastAttempt.Runs.Requeued.Should().BeEmpty();
        lastAttempt.Resolution.Applied.Should().ContainSingle().Which.Reason.Should().Be(VerificationReason.Timeout);
    }

    [Fact]
    public async Task PageRule_CachedCopy_IsReportedAsAHint()
    {
        var headers = new Dictionary<string, string> { ["Age"] = "120" };
        var h = new Harness(new FetchedPage(PageUrl, 200, "<html></html>", null, headers));

        await h.Svc.ExecuteAsync(SeoRun());

        var applied = h.Resolution.Applied.Should().ContainSingle().Subject;
        applied.Outcome.Should().Be(RunOutcome.Passed);
        applied.CacheHint.Should().Be("Age:120");
    }

    [Fact]
    public async Task AxeRule_ViolationStillThere_Fails_AndCleanPageWithoutTheRule_Passes()
    {
        var failing = new Harness(renderer: new FakeAxeRenderer(AxeViolationJson));
        await failing.Svc.ExecuteAsync(AxeRun());
        failing.Resolution.Applied.Should().ContainSingle().Which.Outcome.Should().Be(RunOutcome.Failed);

        var passing = new Harness(renderer: new FakeAxeRenderer(AxeCleanJson));
        await passing.Svc.ExecuteAsync(AxeRun());
        passing.Resolution.Applied.Should().ContainSingle().Which.Outcome.Should().Be(RunOutcome.Passed);
    }

    [Fact]
    public async Task AxeRule_RenderTimeout_IsInconclusive()
    {
        var h = new Harness(renderer: new FakeAxeRenderer(new AccessibilityScanException(A11yErrorCodes.Timeout, "slow")));

        await h.Svc.ExecuteAsync(AxeRun());

        h.Resolution.Applied.Should().ContainSingle().Which.Reason.Should().Be(VerificationReason.Timeout);
    }
}
