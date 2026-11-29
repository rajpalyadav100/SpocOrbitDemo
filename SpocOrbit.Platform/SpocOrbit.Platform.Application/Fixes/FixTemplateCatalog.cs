using SpocOrbit.Platform.Application.Fixes.Templates;
using SpocOrbit.Platform.Application.Seo.Content;
using SpocOrbit.Platform.Application.Seo.Links;
using SpocOrbit.Platform.Application.Seo.Sitemap;
using SpocOrbit.Platform.Application.Services;

namespace SpocOrbit.Platform.Application.Fixes;

/// <summary>Rule code → fix template (BE-FIX-001). Every rule the SEO and accessibility scanners can emit has a template;
/// <c>fix.a11y.generic</c> also catches accessibility rules added after this catalogue was written (e.g. A11Y_UNMAPPED), so
/// an accessibility problem never ends up without guidance. SEO codes outside the catalogue have no template.</summary>
public static class FixTemplateCatalog
{
    public const string GenericAccessibilityKey = "fix.a11y.generic";

    private static readonly IFixTemplate GenericAccessibility = new GuidanceTemplate(GenericAccessibilityKey, 45,
        "A11Y_ARIA_ALLOWED_ATTR", "A11Y_ARIA_ATTR_INVALID", "A11Y_ARIA_FIELD_NAME", "A11Y_ARIA_HIDDEN_FOCUSABLE",
        "A11Y_ARIA_ROLE_INVALID", "A11Y_AUTOCOMPLETE_VALID", "A11Y_BYPASS", "A11Y_FORM_FIELD_MULTIPLE_LABELS",
        "A11Y_LINK_IN_TEXT_BLOCK", "A11Y_NESTED_INTERACTIVE", "A11Y_SCROLLABLE_REGION_FOCUSABLE", "A11Y_TABINDEX_POSITIVE",
        "A11Y_VALID_LANG", "A11Y_VIDEO_CAPTION_MISSING");

    // DG-GAP-06: snippet templates for the Links/Images rules whose evidence names the element to change. Declared before Templates so
    // they are initialised first; the guidance templates below take the remaining catalog codes, so a new catalog rule still gets guidance.
    private static readonly IFixTemplate[] OnPageSnippetTemplates =
    {
        new OnPageImageAltTemplate(), new OnPageImageDimensionsTemplate(), new OnPageLinkTargetTemplate()
    };

    private static readonly HashSet<string> OnPageSnippetCodes = OnPageSnippetTemplates.SelectMany(t => t.RuleCodes).ToHashSet(StringComparer.Ordinal);

    private static readonly IReadOnlyList<IFixTemplate> Templates = new IFixTemplate[]
    {
        // SEO
        new SeoTitleMissingTemplate(), new SeoTitleLengthTemplate(), new SeoMetaDescriptionTemplate(), new SeoH1Template(),
        new SeoCanonicalMissingTemplate(), new SeoCanonicalInvalidTemplate(), new SeoIndexabilityTemplate(),
        new SeoRedirectsTemplate(), new SeoHttpsTemplate(), new SeoImageAltTemplate(), new SeoStructuredDataTemplate(),
        new GuidanceTemplate("fix.seo.internal_links", 50, "SEO_NO_INTERNAL_LINKS"),
        new GuidanceTemplate("fix.seo.broken_link", 60, "SEO_BROKEN_PAGE"),
        // DG-ON-004: Technical SEO rules. Guidance only (the stored page facts hold no markup to rewrite); the per-rule
        // remediation text lives in dbo.seo_technical_rules.recommendation_template.
        new GuidanceTemplate("fix.seo.technical", 50, "TECH-001", "TECH-002", "TECH-003", "TECH-004", "TECH-005", "TECH-006",
            "TECH-007", "TECH-008", "TECH-009", "TECH-010",
            "TECH-014"), // GAP-35: click depth; Generate is unchanged, so no version bump
        // GAP-08: TECH-011 hreflang guidance (TECH-012 / TECH-013 use SeoHttpsTemplate above).
        new GuidanceTemplate("fix.seo.hreflang", 50, "TECH-011"),
        // DG-ON-005: Metadata and Heading rules. Guidance only; the remediation text lives in MetadataRuleCatalog.
        new GuidanceTemplate("fix.seo.metadata", 50, "META-001", "META-002", "META-003", "META-004", "META-005", "META-006", "META-007",
            "META-008", "META-009", "META-010", "META-011", "HEAD-001", "HEAD-002", "HEAD-003", "HEAD-004"),
        // DG-GAP-04: Content, Links, Images, Sitemap and Cannibalization rules. Guidance only; codes come from each module's rule catalog
        // and the per-rule remediation text is derived from the same catalogs (OnPageFixContent).
        new GuidanceTemplate("fix.seo.content", 50, ContentRuleCatalog.Definitions.Select(d => d.RuleCode).ToArray()),
        // DG-GAP-06: codes owned by a snippet template (OnPageSnippetTemplates) are left out; Generate is unchanged, so no version bump.
        new GuidanceTemplate("fix.seo.links", 50, LinkImageRuleCatalog.Definitions
            .Where(d => d.IssueKind == LinkImageRuleCatalog.LinkIssueKind && !OnPageSnippetCodes.Contains(d.RuleCode)).Select(d => d.RuleCode).ToArray()),
        new GuidanceTemplate("fix.seo.images", 50, LinkImageRuleCatalog.Definitions
            .Where(d => d.IssueKind == LinkImageRuleCatalog.ImageIssueKind && !OnPageSnippetCodes.Contains(d.RuleCode)).Select(d => d.RuleCode).ToArray()),
        OnPageSnippetTemplates[0], OnPageSnippetTemplates[1], OnPageSnippetTemplates[2],
        new GuidanceTemplate("fix.seo.sitemap", 50, SitemapRuleCatalog.Defaults.Select(d => d.RuleCode).ToArray()),
        new GuidanceTemplate("fix.seo.cannibalization", 40, CannibalizationService.FixRuleCode),

        // Accessibility
        new A11yImageAltTemplate(), new A11yFormLabelTemplate(), new A11yButtonNameTemplate(), new A11yLinkNameTemplate(),
        new A11yHtmlLangTemplate(), new A11yColorContrastTemplate(), new A11yMetaViewportTemplate(), new A11yFrameTitleTemplate(),
        new A11yAriaAttrsTemplate(),
        new GuidanceTemplate("fix.a11y.structure", 50, "A11Y_HEADING_ORDER", "A11Y_LANDMARK_MAIN_MISSING", "A11Y_REGION",
            "A11Y_LIST_STRUCTURE", "A11Y_DUPLICATE_ID", "A11Y_PAGE_HEADING_ONE", "A11Y_EMPTY_HEADING"),
        GenericAccessibility
    };

    private static readonly IReadOnlyDictionary<string, IFixTemplate> ByRule = BuildIndex();

    public static IReadOnlyList<IFixTemplate> All => Templates;

    /// <summary>Every rule code with a dedicated (non-fallback) template.</summary>
    public static IReadOnlyCollection<string> KnownRuleCodes => ByRule.Keys.ToList();

    public static IFixTemplate? Get(string ruleCode)
    {
        if (ByRule.TryGetValue(ruleCode, out var template)) return template;
        return ruleCode.StartsWith("A11Y_", StringComparison.Ordinal) ? GenericAccessibility : null;
    }

    public static bool Has(string ruleCode) => Get(ruleCode) is not null;

    private static IReadOnlyDictionary<string, IFixTemplate> BuildIndex()
    {
        var index = new Dictionary<string, IFixTemplate>(StringComparer.Ordinal);
        foreach (var template in Templates)
        {
            foreach (var code in template.RuleCodes) index.Add(code, template);
        }

        return index;
    }
}
