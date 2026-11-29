using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-A11Y-001: the mapper is pure, so severity, review-type, sanitising and fingerprint rules are
/// tested directly on axe JSON without a browser.</summary>
public class AxeResultMapperTests
{
    private static readonly Guid WebsiteId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private const string PageUrl = "https://example.com/checkout";

    private static AccessibilityRuleSet Rules(params AccessibilityRuleInfo[] rules) => new(rules);

    private static AxeRunResult Parse(string json) =>
        JsonSerializer.Deserialize<AxeRunResult>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

    private static AxeMapResult Map(string json, AccessibilityRuleSet rules, AccessibilityOptions? options = null) =>
        AxeResultMapper.Map(Parse(json), WebsiteId, PageUrl, "4.13.0", rules, options ?? new AccessibilityOptions());

    private static string Violation(string id, string impact, string nodes = """{ "html": "<i></i>", "target": ["i"] }""") =>
        $$"""{ "violations": [ { "id": "{{id}}", "impact": "{{impact}}", "nodes": [ {{nodes}} ] } ], "incomplete": [] }""";

    [Theory]
    [InlineData("critical", A11ySeverity.Error)]
    [InlineData("serious", A11ySeverity.Error)]
    [InlineData("moderate", A11ySeverity.Warning)]
    [InlineData("minor", A11ySeverity.Info)]
    public void Map_Violation_UsesImpactSeverity_AndIsAutomated(string impact, A11ySeverity expected)
    {
        var result = Map(Violation("image-alt", impact), Rules(FakeRuleCatalog.Rule("image-alt", "A11Y_IMAGE_ALT")));

        var draft = result.Drafts.Should().ContainSingle().Subject;
        draft.Severity.Should().Be((int)expected);
        draft.ReviewType.Should().Be(A11yReviewType.Automated);
    }

    [Fact]
    public void Map_IncompleteResult_IsNeedsReview_AndSeparateFromTheViolationOfTheSameRule()
    {
        const string json =
            """
            { "violations": [ { "id": "image-alt", "impact": "critical", "nodes": [ { "html": "<img>", "target": ["img"] } ] } ],
              "incomplete": [ { "id": "image-alt", "impact": null, "nodes": [ { "html": "<img>", "target": ["img.b"] } ] } ] }
            """;

        var result = Map(json, Rules(FakeRuleCatalog.Rule("image-alt", "A11Y_IMAGE_ALT")));

        result.Drafts.Should().HaveCount(2);
        result.Drafts.Select(d => d.ReviewType).Should().BeEquivalentTo(new[] { A11yReviewType.Automated, A11yReviewType.NeedsReview });
        result.Drafts.Select(d => d.Fingerprint).Distinct().Should().HaveCount(2);
    }

    [Fact]
    public void Map_IncompleteResultsDisabled_DropsThem()
    {
        const string json = """{ "violations": [], "incomplete": [ { "id": "image-alt", "nodes": [ { "html": "<img>", "target": ["img"] } ] } ] }""";

        var result = Map(json, Rules(FakeRuleCatalog.Rule("image-alt", "A11Y_IMAGE_ALT")), new AccessibilityOptions { IncludeIncomplete = false });

        result.Drafts.Should().BeEmpty();
    }

    [Fact]
    public void Map_AlwaysManualReviewRule_IsNeedsReviewEvenAsViolation_AndDefaultSeverityWins()
    {
        var rule = FakeRuleCatalog.Rule("color-contrast", "A11Y_COLOR_CONTRAST", alwaysManual: true, defaultSeverity: A11ySeverity.Info);

        var draft = Map(Violation("color-contrast", "critical"), Rules(rule)).Drafts.Single();

        draft.ReviewType.Should().Be(A11yReviewType.NeedsReview);
        draft.Severity.Should().Be((int)A11ySeverity.Info);
    }

    [Fact]
    public void Map_RuleMissingFromCatalogue_BecomesUnmappedAndIsReported()
    {
        var result = Map(Violation("brand-new-rule", "minor"), Rules(FakeRuleCatalog.Rule("image-alt", "A11Y_IMAGE_ALT")));

        var draft = result.Drafts.Single();
        draft.PlatformRuleCode.Should().Be(AxeResultMapper.UnmappedRuleCode);
        draft.ReviewType.Should().Be(A11yReviewType.NeedsReview);
        result.UnmappedRuleIds.Should().Equal("brand-new-rule");
    }

    [Fact]
    public void Map_UntrustedFields_AreSanitised()
    {
        var longHtml = "<div>" + new string('x', 900) + "</div>";
        var longSummary = new string('s', 2000);
        var longTarget = new string('t', 400);
        var nodes = string.Join(",", Enumerable.Range(0, 30).Select(i =>
            $$"""{ "html": "<p>\u0007{{i}}{{(i == 0 ? longHtml : "")}}</p>", "target": ["{{longTarget}}","a","b","c","d","e","f"], "failureSummary": "{{longSummary}}" }"""));
        var json =
            $$"""
            { "violations": [
                { "id": "Bad Rule!", "impact": "critical", "nodes": [ { "html": "<b>", "target": ["b"] } ] },
                { "id": "image-alt", "impact": "critical", "nodes": [ {{nodes}} ] } ],
              "incomplete": [] }
            """;
        var options = new AccessibilityOptions { MaxNodesPerRule = 20, MaxEvidenceChars = 500 };

        var result = Map(json, Rules(FakeRuleCatalog.Rule("image-alt", "A11Y_IMAGE_ALT")), options);

        result.Dropped["invalid_rule_id"].Should().Be(1);
        var draft = result.Drafts.Should().ContainSingle().Subject;
        draft.ElementCount.Should().Be(30);                 // real total kept
        draft.Evidence!.Length.Should().BeLessThanOrEqualTo(500);
        draft.Evidence.Should().NotContain("\u0007");        // control characters stripped

        using var evidence = JsonDocument.Parse(draft.EvidenceJson);
        var root = evidence.RootElement;
        root.GetProperty("schemaVersion").GetInt32().Should().Be(1);
        root.GetProperty("elementsTruncated").GetBoolean().Should().BeTrue();
        var elements = root.GetProperty("elements");
        elements.GetArrayLength().Should().BeLessThanOrEqualTo(20);
        var first = elements[0];
        first.GetProperty("target").GetArrayLength().Should().Be(5);
        first.GetProperty("target")[0].GetString()!.Length.Should().BeLessThanOrEqualTo(300);
        first.GetProperty("failureSummary").GetString()!.Length.Should().BeLessThanOrEqualTo(1000);
        Encoding.UTF8.GetByteCount(draft.EvidenceJson).Should().BeLessThanOrEqualTo(AxeResultMapper.MaxEvidenceBytes);
    }

    [Fact]
    public void Map_RuleTextComesFromTheCatalogue_NotFromAxeOrThePage()
    {
        const string json =
            """
            { "violations": [ { "id": "image-alt", "impact": "serious", "description": "PAGE TEXT", "help": "PAGE HELP",
              "helpUrl": "https://evil.example/x", "nodes": [ { "html": "<img>", "target": ["img"] } ] } ], "incomplete": [] }
            """;

        var draft = Map(json, Rules(FakeRuleCatalog.Rule("image-alt", "A11Y_IMAGE_ALT", "Images have alternative text"))).Drafts.Single();

        draft.Description.Should().Be("Images have alternative text description");
        draft.HelpUrl.Should().Be("https://dequeuniversity.com/rules/axe/4.13/image-alt");
    }

    [Fact]
    public void Fingerprint_IsSha256OfTheDocumentedKey_AndIgnoresSelectors()
    {
        var expected = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"a11y|v1|{WebsiteId}|{PageUrl}|A11Y_IMAGE_ALT|Automated"))).ToLowerInvariant();
        var rules = Rules(FakeRuleCatalog.Rule("image-alt", "A11Y_IMAGE_ALT"));

        var a = Map(Violation("image-alt", "critical", """{ "html": "<img>", "target": ["#one"] }"""), rules).Drafts.Single();
        var b = Map(Violation("image-alt", "critical", """{ "html": "<img class='changed'>", "target": ["main > img.moved"] }"""), rules).Drafts.Single();

        a.Fingerprint.Should().Be(expected);
        b.Fingerprint.Should().Be(a.Fingerprint);
    }
}
