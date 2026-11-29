using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Seo;
using SpocOrbit.Platform.Application.Seo.Rules;
using SpocOrbit.Platform.Domain.Enum;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

public sealed class SeoRuleEngineTests
{
    private static readonly Uri Root = new("https://example.com");

    [Fact]
    public void Evaluate_AggregatesFindingsFromAllRules()
    {
        var engine = new SeoRuleEngine(new IRule[] { new TitleRule(), new H1Rule(), new ImageAltRule() });
        var page = new SeoPageContext("https://example.com/p", "https://example.com/p", 200,
            "<html><img src=\"a.png\"></html>", Root); // no title, no h1, img missing alt
        var codes = engine.Evaluate(page).Select(f => f.RuleCode).ToArray();
        codes.Should().Contain(new[] { "SEO_TITLE_MISSING", "SEO_H1_MISSING", "SEO_IMG_ALT_MISSING" });
    }

    [Fact]
    public void Fingerprint_IsStable_AndReproducible()
    {
        var engine = new SeoRuleEngine(System.Array.Empty<IRule>());
        var f = new RuleFinding("SEO_TITLE_MISSING", SeoCategory.Content, SeoSeverity.Error, "https://example.com/p", "e", "d");
        var a = engine.Fingerprint(f);
        var b = engine.Fingerprint(f with { Evidence = "different evidence wording" });
        a.Should().Be(b);                       // fingerprint ignores evidence wording → reproducible/dedup
        a.Should().HaveLength(64);              // SHA-256 hex
    }

    [Fact]
    public void Fingerprint_DiffersByUrlAndRule()
    {
        var engine = new SeoRuleEngine(System.Array.Empty<IRule>());
        var f1 = new RuleFinding("SEO_TITLE_MISSING", SeoCategory.Content, SeoSeverity.Error, "https://example.com/a", null, "d");
        var f2 = f1 with { Url = "https://example.com/b" };
        var f3 = f1 with { RuleCode = "SEO_H1_MISSING" };
        engine.Fingerprint(f1).Should().NotBe(engine.Fingerprint(f2));
        engine.Fingerprint(f1).Should().NotBe(engine.Fingerprint(f3));
    }
}
