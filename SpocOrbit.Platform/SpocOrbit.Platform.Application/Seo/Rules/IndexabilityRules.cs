using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Rules;

public sealed class CanonicalRule : IRule
{
    public string RuleId => "CANONICAL";
    public IEnumerable<RuleFinding> Evaluate(SeoPageContext p)
    {
        if (p.Html is null) yield break;
        var canonical = SeoHtml.LinkHref(p.Html, "canonical");
        if (canonical is null)
        {
            yield return new RuleFinding("SEO_CANONICAL_MISSING", SeoCategory.Indexability, SeoSeverity.Info, p.FinalUrl,
                "No rel=canonical link.", "Add a <link rel=\"canonical\"> to declare the preferred URL for this page.");
            yield break;
        }
        var normCanon = UrlNormalizer.Normalize(canonical, new Uri(p.FinalUrl));
        var normSelf = UrlNormalizer.Normalize(p.FinalUrl);
        if (normCanon is not null && normSelf is not null &&
            !string.Equals(normCanon, normSelf, StringComparison.OrdinalIgnoreCase))
            yield return new RuleFinding("SEO_CANONICAL_MISMATCH", SeoCategory.Indexability, SeoSeverity.Info, p.FinalUrl,
                $"Canonical points to {normCanon}", "Confirm this page should be canonicalised to a different URL.");
    }
}

public sealed class RobotsIndexabilityRule : IRule
{
    public string RuleId => "ROBOTS";
    public IEnumerable<RuleFinding> Evaluate(SeoPageContext p)
    {
        if (p.Html is null) yield break;
        var robots = SeoHtml.MetaContent(p.Html, "robots");
        if (robots is not null && robots.Contains("noindex", StringComparison.OrdinalIgnoreCase))
            yield return new RuleFinding("SEO_NOINDEX", SeoCategory.Indexability, SeoSeverity.Warning, p.FinalUrl,
                $"meta robots: \"{robots}\"", "This page is set to noindex — remove it if the page should appear in search results.");
    }
}

public sealed class RedirectRule : IRule
{
    public string RuleId => "REDIRECT";
    public IEnumerable<RuleFinding> Evaluate(SeoPageContext p)
    {
        var from = UrlNormalizer.Normalize(p.RequestedUrl);
        var to = UrlNormalizer.Normalize(p.FinalUrl);
        if (from is not null && to is not null && !string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
            yield return new RuleFinding("SEO_REDIRECT", SeoCategory.Links, SeoSeverity.Info, p.RequestedUrl,
                $"Redirects to {to}", "Update internal links to point directly at the final URL to avoid redirect hops.");
    }
}
