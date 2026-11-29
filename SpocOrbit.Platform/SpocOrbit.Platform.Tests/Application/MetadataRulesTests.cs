using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Seo.Metadata;
using SpocOrbit.Platform.Application.Seo.Technical;
using SpocOrbit.Platform.Domain.Enum;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-005: pure rule tests - missing vs extraction-failed, normalized and language-scoped duplicates, guidance-only length, H1 rules, rule isolation.</summary>
public sealed class MetadataRulesTests
{
    private static readonly MetadataAnalysisOptions Options = new();

    private static MetadataPage Page(string path, string? title = "A title", string? description = "A description", string? language = "en",
        IReadOnlyList<MetadataHeading>? headings = null, bool facts = true) => new()
    {
        CrawlPageId = Guid.NewGuid(),
        Url = "https://e.com" + path,
        Title = title,
        MetaDescription = description,
        Language = language,
        Headings = headings ?? new[] { new MetadataHeading(1, "Heading", 1) },
        Technical = new TechnicalPage { Url = "https://e.com" + path, HasFacts = facts, ExtractionStatus = facts ? "Completed" : "Failed" }
    };

    private static MetadataAuditContext Ctx(params MetadataPage[] pages) => new(pages);

    [Fact]
    public void MissingTitle_FlagsExtractedPagesOnly_NeverAnExtractionFailure()
    {
        var failed = Page("/failed", title: null, facts: false);
        var missing = Page("/missing", title: "  ");
        var ok = Page("/ok");

        var hits = new MissingTitleRule().Evaluate(Ctx(failed, missing, ok), Options).ToList();

        hits.Should().ContainSingle().Which.Url.Should().Be("https://e.com/missing");
    }

    [Fact]
    public void DuplicateTitle_IsNormalizedAndLanguageScoped_AndKeepsTheOriginalValue()
    {
        var a = Page("/a", title: "Hello   World");
        var b = Page("/b", title: " hello world ");
        var otherLanguage = Page("/c", title: "Hello World", language: "fr");
        var unique = Page("/d", title: "Something else");

        var hits = new DuplicateTitleRule().Evaluate(Ctx(a, b, otherLanguage, unique), Options).ToList();

        hits.Select(h => h.Url).Should().BeEquivalentTo("https://e.com/a", "https://e.com/b");
        hits.Single(h => h.Url.EndsWith("/a")).Actual.Should().Be("Hello   World");
    }

    [Fact]
    public void LengthRules_AreGuidance_Configurable_AndSkipMissingValues()
    {
        MetadataRuleCatalog.Find("META-005")!.IsGuidance.Should().BeTrue();
        MetadataRuleCatalog.Find("META-005")!.Severity.Should().Be(SeoSeverity.Info);

        var tooShort = Page("/short", title: "Short");
        var inRange = Page("/ok", title: new string('x', 40));
        var missing = Page("/missing", title: null);

        new TitleLengthRule().Evaluate(Ctx(tooShort, inRange, missing), Options).Should().ContainSingle().Which.Url.Should().EndWith("/short");
        new TitleLengthRule().Evaluate(Ctx(tooShort), new MetadataAnalysisOptions { TitleMinLength = 3, TitleMaxLength = 60 }).Should().BeEmpty();
    }

    [Fact]
    public void HeadingRules_FlagMissingAndMultipleH1_AndMultipleH1IsNotAWarningOrError()
    {
        var none = Page("/none", headings: Array.Empty<MetadataHeading>());
        var two = Page("/two", headings: new[] { new MetadataHeading(1, "One", 1), new MetadataHeading(1, "Two", 2) });
        var one = Page("/one");

        new MissingH1Rule().Evaluate(Ctx(none, two, one), Options).Should().ContainSingle().Which.Url.Should().EndWith("/none");
        new MultipleH1Rule().Evaluate(Ctx(none, two, one), Options).Should().ContainSingle().Which.Url.Should().EndWith("/two");
        MetadataRuleCatalog.Find("HEAD-002")!.Severity.Should().Be(SeoSeverity.Info);
    }

    [Fact]
    public void Engine_AThrowingRuleFailsOnlyItself_AndFingerprintIsStable()
    {
        var engine = new MetadataRuleEngine(new IMetadataRule[] { new ThrowingRule(), new MissingTitleRule() }, NullLogger<MetadataRuleEngine>.Instance);
        var defs = new[]
        {
            MetadataRuleCatalog.Find("META-001")!,
            MetadataRuleCatalog.Definitions.First(d => d.RuleCode == "META-002") with { RuleCode = "META-099" }
        };

        var outcomes = engine.Evaluate(Ctx(Page("/a", title: null)), Options, defs).ToList();

        outcomes.Single(o => o.Rule.RuleCode == "META-099").Failed.Should().BeTrue();
        outcomes.Single(o => o.Rule.RuleCode == "META-001").Findings.Should().ContainSingle();
        MetadataRuleEngine.Fingerprint("META-001", "https://e.com/a").Should().Be(MetadataRuleEngine.Fingerprint("META-001", "https://e.com/a"));
    }

    private sealed class ThrowingRule : IMetadataRule
    {
        public string RuleCode => "META-099";
        public IEnumerable<MetadataFinding> Evaluate(MetadataAuditContext audit, MetadataAnalysisOptions options) => throw new InvalidOperationException("boom");
    }
}
