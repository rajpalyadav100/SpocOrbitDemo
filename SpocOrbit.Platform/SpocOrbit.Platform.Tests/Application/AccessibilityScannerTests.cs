using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

public class AccessibilityScannerTests
{
    private static readonly Guid OrgId = Guid.NewGuid();
    private static readonly Guid WebsiteId = Guid.NewGuid();
    private static readonly Guid JobId = Guid.NewGuid();

    // A trimmed but realistic axe.run() fixture: one real violation (color-contrast, serious,
    // 1 node) and one incomplete result (manual-review case, no impact).
    private const string AxeFixtureJson =
        """
        {
          "testEngine": { "name": "axe-core", "version": "4.13.0" },
          "violations": [
            {
              "id": "color-contrast",
              "impact": "serious",
              "description": "page-supplied text that must be ignored",
              "help": "page-supplied help that must be ignored",
              "helpUrl": "https://evil.example/ignored",
              "tags": ["wcag2aa", "wcag143"],
              "nodes": [
                {
                  "html": "<button class=\"btn-primary\">Submit</button>",
                  "target": ["button.btn-primary"],
                  "failureSummary": "Fix any of the following:\n  Element has insufficient color contrast"
                }
              ]
            }
          ],
          "incomplete": [
            {
              "id": "color-contrast",
              "impact": null,
              "description": "d",
              "help": "h",
              "helpUrl": null,
              "tags": ["wcag2aa"],
              "nodes": [
                {
                  "html": "<span class=\"badge\">New</span>",
                  "target": ["span.badge"]
                }
              ]
            }
          ]
        }
        """;

    private sealed class Harness
    {
        public FakeA11yFindingRepo Findings { get; } = new();
        public FakeA11yPages Pages { get; } = new();
        public FakeEntitlements Entitlements { get; }
        public AccessibilityScanner Scanner { get; }

        public Harness(IBrowserPageRenderer renderer, bool entitled = true, bool verified = true,
            AccessibilityOptions? options = null, CrawlerOptions? crawlerOptions = null, AccessibilityRuleSet? rules = null)
        {
            Entitlements = new FakeEntitlements(entitled);
            var ruleSet = rules ?? new AccessibilityRuleSet(new[]
            {
                FakeRuleCatalog.Rule("color-contrast", "A11Y_COLOR_CONTRAST", "Text has enough colour contrast")
            });

            Scanner = new AccessibilityScanner(renderer, Findings, new FakeRuleCatalog(ruleSet), Pages, Entitlements,
                new FakeWebsiteRepo(OrgId, WebsiteId, verified), new FixedClock(),
                options ?? new AccessibilityOptions(), crawlerOptions ?? new CrawlerOptions { RenderEnabled = true },
                NullLogger<AccessibilityScanner>.Instance);
        }

        public Task ScanAsync(string url, Guid? pageId = null, int depth = 0) =>
            Scanner.ScanPageAsync(OrgId, WebsiteId, JobId, url, pageId, depth);
    }

    [Fact]
    public async Task ScanPageAsync_ViolationAndIncomplete_PersistsAutomatedAndNeedsReviewFromCatalogue()
    {
        var h = new Harness(new FakeRenderer(AxeFixtureJson));
        var pageId = Guid.NewGuid();

        await h.ScanAsync("https://example.com/pricing", pageId);

        h.Findings.Upserts.Should().HaveCount(2);

        var automated = h.Findings.Upserts.Single(u => u.ReviewType == A11yReviewType.Automated);
        automated.PlatformRuleCode.Should().Be("A11Y_COLOR_CONTRAST");
        automated.Impact.Should().Be((int)A11yImpact.Serious);
        automated.Severity.Should().Be((int)A11ySeverity.Error); // serious → Error
        automated.Selector.Should().Be("button.btn-primary");
        automated.Evidence.Should().Contain("btn-primary");
        automated.Description.Should().Be("Text has enough colour contrast description"); // from the catalogue, not the page
        automated.HelpUrl.Should().StartWith("https://dequeuniversity.com/");              // never the page-supplied URL
        automated.NeedsManualReview.Should().BeFalse();

        var review = h.Findings.Upserts.Single(u => u.ReviewType == A11yReviewType.NeedsReview);
        review.NeedsManualReview.Should().BeTrue();
        review.Impact.Should().BeNull();
        review.Severity.Should().Be((int)A11ySeverity.Warning); // no impact → Warning

        h.Pages.Results.Should().ContainSingle()
            .Which.Should().Be((pageId, A11yScanStatus.Scanned, (string?)null, (int?)1, (int?)1));
    }

    [Fact]
    public async Task ScanPageAsync_UnmappedAxeRule_StoredAsUnmappedNeedsReview()
    {
        const string fixture =
            """
            { "violations": [ { "id": "brand-new-rule", "impact": "minor", "nodes": [ { "html": "<i></i>", "target": ["i"] } ] } ],
              "incomplete": [] }
            """;
        var h = new Harness(new FakeRenderer(fixture));

        await h.ScanAsync("https://example.com/");

        var draft = h.Findings.Upserts.Should().ContainSingle().Subject;
        draft.PlatformRuleCode.Should().Be(AxeResultMapper.UnmappedRuleCode);
        draft.ReviewType.Should().Be(A11yReviewType.NeedsReview);
    }

    [Fact]
    public async Task ScanPageAsync_SamePageRescanned_KeepsFingerprints_AndDifferentUrlDoesNot()
    {
        // Regression: re-crawling must dedupe (same fingerprint); the same rule on another page must not collide.
        var h = new Harness(new FakeRenderer(AxeFixtureJson));

        await h.ScanAsync("https://example.com/pricing");
        var first = h.Findings.Upserts.Select(u => u.Fingerprint).OrderBy(f => f).ToList();

        h.Findings.Upserts.Clear();
        await h.ScanAsync("https://example.com/pricing");
        h.Findings.Upserts.Select(u => u.Fingerprint).OrderBy(f => f).Should().Equal(first);

        h.Findings.Upserts.Clear();
        await h.ScanAsync("https://example.com/contact");
        h.Findings.Upserts.Select(u => u.Fingerprint).OrderBy(f => f).Should().NotEqual(first);
    }

    [Fact]
    public async Task ScanPageAsync_RemovesStaleFindingsOfThisJobAndPage()
    {
        var h = new Harness(new FakeRenderer(AxeFixtureJson));

        await h.ScanAsync("https://example.com/pricing");

        var call = h.Findings.StaleCalls.Should().ContainSingle().Subject;
        call.Job.Should().Be(JobId);
        call.Keep.Should().BeEquivalentTo(h.Findings.Upserts.Select(u => u.Fingerprint));
    }

    [Fact]
    public async Task ScanPageAsync_NotEntitled_SkipsWithoutRunningAxe_AndChecksEntitlementOncePerJob()
    {
        var renderer = new FakeRenderer(AxeFixtureJson);
        var h = new Harness(renderer, entitled: false);
        var page1 = Guid.NewGuid();
        var page2 = Guid.NewGuid();

        await h.ScanAsync("https://example.com/a", page1);
        await h.ScanAsync("https://example.com/b", page2);

        renderer.CallCount.Should().Be(0);
        h.Entitlements.Calls.Should().Be(1);
        h.Pages.Results.Select(r => r.Status).Should().OnlyContain(s => s == A11yScanStatus.SkippedNotEntitled);
    }

    [Fact]
    public async Task ScanPageAsync_UnverifiedWebsite_ScansOnlyTheStartUrl()
    {
        var renderer = new FakeRenderer(AxeFixtureJson);
        var h = new Harness(renderer, verified: false);
        var deepPage = Guid.NewGuid();

        await h.ScanAsync("https://example.com/", Guid.NewGuid(), depth: 0);
        await h.ScanAsync("https://example.com/deep", deepPage, depth: 1);

        renderer.CallCount.Should().Be(1);
        h.Pages.Results.Single(r => r.PageId == deepPage).Status.Should().Be(A11yScanStatus.SkippedUnverified);
    }

    [Fact]
    public async Task ScanPageAsync_Disabled_NeverCallsRenderer()
    {
        var renderer = new FakeRenderer(AxeFixtureJson);
        var h = new Harness(renderer, options: new AccessibilityOptions { Enabled = false });

        await h.ScanAsync("https://example.com/");

        renderer.CallCount.Should().Be(0);
        h.Findings.Upserts.Should().BeEmpty();
    }

    [Fact]
    public async Task ScanPageAsync_RenderNotEnabledOnHost_NeverCallsRenderer()
    {
        // No browser available on this host (Crawler:RenderEnabled=false) → skip quietly, don't crash.
        var renderer = new FakeRenderer(AxeFixtureJson);
        var h = new Harness(renderer, crawlerOptions: new CrawlerOptions { RenderEnabled = false });

        await h.ScanAsync("https://example.com/");

        renderer.CallCount.Should().Be(0);
    }

    [Theory]
    [InlineData("timeout", A11yErrorCodes.Timeout)]
    [InlineData("crashed", A11yErrorCodes.Unexpected)]
    [InlineData("toolarge", A11yErrorCodes.ResultTooLarge)]
    [InlineData("invalid", A11yErrorCodes.ResultInvalid)]
    public async Task ScanPageAsync_ScanFailure_MarksOnlyThatPageFailedWithCode_AndNeverThrows(string failure, string expectedCode)
    {
        IBrowserPageRenderer renderer = failure switch
        {
            "timeout" => new FakeRenderer(new AccessibilityScanException(A11yErrorCodes.Timeout, "slow")),
            "crashed" => new FakeRenderer(new InvalidOperationException("browser crashed")),
            "toolarge" => new FakeRenderer(AxeFixtureJson),
            _ => new FakeRenderer("this is not json")
        };
        var options = failure == "toolarge" ? new AccessibilityOptions { MaxResultBytes = 10 } : null;
        var h = new Harness(renderer, options: options);
        var pageId = Guid.NewGuid();

        var act = () => h.ScanAsync("https://example.com/", pageId);

        await act.Should().NotThrowAsync();
        h.Findings.Upserts.Should().BeEmpty();
        var result = h.Pages.Results.Should().ContainSingle().Subject;
        result.Status.Should().Be(A11yScanStatus.Failed);
        result.ErrorCode.Should().Be(expectedCode);
    }

    // ---- Fakes ----

    private sealed class FakeRenderer : IBrowserPageRenderer
    {
        private readonly string? _json;
        private readonly Exception? _error;
        public int CallCount { get; private set; }

        public FakeRenderer(string json) => _json = json;
        public FakeRenderer(Exception error) => _error = error;

        public Task<RenderedResult> RenderAsync(string url, CancellationToken ct = default) =>
            throw new NotSupportedException("not used by these tests");

        public Task<string> RunAccessibilityScanAsync(string url, CancellationToken ct = default)
        {
            CallCount++;
            return _error is null ? Task.FromResult(_json!) : Task.FromException<string>(_error);
        }
    }
}
