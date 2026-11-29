using SpocOrbit.Platform.Application.Seo.Content;
using SpocOrbit.Platform.Application.Seo.Links;
using SpocOrbit.Platform.Application.Seo.Metadata;
using SpocOrbit.Platform.Application.Seo.Sitemap;
using SpocOrbit.Platform.Application.Seo.StructuredData;
using SpocOrbit.Platform.Application.Services;

namespace SpocOrbit.Platform.Application.Fixes;

/// <summary>DG-GAP-04: Fix Center content and titles for On-Page rules, derived from each module's code-defined rule catalog so the
/// remediation text has one source. Impact is the rule description and the first step is the rule recommendation. A per-rule entry in
/// <c>Fixes/Content/*.json</c> wins over the derived one (used where catalog wording trips <see cref="FixOutputValidator"/>).
/// TECH rules have no code catalog (their text is seed data) and keep the template-level JSON entry.</summary>
internal static class OnPageFixContent
{
    private const string ReviewStep = "Re-run the audit and check that the issue no longer appears.";

    private sealed record Module(string WhereStep, ReferenceDto Reference);

    private sealed record Rule(string RuleCode, string Name, string Description, string Recommendation, Module Module);

    private static readonly Module ContentModule = new("Make the change in the page's main content or its CMS entry.",
        new ReferenceDto("Google: Creating helpful, reliable, people-first content",
            "https://developers.google.com/search/docs/fundamentals/creating-helpful-content"));

    private static readonly Module LinksModule = new("Make the change in the page template, menu or content block that contains the link.",
        new ReferenceDto("Google: Link best practices", "https://developers.google.com/search/docs/crawling-indexing/links-crawlable"));

    private static readonly Module ImagesModule = new("Make the change in the image file or in the markup that displays it.",
        new ReferenceDto("Google: Image SEO best practices", "https://developers.google.com/search/docs/appearance/google-images"));

    private static readonly Module SitemapModule = new("Make the change in the sitemap file, the tool that generates it, or robots.txt.",
        new ReferenceDto("Google: Build and submit a sitemap",
            "https://developers.google.com/search/docs/crawling-indexing/sitemaps/build-sitemap"));

    private static readonly Module StructuredDataModule = new("Make the change in the JSON-LD or microdata that the page outputs.",
        new ReferenceDto("Google: Introduction to structured data",
            "https://developers.google.com/search/docs/appearance/structured-data/intro-structured-data"));

    private static readonly Module MetadataModule = new("Make the change in the page template or CMS field that outputs this element.",
        new ReferenceDto("Google: Meta tags that Google supports", "https://developers.google.com/search/docs/crawling-indexing/special-tags"));

    private static readonly IReadOnlyList<Rule> Rules =
        ContentRuleCatalog.Definitions.Select(d => new Rule(d.RuleCode, d.RuleName, d.Description, d.Recommendation, ContentModule))
            .Concat(LinkImageRuleCatalog.Definitions.Select(d => new Rule(d.RuleCode, d.RuleName, d.Description, d.Recommendation,
                d.IssueKind == LinkImageRuleCatalog.ImageIssueKind ? ImagesModule : LinksModule)))
            .Concat(SitemapRuleCatalog.Defaults.Select(d => new Rule(d.RuleCode, d.RuleName, d.Description, d.Recommendation, SitemapModule)))
            .Concat(StructuredDataRuleCatalog.Definitions.Select(d => new Rule(d.Code, d.Name, d.Description, d.Recommendation, StructuredDataModule)))
            .Concat(MetadataRuleCatalog.Definitions.Select(d => new Rule(d.RuleCode, d.RuleName, d.Description, d.Recommendation, MetadataModule)))
            .ToList();

    /// <summary>Rule names for codes that have no accessibility title (cannibalization has no catalog, so it is named here).</summary>
    private static readonly IReadOnlyDictionary<string, string> Names = Rules
        .Select(r => KeyValuePair.Create(r.RuleCode, r.Name))
        .Append(KeyValuePair.Create(CannibalizationService.FixRuleCode, "Keyword Cannibalization"))
        .ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);

    /// <summary>One content entry per On-Page rule code, keyed by rule code.</summary>
    internal static IEnumerable<KeyValuePair<string, FixContentEntry>> Entries() =>
        Rules.Select(r => KeyValuePair.Create(r.RuleCode, new FixContentEntry(r.Description,
            new[] { r.Recommendation, r.Module.WhereStep, ReviewStep }, new[] { r.Module.Reference })));

    /// <summary>The catalog name of an On-Page rule, or null for any other code.</summary>
    internal static string? Name(string ruleCode) => Names.TryGetValue(ruleCode, out var name) ? name : null;
}
