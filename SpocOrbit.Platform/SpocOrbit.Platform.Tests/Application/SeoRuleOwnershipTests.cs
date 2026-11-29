using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Seo;
using SpocOrbit.Platform.Application.Seo.Metadata;
using SpocOrbit.Platform.Application.Seo.Rules;
using SpocOrbit.Platform.Application.Seo.Technical;
using SpocOrbit.Platform.Domain.Enum;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>GAP-05: one owner per SEO check.</summary>
public sealed class SeoRuleOwnershipTests
{
    [Fact]
    public void Aliases_ResolveToOneOwner_ThatIsNeverItselfSuperseded()
    {
        SeoRuleOwnership.Aliases.Select(a => a.AliasCode).Should().OnlyHaveUniqueItems();
        SeoRuleOwnership.Aliases.Should().OnlyContain(a => !SeoRuleOwnership.IsSuperseded(a.OwnerCode));
        SeoRuleOwnership.OwnerOf("SEO_TITLE_MISSING").Should().Be("META-001");
        SeoRuleOwnership.OwnerOf("TECH-001").Should().Be("META-001");
        SeoRuleOwnership.OwnerOf("TECH-006").Should().Be("LINK-005");
        SeoRuleOwnership.OwnerOf("SEO_NOINDEX").Should().Be("TECH-004");
        SeoRuleOwnership.OwnerOf("SEO_TITLE_SHORT").Should().Be("SEO_TITLE_SHORT"); // not a duplicate: unchanged
    }

    [Fact]
    public void Apply_PageMissingTitle_ProducesOneOwnerFinding_WithTheMetadataFingerprint()
    {
        var engine = new SeoRuleEngine(new IRule[] { new TitleRule(), new ImageAltRule() });
        // The crawl-time engine sees the final URL; the module engines fingerprint the crawled (requested) URL.
        var page = new SeoPageContext("https://example.com/a", "https://example.com/a/", 200,
            "<html><body><img src=\"x.png\"></body></html>", new Uri("https://example.com"));

        var findings = SeoRuleOwnership.Apply(engine.Evaluate(page), page);

        var title = findings.Should().ContainSingle("the alt check is owned by IMG-001 and dropped at crawl time").Subject;
        title.RuleCode.Should().Be("META-001");
        title.Url.Should().Be("https://example.com/a");
        title.Severity.Should().Be(MetadataRuleCatalog.Find("META-001")!.Severity);
        title.Category.Should().Be(SeoCategory.Content);
        engine.Fingerprint(title).Should().Be(MetadataRuleEngine.Fingerprint("META-001", "https://example.com/a"),
            "the crawl-time and Metadata writers must update the same seo_findings row");
    }

    [Fact]
    public void Apply_HttpPage_RecodesToTech012_WithTheTechnicalFingerprintAndSeverity()
    {
        // GAP-08: SEO_NOT_HTTPS is owned by TECH-012; the stored row must merge with the Technical module's finding.
        var engine = new SeoRuleEngine(new IRule[] { new HttpsRule() });
        var page = new SeoPageContext("http://example.com/a", "http://example.com/a", 200, "<html><body></body></html>", new Uri("http://example.com"));

        var finding = SeoRuleOwnership.Apply(engine.Evaluate(page), page).Should().ContainSingle().Subject;

        finding.RuleCode.Should().Be("TECH-012");
        finding.Category.Should().Be(SeoCategory.Security);
        finding.Severity.Should().Be(SeoSeverity.Error);
        engine.Fingerprint(finding).Should().Be(TechnicalRuleEngine.Fingerprint("TECH-012", "http://example.com/a"));
        SeoRuleOwnership.OwnerOf("SEO_MIXED_CONTENT").Should().Be("TECH-013");
    }
}
