using System.Text.Json;
using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Fixes;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-FIX-001: generation, caching, safety and tenant isolation of the recommendation service (no database).</summary>
public class FixServiceTests
{
    private static readonly Guid OrgId = Guid.NewGuid();
    private static readonly Guid WebsiteId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();

    private static ProblemDetailRow SeoFinding(string ruleCode, string? evidence = "No canonical link.") => new()
    {
        Id = Guid.NewGuid(), Source = "Seo", WebsiteId = WebsiteId, WebsiteName = "Example", RuleCode = ruleCode, Category = "Indexability",
        Severity = 2, Url = "https://example.com/pricing", Description = "Something is wrong.", Status = 0, ProblemStatus = 0,
        FirstSeenAt = DateTimeOffset.UtcNow, LastSeenAt = DateTimeOffset.UtcNow, Evidence = evidence, Fingerprint = "fp-seo",
        ChangeStatus = "New", IsCurrent = true
    };

    private static ProblemDetailRow A11yFinding(string ruleCode, string html, string failureSummary = "Fix any of the following") => new()
    {
        Id = Guid.NewGuid(), Source = "Accessibility", WebsiteId = WebsiteId, WebsiteName = "Example", RuleCode = ruleCode,
        Category = "Accessibility", Severity = 2, Url = "https://example.com/checkout", Description = "d", Status = 0, ProblemStatus = 0,
        FirstSeenAt = DateTimeOffset.UtcNow, LastSeenAt = DateTimeOffset.UtcNow, AxeRuleId = "image-alt", Fingerprint = "fp-a11y",
        ReviewType = "Automated", ChangeStatus = "New", IsCurrent = true,
        EvidenceJson = JsonSerializer.Serialize(new
        {
            schemaVersion = 1, elementCount = 1, elementsTruncated = false,
            elements = new[] { new { target = new[] { "#hero img" }, html, failureSummary } }
        })
    };

    private static (FixService Svc, FakeFixCenterRepo Center) Build(ProblemDetailRow? finding)
    {
        var center = new FakeFixCenterRepo();
        var svc = new FixService(new FakeFixProblems { Detail = finding, OwnerOrganizationId = OrgId }, new FakeFixRepo(center), center,
            new FakeWebsiteRepo(OrgId, WebsiteId), new FakeOrganizationRepo(), new FakeRuleCatalog(AccessibilityRuleSet.Empty),
            new AccessibilityOptions(), NullLogger<FixService>.Instance);
        return (svc, center);
    }

    [Fact]
    public async Task GetOrGenerateAsync_CanonicalMissing_IsHighConfidenceReadyToUse_AndKeepsTheLegacyFields()
    {
        var finding = SeoFinding("SEO_CANONICAL_MISSING");
        var (svc, _) = Build(finding);

        var dto = await svc.GetOrGenerateAsync(OrgId, UserId, ProblemSource.Seo, finding.Id);

        dto.ConfidenceScore.Should().Be(100);
        dto.ConfidenceBand.Should().Be("High");
        dto.ReviewRequirement.Should().Be("None");
        dto.Presentation.Should().Be("ReadyToUse");
        dto.CodeExamples.Should().ContainSingle().Which.After.Should().Contain("rel=\"canonical\"").And.Contain("https://example.com/pricing");
        // DG-FIX-001 v1 contract is unchanged for existing clients.
        dto.FixKind.Should().Be("CodeSnippet");
        dto.Confidence.Should().Be("High");
        dto.RequiresManualReview.Should().BeFalse();
        dto.CodeAfter.Should().Contain("https://example.com/pricing");
    }

    [Fact]
    public async Task GetOrGenerateAsync_SecondCall_ReusesTheStoredFix_AndAuditsGenerationOnce()
    {
        var finding = SeoFinding("SEO_CANONICAL_MISSING");
        var (svc, center) = Build(finding);

        var first = await svc.GetOrGenerateAsync(OrgId, UserId, ProblemSource.Seo, finding.Id);
        var second = await svc.GetOrGenerateAsync(OrgId, UserId, ProblemSource.Seo, finding.Id);

        second.Id.Should().Be(first.Id);
        center.RecommendationsAdded.Should().Be(1);
        center.Audit.Count(a => a.Action == "Generated").Should().Be(1);
    }

    [Fact]
    public async Task GetOrGenerateAsync_ChangedEvidence_GeneratesANewRecommendation()
    {
        var finding = SeoFinding("SEO_CANONICAL_MISSING", evidence: "No canonical link.");
        var (svc, center) = Build(finding);

        await svc.GetOrGenerateAsync(OrgId, UserId, ProblemSource.Seo, finding.Id);
        finding.Evidence = "No canonical link in the head section.";
        await svc.GetOrGenerateAsync(OrgId, UserId, ProblemSource.Seo, finding.Id);

        center.RecommendationsAdded.Should().Be(2); // the cache key includes an evidence hash
    }

    [Fact]
    public async Task GetOrGenerateAsync_ImageAlt_NeedsAPersonToWriteTheText_SoReviewIsRequired()
    {
        var finding = A11yFinding("A11Y_IMAGE_ALT", "<img src=\"/a.png\" width=\"40\">");
        var (svc, _) = Build(finding);

        var dto = await svc.GetOrGenerateAsync(OrgId, UserId, ProblemSource.Accessibility, finding.Id);

        var example = dto.CodeExamples!.Should().ContainSingle().Subject;
        example.Before.Should().Be("<img src=\"/a.png\" width=\"40\">");
        example.After.Should().Be("<img src=\"/a.png\" width=\"40\" alt=\"[Describe what the image shows]\">");
        example.Placeholders.Should().ContainSingle();
        dto.ConfidenceBand.Should().Be("Medium"); // capped at 60 because wording is needed
        dto.ReviewRequirement.Should().Be("Required");
        dto.Presentation.Should().Be("ManualReviewRequired");
        dto.Disclaimer.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task GetOrGenerateAsync_UnsafeEvidence_ProducesNoCode_AndIsNeverReadyToUse()
    {
        var finding = A11yFinding("A11Y_IMAGE_ALT", "<img src=\"x\" onerror=\"alert(1)\">");
        var (svc, _) = Build(finding);

        var dto = await svc.GetOrGenerateAsync(OrgId, UserId, ProblemSource.Accessibility, finding.Id);

        dto.CodeExamples.Should().BeEmpty();
        dto.ConfidenceBand.Should().Be("Low");
        dto.ReviewReasons!.Select(r => r.Code).Should().Contain("UNSAFE_EVIDENCE");
        dto.Presentation.Should().Be("ManualReviewRequired");
    }

    [Fact]
    public async Task GetOrGenerateAsync_SameInput_ProducesIdenticalOutput()
    {
        var finding = A11yFinding("A11Y_FORM_LABEL", "<input type=\"text\" name=\"q\">");

        var a = await Build(finding).Svc.GetOrGenerateAsync(OrgId, UserId, ProblemSource.Accessibility, finding.Id);
        var b = await Build(finding).Svc.GetOrGenerateAsync(OrgId, UserId, ProblemSource.Accessibility, finding.Id);

        JsonSerializer.Serialize(a.CodeExamples).Should().Be(JsonSerializer.Serialize(b.CodeExamples));
        a.ConfidenceScore.Should().Be(b.ConfidenceScore);
    }

    [Fact]
    public async Task GetOrGenerateAsync_AccessibilityRuleWithoutADedicatedTemplate_GetsGuidance_NotAnError()
    {
        var finding = A11yFinding("A11Y_BRAND_NEW_RULE", "<div></div>");
        var (svc, _) = Build(finding);

        var dto = await svc.GetOrGenerateAsync(OrgId, UserId, ProblemSource.Accessibility, finding.Id);

        dto.FixType.Should().Be("GuidanceOnly");
        dto.Steps.Should().NotBeEmpty();
    }

    [Fact]
    public async Task GetOrGenerateAsync_SeoRuleWithoutATemplate_IsRejected()
    {
        var finding = SeoFinding("SEO_NOT_A_REAL_RULE");
        var (svc, _) = Build(finding);

        var act = async () => await svc.GetOrGenerateAsync(OrgId, UserId, ProblemSource.Seo, finding.Id);

        (await act.Should().ThrowAsync<ValidationException>()).Which.Errors["ruleCode"][0].Should().StartWith("FIX.NO_TEMPLATE");
    }

    [Fact]
    public async Task GetOrGenerateAsync_AnotherOrganizationsProblem_IsNotFound()
    {
        var finding = SeoFinding("SEO_CANONICAL_MISSING");
        var (svc, center) = Build(finding);

        var act = async () => await svc.GetOrGenerateAsync(Guid.NewGuid(), UserId, ProblemSource.Seo, finding.Id);

        await act.Should().ThrowAsync<NotFoundException>();
        center.RecommendationsAdded.Should().Be(0);
    }
}
