using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Seo.Cannibalization;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-ON-010.3/.4/.5/.6: pure detection, intent, recommendation and status-transition logic.</summary>
public sealed class CannibalizationEngineTests
{
    private static readonly Guid Kw = Guid.NewGuid();
    private const string A = "https://example.com/products/seo-audit";
    private const string B = "https://example.com/blog/seo-audit-guide";

    private static readonly CannibalizationOptions Options = new();
    private static readonly IReadOnlyDictionary<string, KeywordMetricsDto> NoMetrics = new Dictionary<string, KeywordMetricsDto>();

    private static MappingInput Map(string url, string type, string? intent = null) =>
        new(Guid.NewGuid(), Kw, "seo audit", url, type, intent);

    private static PageSignals Page(string url, string title, string text, string? canonical = null) =>
        new(url, title, title, new[] { title }, "General", text.Split(' ').Length, canonical, text);

    private static IReadOnlyDictionary<string, PageSignals> Pages(params PageSignals[] pages) =>
        pages.ToDictionary(p => KeywordUrl.Key(p.Url));

    [Fact]
    public void Detect_DuplicatePrimaryWithOverlappingContent_ReturnsExplainedHighImpactCandidate()
    {
        var text = ContentTestData.Words(120, "audit");
        var found = CannibalizationEngine.Detect(
            new[] { Map(A, "Primary", "Informational"), Map(B, "Primary", "Informational") },
            Pages(Page(A, "SEO Audit Tool", text), Page(B, "SEO Audit Guide", text)), NoMetrics, Options);

        var candidate = found.Should().ContainSingle().Subject;
        candidate.Impact.Should().Be(CannibalizationImpact.High);
        candidate.Similarity.Should().BeGreaterThan(0.9);
        candidate.Intent.Should().Be(SearchIntent.Informational);
        candidate.Evidence.Signals.Where(s => s.Detected).Select(s => s.Code)
            .Should().Contain(new[] { "DUPLICATE_PRIMARY", "SHARED_INTENT", "CONTENT_OVERLAP", "TITLE_HEADING_OVERLAP" });
        candidate.Evidence.Pages.Select(p => p.Url).Should().BeEquivalentTo(A, B);
        candidate.Evidence.Recommendations.Select(r => r.Code).Should().Contain(new[] { "KEEP_ONE_PRIMARY", "CONSIDER_CONSOLIDATION", "REVIEW_CANONICAL" });
        candidate.Evidence.Recommendations.Should().OnlyContain(r => r.Evidence.Count > 0, "every recommendation carries its supporting evidence");
        candidate.Evidence.Limitations.Should().Contain("not a confirmed");
        candidate.Reason.Should().Contain("seo audit");
    }

    [Fact]
    public void Detect_DuplicatePrimaryWithoutAnyPageData_IsStillAnAdvisoryLowImpactCandidate()
    {
        var found = CannibalizationEngine.Detect(new[] { Map(A, "Primary"), Map(B, "Primary") }, Pages(), NoMetrics, Options);

        var candidate = found.Should().ContainSingle().Subject;
        candidate.Impact.Should().Be(CannibalizationImpact.Low);
        candidate.Similarity.Should().BeNull("similarity is never invented when content is unavailable");
        candidate.Evidence.Signals.Single(s => s.Code == "CONTENT_OVERLAP").Detected.Should().BeFalse();
    }

    [Fact]
    public void Detect_PrimaryAndSecondaryWithoutSupportingSignals_IsNotACandidate()
    {
        var found = CannibalizationEngine.Detect(new[] { Map(A, "Primary"), Map(B, "Secondary") }, Pages(), NoMetrics, Options);

        found.Should().BeEmpty("keyword duplication alone is not enough when only a secondary mapping overlaps");
    }

    [Fact]
    public void Detect_DifferentIntents_RecommendsDifferentiationInsteadOfConsolidation()
    {
        var text = ContentTestData.Words(120, "same");
        var found = CannibalizationEngine.Detect(
            new[] { Map(A, "Primary", "Transactional"), Map(B, "Primary", "Informational") },
            Pages(Page(A, "Pricing", text), Page(B, "Guide", text)), NoMetrics, Options);

        var codes = found.Single().Evidence.Recommendations.Select(r => r.Code).ToList();
        codes.Should().Contain("DIFFERENTIATE_INTENT").And.NotContain("CONSIDER_CONSOLIDATION");
        found.Single().Evidence.Signals.Single(s => s.Code == "SHARED_INTENT").Detected.Should().BeFalse();
    }

    [Fact]
    public void Detect_RankingUrlsFromAuthorizedProvider_AddASignal()
    {
        var metrics = new Dictionary<string, KeywordMetricsDto>(StringComparer.OrdinalIgnoreCase)
        {
            ["seo audit"] = new(true, null, null, 4, A, new[] { A, B }, Array.Empty<KeywordTrendPointDto>(), "provider")
        };

        var found = CannibalizationEngine.Detect(new[] { Map(A, "Primary"), Map(B, "Primary") }, Pages(), metrics, Options);

        found.Single().Evidence.Signals.Single(s => s.Code == "MULTIPLE_RANKING_URLS").Detected.Should().BeTrue();
    }

    [Fact]
    public void Detect_Fingerprint_IsStableRegardlessOfMappingOrder()
    {
        var one = CannibalizationEngine.Detect(new[] { Map(A, "Primary"), Map(B, "Primary") }, Pages(), NoMetrics, Options).Single();
        var two = CannibalizationEngine.Detect(new[] { Map(B, "Primary"), Map(A, "Primary") }, Pages(), NoMetrics, Options).Single();

        two.Fingerprint.Should().Be(one.Fingerprint);
    }

    [Theory]
    [InlineData("how to run a seo audit", SearchIntent.Informational)]
    [InlineData("seo pricing", SearchIntent.Transactional)]
    [InlineData("best seo tools", SearchIntent.Commercial)]
    [InlineData("login", SearchIntent.Navigational)]
    public void Classify_UsesKeywordCues(string keyword, SearchIntent expected) =>
        SearchIntentClassifier.Classify(keyword, null, null, null, null).Should().Be(expected);

    [Fact]
    public void Classify_WithoutCues_ReturnsNullInsteadOfGuessing() =>
        SearchIntentClassifier.Classify("seo", null, null, null, null).Should().BeNull();

    [Theory]
    [InlineData(CannibalizationStatus.Open, CannibalizationStatus.InReview, true)]
    [InlineData(CannibalizationStatus.Open, CannibalizationStatus.Accepted, true)]
    [InlineData(CannibalizationStatus.Accepted, CannibalizationStatus.Resolved, true)]
    [InlineData(CannibalizationStatus.Dismissed, CannibalizationStatus.Open, true)]
    [InlineData(CannibalizationStatus.Open, CannibalizationStatus.Resolved, false)]
    [InlineData(CannibalizationStatus.Dismissed, CannibalizationStatus.Accepted, false)]
    public void Transitions_FollowTheReviewLifecycle(CannibalizationStatus from, CannibalizationStatus to, bool allowed) =>
        CannibalizationTransitions.IsAllowed(from, to).Should().Be(allowed);
}
