using System.Text.Json;
using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Rules;

/// <summary>A crawled URL that returned an error status is a broken/unreachable page.</summary>
public sealed class BrokenPageRule : IRule
{
    public string RuleId => "BROKEN";
    public IEnumerable<RuleFinding> Evaluate(SeoPageContext p)
    {
        if (p.StatusCode is >= 400)
            yield return new RuleFinding("SEO_BROKEN_PAGE", SeoCategory.Links, SeoSeverity.Error, p.FinalUrl,
                $"HTTP {p.StatusCode}", "Fix or remove links to this URL — it returns an error status.");
    }
}

public sealed class InternalLinkRule : IRule
{
    public string RuleId => "INTERNAL_LINKS";
    public IEnumerable<RuleFinding> Evaluate(SeoPageContext p)
    {
        if (p.Html is null) yield break;
        var links = HtmlAnalyzer.ExtractInternalLinks(p.Html, p.Root, allowSubdomains: true);
        if (links.Count == 0)
            yield return new RuleFinding("SEO_NO_INTERNAL_LINKS", SeoCategory.Links, SeoSeverity.Info, p.FinalUrl,
                "No internal links on the page.", "Add internal links so crawlers and users can navigate to related pages.");
    }
}

public sealed class ImageAltRule : IRule
{
    public string RuleId => "IMG_ALT";
    public IEnumerable<RuleFinding> Evaluate(SeoPageContext p)
    {
        if (p.Html is null) yield break;
        var missing = SeoHtml.ImagesMissingAlt(p.Html);
        if (missing > 0)
            yield return new RuleFinding("SEO_IMG_ALT_MISSING", SeoCategory.Media, SeoSeverity.Warning, p.FinalUrl,
                $"{missing} image(s) missing alt text.", "Add descriptive alt attributes to images for accessibility and image search.");
    }
}

public sealed class HttpsRule : IRule
{
    public string RuleId => "HTTPS";
    public IEnumerable<RuleFinding> Evaluate(SeoPageContext p)
    {
        var isHttps = Uri.TryCreate(p.FinalUrl, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps;
        if (!isHttps)
        {
            yield return new RuleFinding("SEO_NOT_HTTPS", SeoCategory.Security, SeoSeverity.Error, p.FinalUrl,
                "Page is not served over HTTPS.", "Serve the page over HTTPS and redirect HTTP to HTTPS.");
            yield break;
        }
        if (p.Html is not null && SeoHtml.HasInsecureResource(p.Html))
            yield return new RuleFinding("SEO_MIXED_CONTENT", SeoCategory.Security, SeoSeverity.Warning, p.FinalUrl,
                "Page references http:// resources.", "Load all scripts, styles and images over HTTPS to avoid mixed-content warnings.");
    }
}

public sealed class StructuredDataRule : IRule
{
    public string RuleId => "STRUCTURED_DATA";
    public IEnumerable<RuleFinding> Evaluate(SeoPageContext p)
    {
        if (p.Html is null) yield break;
        var blocks = SeoHtml.JsonLdBlocks(p.Html);
        if (blocks.Count == 0)
        {
            yield return new RuleFinding("SEO_STRUCTURED_DATA_MISSING", SeoCategory.StructuredData, SeoSeverity.Info, p.FinalUrl,
                "No JSON-LD structured data.", "Add schema.org JSON-LD to help search engines understand the page.");
            yield break;
        }
        foreach (var block in blocks)
        {
            if (!IsValidJson(block))
            {
                yield return new RuleFinding("SEO_STRUCTURED_DATA_INVALID", SeoCategory.StructuredData, SeoSeverity.Warning, p.FinalUrl,
                    "Invalid JSON-LD block.", "Fix the JSON-LD so it parses — malformed structured data is ignored by search engines.");
                yield break; // one finding per page is enough
            }
        }
    }

    private static bool IsValidJson(string s)
    {
        try { using var _ = JsonDocument.Parse(s); return true; }
        catch (JsonException) { return false; }
    }
}
