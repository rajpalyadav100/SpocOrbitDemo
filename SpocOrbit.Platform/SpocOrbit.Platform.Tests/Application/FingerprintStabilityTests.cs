using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Seo;
using SpocOrbit.Platform.Domain.Enum;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-MON-001: the regression engine's correctness depends entirely on fingerprints being
/// stable (same issue → same fingerprint, run after run) and distinct (different issue → different
/// fingerprint) — these are the load-bearing properties, tested explicitly here even though the
/// underlying fingerprinting itself was built for DG-SEO-001/DG-A11Y-001.</summary>
public class FingerprintStabilityTests
{
    [Fact]
    public void SeoFingerprint_SameRuleAndUrl_IsStableAcrossRuns()
    {
        var engine = new SeoRuleEngine(Array.Empty<IRule>());
        var finding = new RuleFinding("SEO_TITLE_MISSING", SeoCategory.Content, SeoSeverity.Error,
            "https://example.com/pricing", null, "d");

        var first = engine.Fingerprint(finding);
        var second = engine.Fingerprint(finding);

        first.Should().Be(second);
    }

    [Fact]
    public void SeoFingerprint_DifferentUrl_ProducesDifferentFingerprint()
    {
        var engine = new SeoRuleEngine(Array.Empty<IRule>());
        var a = new RuleFinding("SEO_TITLE_MISSING", SeoCategory.Content, SeoSeverity.Error, "https://example.com/pricing", null, "d");
        var b = new RuleFinding("SEO_TITLE_MISSING", SeoCategory.Content, SeoSeverity.Error, "https://example.com/contact", null, "d");

        engine.Fingerprint(a).Should().NotBe(engine.Fingerprint(b));
    }

    [Fact]
    public void SeoFingerprint_DifferentRuleCode_ProducesDifferentFingerprint()
    {
        var engine = new SeoRuleEngine(Array.Empty<IRule>());
        var a = new RuleFinding("SEO_TITLE_MISSING", SeoCategory.Content, SeoSeverity.Error, "https://example.com/", null, "d");
        var b = new RuleFinding("SEO_H1_MISSING", SeoCategory.Content, SeoSeverity.Warning, "https://example.com/", null, "d");

        engine.Fingerprint(a).Should().NotBe(engine.Fingerprint(b));
    }

    [Fact]
    public void SeoFingerprint_UnaffectedByEvidenceOrDescriptionChanging()
    {
        // Evidence/description text can legitimately vary run-to-run without the underlying issue
        // being a "different" issue — the fingerprint must be keyed only on rule+url, or every crawl
        // would misclassify unchanged issues as New/Resolved pairs.
        var engine = new SeoRuleEngine(Array.Empty<IRule>());
        var a = new RuleFinding("SEO_TITLE_MISSING", SeoCategory.Content, SeoSeverity.Error, "https://example.com/", "ev1", "first description");
        var b = new RuleFinding("SEO_TITLE_MISSING", SeoCategory.Content, SeoSeverity.Error, "https://example.com/", "ev2", "different description");

        engine.Fingerprint(a).Should().Be(engine.Fingerprint(b));
    }
}
