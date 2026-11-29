using System.Text.RegularExpressions;
using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Application.Fixes;
using SpocOrbit.Platform.Application.Fixes.Templates;
using SpocOrbit.Platform.Application.Seo.Content;
using SpocOrbit.Platform.Application.Seo.Links;
using SpocOrbit.Platform.Application.Seo.Metadata;
using SpocOrbit.Platform.Application.Seo.Sitemap;
using SpocOrbit.Platform.Application.Seo.StructuredData;
using SpocOrbit.Platform.Application.Seo.Technical;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer.Migrations;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-FIX-001: scoring and review rules, content safety, template output and the rule-to-fix coverage checks.
/// All pure — no database, browser or network.</summary>
public class FixTemplateTests
{
    private static readonly string[] SeoRuleCodes =
    {
        "SEO_BROKEN_PAGE", "SEO_CANONICAL_MISMATCH", "SEO_CANONICAL_MISSING", "SEO_H1_MISSING", "SEO_H1_MULTIPLE", "SEO_IMG_ALT_MISSING",
        "SEO_META_DESC_LENGTH", "SEO_META_DESC_MISSING", "SEO_MIXED_CONTENT", "SEO_NOINDEX", "SEO_NOT_HTTPS", "SEO_NO_INTERNAL_LINKS",
        "SEO_REDIRECT", "SEO_STRUCTURED_DATA_INVALID", "SEO_STRUCTURED_DATA_MISSING", "SEO_TITLE_LONG", "SEO_TITLE_MISSING", "SEO_TITLE_SHORT"
    };

    private static FixContext Context(string ruleCode, IReadOnlyList<FixElement>? elements = null, string? evidence = null,
        string reviewType = "Automated", bool isCurrent = true, string url = "https://example.com/pricing") => new(
        ruleCode, ruleCode.StartsWith("A11Y_") ? ProblemSource.Accessibility : ProblemSource.Seo, Guid.Parse("11111111-1111-1111-1111-111111111111"),
        "fp-test", url, "Example", "https://example.com", "d", evidence, reviewType, "New", isCurrent, false,
        elements?.Count ?? 0, elements ?? Array.Empty<FixElement>(), null);

    private static FixElement Element(string html, string? summary = null) => new(new[] { "main > .target" }, html, summary);

    // ---------------- confidence and review ----------------

    [Theory]
    [InlineData(100, "High")]
    [InlineData(80, "High")]
    [InlineData(79, "Medium")]
    [InlineData(50, "Medium")]
    [InlineData(49, "Low")]
    [InlineData(0, "Low")]
    public void Band_FollowsTheDocumentedBoundaries(int score, string band) => ConfidenceBands.For(score).Should().Be(band);

    [Fact]
    public void LowConfidence_IsNeverReadyToUse_WhateverTheReviewRequirement()
    {
        foreach (var requirement in new[] { ReviewRequirements.None, ReviewRequirements.Recommended, ReviewRequirements.Required })
        {
            ReviewClassifier.Presentation(ConfidenceBands.Low, requirement).Should().Be(FixPresentations.ManualReviewRequired);
        }

        ReviewClassifier.Presentation(ConfidenceBands.High, ReviewRequirements.None).Should().Be(FixPresentations.ReadyToUse);
        ReviewClassifier.Presentation(ConfidenceBands.Medium, ReviewRequirements.None).Should().Be(FixPresentations.ReviewBeforeUse);
    }

    [Fact]
    public void Confidence_CapsApplyAndEachOneIsListedAsAFactor()
    {
        var template = new A11yImageAltTemplate(); // base 60
        var draft = new FixDraft(FixTypes.ContentChange) { MayBeIntentional = true, ValueDerived = true };

        var result = ConfidenceCalculator.Compute(template, draft, Context("A11Y_IMAGE_ALT", reviewType: "NeedsReview", isCurrent: false));

        result.Score.Should().Be(40); // 60 +10 (evidence) +10 (derived) -10 (not current) = 70, then capped at 40 for NeedsReview
        result.Band.Should().Be("Low");
        result.Factors.Select(f => f.Code).Should().Contain(new[]
        {
            ConfidenceFactorCodes.TemplateBase, ConfidenceFactorCodes.EvidenceComplete, ConfidenceFactorCodes.ValueDerived,
            ConfidenceFactorCodes.NotCurrent, ConfidenceFactorCodes.NeedsReviewFinding
        });
        result.Factors.Sum(f => f.Effect).Should().Be(result.Score); // the factors add up to the score
    }

    [Fact]
    public void Review_IsRequiredForPlaceholdersAndIntentionalSettings_RecommendedForServerConfig_NoneOtherwise()
    {
        var plain = new FixDraft(FixTypes.CodeChange);
        ReviewClassifier.Classify(ConfidenceBands.High, plain, Context("SEO_CANONICAL_MISSING")).Requirement.Should().Be(ReviewRequirements.None);

        var config = new FixDraft(FixTypes.ConfigChange);
        ReviewClassifier.Classify(ConfidenceBands.High, config, Context("SEO_REDIRECT")).Requirement.Should().Be(ReviewRequirements.Recommended);

        var intentional = new FixDraft(FixTypes.ConfigChange) { MayBeIntentional = true };
        var result = ReviewClassifier.Classify(ConfidenceBands.High, intentional, Context("SEO_NOINDEX"));
        result.Requirement.Should().Be(ReviewRequirements.Required);
        result.Reasons.Select(r => r.Code).Should().Contain(ReviewReasonCodes.MayBeIntentional);
    }

    // ---------------- content safety ----------------

    [Theory]
    [InlineData("<img src=\"x\" onerror=\"alert(1)\">")]
    [InlineData("<a href=\"javascript:alert(1)\">x</a>")]
    [InlineData("<div><script>alert(1)</script></div>")]
    [InlineData("<div style=\"width: expression(alert(1))\">")]
    [InlineData("<p>a‮b</p>")]
    public void UnsafeMarkup_IsRecognised(string html) => ContentSafetyGuard.IsUnsafeHtml(html).Should().BeTrue();

    [Fact]
    public void OrdinaryMarkup_IsNotFlagged_AndATemplateMayAcceptItsOwnRootTag()
    {
        ContentSafetyGuard.IsUnsafeHtml("<img src=\"/a.png\" alt=\"\">").Should().BeFalse();
        ContentSafetyGuard.IsUnsafeHtml("<iframe src=\"/map\"></iframe>").Should().BeTrue();
        ContentSafetyGuard.IsUnsafeHtml("<iframe src=\"/map\"></iframe>", "iframe").Should().BeFalse();
    }

    [Fact]
    public void SnippetEditor_ChangesOneAttribute_EncodesTheValue_AndLeavesTheRestAlone()
    {
        var edited = HtmlSnippetEditor.SetAttribute("<a href=\"/x\" class=\"btn\"><b>Go</b></a>", "aria-label", "Say \"hi\" & <go>");

        edited.Should().Be("<a href=\"/x\" class=\"btn\" aria-label=\"Say &quot;hi&quot; &amp; &lt;go&gt;\"><b>Go</b></a>");
        HtmlSnippetEditor.SetAttribute("not html", "alt", "x").Should().BeNull();
    }

    // ---------------- template output ----------------

    [Fact]
    public void ColorContrast_SuggestsTheNearestPassingColour_AndReportsBothRatios()
    {
        var summary = "Fix any of the following:\n  Element has insufficient color contrast of 2.85 (foreground color: #999999, " +
                      "background color: #ffffff, font size: 10.5pt (14px), font weight: normal). Expected contrast ratio of 4.5:1";

        var draft = new A11yColorContrastTemplate().Generate(Context("A11Y_COLOR_CONTRAST", new[] { Element("<p class=\"muted\">Text</p>", summary) }));

        var example = draft.Examples.Should().ContainSingle().Subject;
        example.After.Should().Contain("color: #767676;");
        example.Language.Should().Be("css");
        ((double)draft.Metadata["contrastAfter"]!).Should().BeGreaterThanOrEqualTo(4.5);
        draft.Metadata["contrastBefore"].Should().Be(2.85);
    }

    [Fact]
    public void MetaViewport_DropsOnlyTheZoomBlockingParts()
    {
        var html = "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1, maximum-scale=1, user-scalable=no\">";

        var draft = new A11yMetaViewportTemplate().Generate(Context("A11Y_VIEWPORT_ZOOM_DISABLED", new[] { Element(html) }));

        draft.Examples.Single().After.Should().Be("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        draft.ValueDerived.Should().BeTrue();
    }

    [Fact]
    public void Placeholders_AreNeverExecutable_AndTheOutputValidatorRejectsAnythingThatIs()
    {
        var draft = new A11yFormLabelTemplate().Generate(Context("A11Y_FORM_LABEL", new[] { Element("<input type=\"text\" name=\"q\">") }));
        var example = draft.Examples.Single();

        example.Placeholders.Should().OnlyContain(p => ContentSafetyGuard.IsValidPlaceholder(p.Token));
        FixOutputValidator.Validate("impact", new[] { "step" }, draft.Examples, null).Should().BeNull();

        var tampered = new[] { example with { After = "<script>alert(1)</script>", Placeholders = Array.Empty<PlaceholderDto>() } };
        FixOutputValidator.Validate("impact", new[] { "step" }, tampered, null).Should().Be("unsafe_html_introduced");
    }

    // ---------------- rule-to-fix coverage and wording ----------------

    [Fact]
    public void EveryRuleTheScannersCanEmit_HasATemplate_AndReviewedContent()
    {
        var a11yCodes = Regex.Matches(ReadEmbeddedScript("V017__accessibility_scanner.sql"), @"N'(A11Y_[A-Z0-9_]+)'")
            .Select(m => m.Groups[1].Value).Distinct().ToList();
        a11yCodes.Should().HaveCountGreaterThan(30); // guards against the regex silently matching nothing

        foreach (var code in SeoRuleCodes.Concat(a11yCodes))
        {
            var template = FixTemplateCatalog.Get(code);
            template.Should().NotBeNull($"{code} needs a fix template");
            (FixContentCatalog.All.ContainsKey(code) || FixContentCatalog.All.ContainsKey(template!.TemplateKey))
                .Should().BeTrue($"{code} needs reviewed content (steps, impact, references)");
        }
    }

    [Fact]
    public void EveryContentEntry_HasStepsAndAllowlistedReferences_AndAvoidsBannedWording()
    {
        var allowedHosts = new[] { "dequeuniversity.com", "www.w3.org", "developers.google.com", "developer.mozilla.org", "schema.org" };

        foreach (var (key, entry) in FixContentCatalog.All)
        {
            entry.Steps.Count.Should().BeInRange(2, 8, key);
            entry.Steps.Should().OnlyContain(s => s.Length <= 300, key);
            entry.References.Should().OnlyContain(r => allowedHosts.Contains(new Uri(r.Url).Host), key);
            FixOutputValidator.Validate(entry.Impact, entry.Steps, Array.Empty<CodeExampleDto>(), null)
                .Should().BeNull($"{key} must not promise or imply an automatic change");
        }
    }

    [Fact]
    public void TemplateKeysAndVersions_AreUnique_AndEveryRuleCodeBelongsToOneTemplate()
    {
        FixTemplateCatalog.All.Select(t => t.TemplateKey).Should().OnlyHaveUniqueItems();
        FixTemplateCatalog.All.Should().OnlyContain(t => t.Version >= 1);
        FixTemplateCatalog.All.SelectMany(t => t.RuleCodes).Should().OnlyHaveUniqueItems();
    }

    // ---------------- DG-GAP-04: On-Page rule coverage ----------------

    [Fact]
    public void EveryOnPageRuleCode_HasAGuidanceTemplate_AndReviewedContent()
    {
        var technicalCodes = typeof(ITechnicalRule).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ITechnicalRule).IsAssignableFrom(t))
            .Select(t => ((ITechnicalRule)Activator.CreateInstance(t)!).RuleCode);

        var codes = ContentRuleCatalog.Definitions.Select(d => d.RuleCode)
            .Concat(LinkImageRuleCatalog.Definitions.Select(d => d.RuleCode))
            .Concat(SitemapRuleCatalog.Defaults.Select(d => d.RuleCode))
            .Concat(StructuredDataRuleCatalog.Definitions.Select(d => d.Code))
            .Concat(MetadataRuleCatalog.Definitions.Select(d => d.RuleCode))
            .Concat(technicalCodes)
            .Append(CannibalizationService.FixRuleCode)
            .ToList();
        codes.Should().HaveCountGreaterThan(60); // guards against a catalog or the reflection silently returning nothing

        foreach (var code in codes)
        {
            var template = FixTemplateCatalog.Get(code);
            template.Should().NotBeNull($"{code} needs a fix template");
            // DG-GAP-06: the Links/Images rules whose evidence names the element get a snippet; every other On-Page rule stays guidance only.
            if (OnPageSnippetRuleCodes.Contains(code)) template!.FixType.Should().NotBe(FixTypes.GuidanceOnly, code);
            else if (OnPageConfigChangeRuleCodes.Contains(code)) template!.FixType.Should().Be(FixTypes.ConfigChange, code);
            else template!.FixType.Should().Be(FixTypes.GuidanceOnly, code);
            FixContentCatalog.Get(template.TemplateKey, code).Should().NotBeNull($"{code} needs reviewed content (steps, impact, references)");
        }
    }

    // ---------------- DG-GAP-06: Content, Links and Images templates ----------------

    private static readonly string[] OnPageSnippetRuleCodes = { "IMG-001", "IMG-004", "LINK-001", "LINK-002", "LINK-005", "LINK-006" };

    /// <summary>GAP-27: the GAP-08 HTTPS rules share <c>fix.seo.https</c>, a server configuration fix rather than guidance only.</summary>
    private static readonly string[] OnPageConfigChangeRuleCodes = { "TECH-012", "TECH-013" };

    [Fact]
    public void EveryImplementedContentLinkAndImageRule_ResolvesToATemplate_WithReviewedContent()
    {
        // Reads the rule classes, not the catalogs the templates are built from, so a rule added without a template fails here.
        var assembly = typeof(IContentRule).Assembly;
        var codes = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IContentRule).IsAssignableFrom(t))
            .Select(t => ((IContentRule)Activator.CreateInstance(t)!).RuleCode)
            .Concat(assembly.GetTypes()
                .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ILinkImageRule).IsAssignableFrom(t))
                .Select(t => ((ILinkImageRule)Activator.CreateInstance(t)!).RuleCode))
            .ToList();
        codes.Should().HaveCount(19); // CONTENT-001..009, LINK-001..006, IMG-001..004

        foreach (var code in codes)
        {
            var template = FixTemplateCatalog.Get(code);
            template.Should().NotBeNull($"{code} needs a fix template");
            FixContentCatalog.Get(template!.TemplateKey, code).Should().NotBeNull($"{code} needs reviewed content (steps, impact, references)");
        }
    }

    [Theory]
    [InlineData("LINK-002", "Links to https://example.com/old, which redirects to https://example.com/new (1 hop(s)). Update the link to the final URL.")]
    [InlineData("LINK-006", "Links to https://example.com/old, whose canonical URL is https://example.com/new.")]
    public void LinkTarget_ReplacesTheHrefWithTheAddressFromTheEvidence(string ruleCode, string evidence)
    {
        var template = FixTemplateCatalog.Get(ruleCode)!;

        var draft = template.Generate(Context(ruleCode, evidence: evidence));

        var example = draft.Examples.Should().ContainSingle().Subject;
        example.Before.Should().Be("<a href=\"https://example.com/old\">");
        example.After.Should().Be("<a href=\"https://example.com/new\">");
        draft.ValueDerived.Should().BeTrue();
        FixOutputValidator.Validate("impact", new[] { "step" }, draft.Examples, null).Should().BeNull();
    }

    [Fact]
    public void LinkTarget_BrokenLinkGetsAPlaceholder_AndAnOffSiteAddressFallsBackToGuidance()
    {
        var template = new OnPageLinkTargetTemplate();

        var broken = template.Generate(Context("LINK-001", evidence: "Links to https://example.com/gone, which returns HTTP 404."));
        var example = broken.Examples.Should().ContainSingle().Subject;
        example.Placeholders.Should().ContainSingle().Which.Token.Should().Be("[URL of a working, relevant page]");
        FixOutputValidator.Validate("impact", new[] { "step" }, broken.Examples, null).Should().BeNull();

        var offSite = template.Generate(Context("LINK-002", evidence: "Links to https://example.com/old, which redirects to https://other.test/new (1 hop(s))."));
        offSite.FixType.Should().Be(FixTypes.GuidanceOnly);
        offSite.Examples.Should().BeEmpty();
    }

    [Fact]
    public void ImageAlt_KeepsTheCurrentAltInBefore_AndAsksForADescription()
    {
        var draft = new OnPageImageAltTemplate().Generate(Context("IMG-001",
            evidence: "Image https://cdn.example.net/a.png has a non-descriptive alt text: \"image\"."));

        var example = draft.Examples.Should().ContainSingle().Subject;
        example.Before.Should().Be("<img src=\"https://cdn.example.net/a.png\" alt=\"image\">");
        example.After.Should().Be("<img src=\"https://cdn.example.net/a.png\" alt=\"[Describe what the image shows]\">");
        FixOutputValidator.Validate("impact", new[] { "step" }, draft.Examples, null).Should().BeNull();
    }

    [Fact]
    public void ImageDimensions_AddsOnlyTheMissingAttribute()
    {
        var draft = new OnPageImageDimensionsTemplate().Generate(Context("IMG-004", evidence: "Image https://example.com/a.png has no height attribute."));

        var example = draft.Examples.Should().ContainSingle().Subject;
        example.After.Should().Be("<img src=\"https://example.com/a.png\" height=\"[Displayed height in px]\">");
        example.Placeholders.Should().ContainSingle();
        FixOutputValidator.Validate("impact", new[] { "step" }, draft.Examples, null).Should().BeNull();
    }

    [Fact]
    public void OnPageRuleContent_TakesTheRemediationTextFromTheRuleCatalog()
    {
        var rule = LinkImageRuleCatalog.Find("LINK-001")!;

        var content = FixContentCatalog.Get("fix.seo.links", "LINK-001")!;

        content.Impact.Should().Be(rule.Description);
        content.Steps[0].Should().Be(rule.Recommendation);
    }

    [Fact]
    public void Title_OnPageRule_IsTheCatalogName() =>
        FixRuleTitles.Title("CONTENT-001", AccessibilityRuleSet.Empty).Should().Be("Thin Content");

    [Fact]
    public void Gap08TechnicalRules_HaveFixTemplates()
    {
        FixTemplateCatalog.Get("TECH-011")!.TemplateKey.Should().Be("fix.seo.hreflang");
        FixTemplateCatalog.Get("TECH-012")!.TemplateKey.Should().Be("fix.seo.https");
        FixTemplateCatalog.Get("TECH-013")!.TemplateKey.Should().Be("fix.seo.https");
    }

    private static string ReadEmbeddedScript(string fileName)
    {
        var assembly = typeof(SqlScriptMigrator).Assembly;
        var name = assembly.GetManifestResourceNames().Single(n => n.EndsWith(fileName, StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
        return reader.ReadToEnd();
    }
}
