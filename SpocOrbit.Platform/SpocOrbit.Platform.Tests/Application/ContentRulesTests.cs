using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Seo.Content;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;
using static SpocOrbit.Platform.Tests.TestSupport.ContentTestData;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-006: pure rule tests - all nine CONTENT rules, page-type thresholds, extraction failures never thin, multilingual counting, target
/// context unavailable, boilerplate, outdated, incomplete, classification and rule isolation.</summary>
public sealed class ContentRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);

    private static ContentAuditContext Ctx(ContentAnalysisOptions? options, IReadOnlyList<ContentTarget>? targets, params ContentPage[] pages) =>
        new(pages, options ?? new ContentAnalysisOptions(), Now, targets);

    private static ContentAuditContext Ctx(params ContentPage[] pages) => Ctx(null, null, pages);

    [Fact]
    public void Catalog_DefinesTheNineStableRules_WithVersionSeverityAndRecommendation()
    {
        ContentRuleCatalog.Definitions.Select(d => d.RuleCode).Should().Equal(Enumerable.Range(1, 9).Select(i => $"CONTENT-00{i}"));
        ContentRuleCatalog.Definitions.Should().OnlyContain(d => d.RuleVersion == ContentRuleCatalog.Version && d.Recommendation.Length > 0 && d.Description.Length > 0);
        ContentRuleCatalog.Find("CONTENT-001")!.Severity.Should().Be(SeoSeverity.Error);
        ContentRuleCatalog.Find("CONTENT-002")!.Description.Should().Contain("not an automatic duplicate penalty");
    }

    [Fact]
    public void Thin_UsesPageTypeThresholds_ExemptsUtility_AndNeverFlagsExtractionFailures()
    {
        var article = Page("/blog/a", Words(250, "a"), ContentPageTypes.Article);   // < 300
        var product = Page("/products/p", Words(120, "p"), ContentPageTypes.Product); // >= 100
        var utility = Page("/contact", Words(5, "u"), ContentPageTypes.Utility);      // exempt
        var failed = Page("/failed", null, analyzable: false);                          // extraction failed
        var legacy = Page("/legacy", null);                                             // facts without captured main text

        var hits = new ThinContentRule().Evaluate(Ctx(article, product, utility, failed, legacy)).ToList();
        hits.Should().ContainSingle().Which.Url.Should().Be("https://e.com/blog/a");

        // Thresholds are configuration: raising the product threshold flags the product page without changing the engine.
        var options = new ContentAnalysisOptions();
        options.PageTypes["Product"] = new ContentTypeThreshold { ThinWords = 500 };
        new ThinContentRule().Evaluate(Ctx(options, null, product)).Should().ContainSingle();
    }

    [Fact]
    public void Words_AreCountedPerCharacter_ForSpacelessScripts()
    {
        ContentText.CountWords(Han(80)).Should().Be(80);
        ContentText.CountWords("Hello, wörld! 42").Should().Be(3);

        var options = new ContentAnalysisOptions();
        options.PageTypes["Product"] = new ContentTypeThreshold { ThinWords = 100 };
        var japanese = Page("/products/jp", Han(80), ContentPageTypes.Product, language: "zh");
        new ThinContentRule().Evaluate(Ctx(options, null, japanese)).Should().ContainSingle("80 characters are 80 words, below 100, not '1 word'");
    }

    [Fact]
    public void LowDepth_FlagsShortPagesWithFewSubheadings_ButNotThinOrWellStructuredPages()
    {
        var shallow = Page("/s", Words(250, "s"));
        var structured = Page("/t", Words(250, "t"), headings: new[] { new ContentHeading(1, "H"), new ContentHeading(2, "Sub") });
        var thin = Page("/u", Words(50, "u")); // CONTENT-001 territory, not double-reported

        new LowContentDepthRule().Evaluate(Ctx(shallow, structured, thin)).Should().ContainSingle().Which.Url.Should().EndWith("/s");
    }

    [Fact]
    public void Relevance_IsUnavailableWithoutTargetContext_AndEvidenceBasedWhenMapped()
    {
        var covered = Page("/a", "seo audit pricing details for teams");
        var missingPrimary = Page("/b", "completely different content about gardening");

        var noContext = Ctx(covered, missingPrimary);
        noContext.RelevanceAvailable.Should().BeFalse();
        new ContentRelevanceGapRule().Evaluate(noContext).Should().BeEmpty("no target context is mapped: unavailable, not guessed");
        new MissingKeyTopicsRule().Evaluate(noContext).Should().BeEmpty();

        var targets = new[]
        {
            new ContentTarget(covered.CrawlPageId, new[] { "seo audit", "pricing", "features" }),
            new ContentTarget(missingPrimary.CrawlPageId, new[] { "seo audit" })
        };
        var ctx = Ctx(null, targets, covered, missingPrimary);

        var gap = new ContentRelevanceGapRule().Evaluate(ctx).ToList();
        gap.Should().ContainSingle().Which.Url.Should().EndWith("/b");
        gap[0].Evidence.Should().Contain("seo audit");

        var missing = new MissingKeyTopicsRule().Evaluate(ctx).ToList();
        missing.Should().ContainSingle().Which.Expected.Should().Be("features");
        missing[0].Evidence.Should().NotContainEquivalentOf("density").And.NotContainEquivalentOf("repeat");
    }

    [Fact]
    public void Boilerplate_FlagsPagesMostlyMadeOfRepeatedBlocks_OnlyWhenEnoughPagesExist()
    {
        const string shared = "Subscribe to our newsletter and follow us on every social network today";
        var pages = Enumerable.Range(0, 6).Select(i => Page($"/p{i}", shared + "\nunique " + i)).ToArray();

        new BoilerplateContentRule().Evaluate(Ctx(pages)).Should().HaveCount(6);
        new BoilerplateContentRule().Evaluate(Ctx(pages.Take(3).ToArray())).Should().BeEmpty("too few pages to tell boilerplate from content");
    }

    [Fact]
    public void Outdated_JudgesOnlyAvailableDateSignals()
    {
        var old = Page("/old", Words(300, "o"), date: Now.AddYears(-3));
        var fresh = Page("/new", Words(300, "n"), date: Now.AddMonths(-6));
        var unknown = Page("/unknown", Words(300, "k"));

        new OutdatedContentRule().Evaluate(Ctx(old, fresh, unknown)).Should().ContainSingle().Which.Url.Should().EndWith("/old");
    }

    [Fact]
    public void Incomplete_ChecksTypeExpectations_AndExemptsUtility()
    {
        var onlyOneBlock = Page("/blog/a", Words(400, "a"), ContentPageTypes.Article);                      // 1 block, needs 3
        var noH1 = Page("/blog/b", "one\ntwo\nthree", ContentPageTypes.Article, headings: Array.Empty<ContentHeading>());
        var complete = Page("/blog/c", "one\ntwo\nthree", ContentPageTypes.Article);
        var utility = Page("/contact", "x", ContentPageTypes.Utility, headings: Array.Empty<ContentHeading>());

        new IncompletePageContentRule().Evaluate(Ctx(onlyOneBlock, noH1, complete, utility)).Select(h => h.Url)
            .Should().BeEquivalentTo("https://e.com/blog/a", "https://e.com/blog/b");
    }

    [Fact]
    public void Classify_UsesStructuredDataFirst_ThenUrlSegments()
    {
        ContentPageFactory.Classify("https://e.com/products/x", Array.Empty<string>()).Should().Be(ContentPageTypes.Product);
        ContentPageFactory.Classify("https://e.com/blog/post", Array.Empty<string>()).Should().Be(ContentPageTypes.Article);
        ContentPageFactory.Classify("https://e.com/contact", Array.Empty<string>()).Should().Be(ContentPageTypes.Utility);
        ContentPageFactory.Classify("https://e.com/", Array.Empty<string>()).Should().Be(ContentPageTypes.Landing);
        ContentPageFactory.Classify("https://e.com/blog/post", new[] { "Product" }).Should().Be(ContentPageTypes.Product);
    }

    [Fact]
    public void Engine_AThrowingRuleFailsOnlyItself_AndFingerprintIsStable()
    {
        var engine = new ContentRuleEngine(new IContentRule[] { new ThrowingRule(), new ThinContentRule() }, NullLogger<ContentRuleEngine>.Instance);
        var defs = new[]
        {
            ContentRuleCatalog.Definitions.First(d => d.RuleCode == "CONTENT-002") with { RuleCode = "CONTENT-099" },
            ContentRuleCatalog.Find("CONTENT-001")!
        };

        var outcomes = engine.Evaluate(Ctx(Page("/thin", Words(10, "t"))), defs).ToList();

        outcomes.Single(o => o.Rule.RuleCode == "CONTENT-099").Failed.Should().BeTrue();
        outcomes.Single(o => o.Rule.RuleCode == "CONTENT-001").Findings.Should().ContainSingle();
        ContentRuleEngine.Fingerprint("CONTENT-001", "https://e.com/a").Should().Be(ContentRuleEngine.Fingerprint("CONTENT-001", "https://e.com/a"))
            .And.NotBe(ContentRuleEngine.Fingerprint("CONTENT-002", "https://e.com/a"));
    }

    private sealed class ThrowingRule : IContentRule
    {
        public string RuleCode => "CONTENT-099";
        public IEnumerable<ContentFinding> Evaluate(ContentAuditContext audit) => throw new InvalidOperationException("boom");
    }
}
