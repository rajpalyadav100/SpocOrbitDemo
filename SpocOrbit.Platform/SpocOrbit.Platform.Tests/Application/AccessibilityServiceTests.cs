using System.Reflection;
using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-A11Y-001 read side: organization isolation, summary counting rules and the legal-safety wording.</summary>
public class AccessibilityServiceTests
{
    private static readonly Guid OrgId = Guid.NewGuid();
    private static readonly Guid WebsiteId = Guid.NewGuid();
    private static readonly Guid JobId = Guid.NewGuid();
    private static readonly Guid FindingId = Guid.NewGuid();

    private static (AccessibilityService Svc, FakeA11yFindingRepo Findings) Build(bool entitled = true)
    {
        var findings = new FakeA11yFindingRepo();
        var job = new CrawlJobRow { Id = JobId, WebsiteId = WebsiteId, OrganizationId = OrgId, Status = (int)CrawlJobStatus.Completed };
        var rules = new AccessibilityRuleSet(new[] { FakeRuleCatalog.Rule("image-alt", "A11Y_IMAGE_ALT", "Images have alternative text") });

        var svc = new AccessibilityService(findings, new FakeA11yPages(), new FakeRuleCatalog(rules),
            new FakeWebsiteRepo(OrgId, WebsiteId), new FakeCrawlJobs(job), new FakeEntitlements(entitled), new AccessibilityOptions());
        return (svc, findings);
    }

    private static A11yFindingRow Row() => new()
    {
        Id = FindingId, AxeRuleId = "image-alt", PlatformRuleCode = "A11Y_IMAGE_ALT", Severity = (int)A11ySeverity.Error,
        Url = "https://example.com/", Description = "d", ReviewType = A11yReviewType.Automated, ElementCount = 1, CrawlJobId = JobId,
        EvidenceJson =
            """{"schemaVersion":1,"axeVersion":"4.13.0","elementsTruncated":false,"elements":[{"target":["img.hero"],"html":"<img class=\"hero\">","failureSummary":"Fix any of the following"}]}"""
    };

    [Fact]
    public async Task GetFinding_AnotherOrganization_IsNotFound()
    {
        var (svc, findings) = Build();
        findings.Rows[(OrgId, WebsiteId, FindingId)] = Row();

        var act = () => svc.GetFindingAsync(Guid.NewGuid(), WebsiteId, FindingId);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task GetFinding_OwnOrganization_ReturnsEvidenceAndDisclaimer()
    {
        var (svc, findings) = Build();
        findings.Rows[(OrgId, WebsiteId, FindingId)] = Row();

        var detail = await svc.GetFindingAsync(OrgId, WebsiteId, FindingId);

        detail.Elements.Should().ContainSingle().Which.Target.Should().Equal("img.hero");
        detail.Rule.Title.Should().Be("Images have alternative text");
        detail.Guidance.FixCenterAvailable.Should().BeFalse();
        detail.Disclaimer.Should().Contain("not a legal compliance certification");
    }

    [Fact]
    public async Task GetSummary_CountsOnlyAutomatedFindingsAsIssues_AndAlwaysCarriesDisclaimer()
    {
        var (svc, findings) = Build();
        findings.Groups = new List<A11ySummaryGroupRow>
        {
            new() { Severity = (int)A11ySeverity.Error, ReviewType = A11yReviewType.Automated, Principle = "Perceivable", WcagLevel = "A", FindingCount = 3, ElementCount = 10 },
            new() { Severity = (int)A11ySeverity.Warning, ReviewType = A11yReviewType.NeedsReview, Principle = "Perceivable", WcagLevel = "AA", FindingCount = 4, ElementCount = 6 }
        };

        var summary = await svc.GetSummaryAsync(OrgId, WebsiteId, null);

        summary.AutomatedIssueCount.Should().Be(3);
        summary.NeedsReviewCount.Should().Be(4);
        summary.AffectedElementCount.Should().Be(10);
        summary.BySeverity["Error"].Should().Be(3);
        summary.BySeverity["Warning"].Should().Be(0);
        summary.Disclaimer.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task GetSummary_PlanWithoutTheFeature_ReportsDisabledEntitlementWithZeroCounts()
    {
        var (svc, _) = Build(entitled: false);

        var summary = await svc.GetSummaryAsync(OrgId, WebsiteId, null);

        summary.Entitlement.Enabled.Should().BeFalse();
        summary.Entitlement.UpgradeFeatureCode.Should().Be("accessibility_scan");
        summary.AutomatedIssueCount.Should().Be(0);
        summary.Disclaimer.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void AccessibilityDtos_NeverExposeComplianceCertificationOrScoreFields()
    {
        // Legal-safety rule: results are "automated findings", never a conformance claim, pass/fail flag or score.
        var banned = new[] { "compliant", "compliance", "certified", "certification", "conformant", "passed", "score", "grade" };

        var dtoTypes = typeof(AccessibilitySummaryDto).Assembly.GetTypes()
            .Where(t => t.Namespace == typeof(AccessibilitySummaryDto).Namespace && (t.Name.EndsWith("Dto") || t.Name.EndsWith("Response")));

        // GAP-13: match whole PascalCase words, so "UpgradeFeatureCode" is not read as "grade".
        static IEnumerable<string> Words(string name) => System.Text.RegularExpressions.Regex.Split(name, "(?<!^)(?=[A-Z])");

        var offenders = dtoTypes
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => Words(t.Name).Concat(Words(p.Name)).Any(w => banned.Contains(w, StringComparer.OrdinalIgnoreCase)))
                .Select(p => $"{t.Name}.{p.Name}"))
            .ToList();

        offenders.Should().BeEmpty();
    }
}
