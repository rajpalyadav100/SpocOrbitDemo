using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Rules;

public sealed class TitleRule : IRule
{
    public string RuleId => "TITLE";
    public IEnumerable<RuleFinding> Evaluate(SeoPageContext p)
    {
        if (p.Html is null) yield break;
        var title = SeoHtml.Title(p.Html);
        if (string.IsNullOrWhiteSpace(title))
        {
            yield return new RuleFinding("SEO_TITLE_MISSING", SeoCategory.Content, SeoSeverity.Error, p.FinalUrl,
                "No non-empty <title> element.", "Add a descriptive <title> of about 30–60 characters.");
            yield break;
        }
        if (title.Length < 30)
            yield return new RuleFinding("SEO_TITLE_SHORT", SeoCategory.Content, SeoSeverity.Warning, p.FinalUrl,
                $"Title is {title.Length} chars: \"{title}\"", "Lengthen the title to about 30–60 characters.");
        else if (title.Length > 60)
            yield return new RuleFinding("SEO_TITLE_LONG", SeoCategory.Content, SeoSeverity.Warning, p.FinalUrl,
                $"Title is {title.Length} chars: \"{Trim(title)}\"", "Shorten the title to about 30–60 characters so it isn't truncated.");
    }
    private static string Trim(string s) => s.Length <= 80 ? s : s[..80] + "…";
}

public sealed class MetaDescriptionRule : IRule
{
    public string RuleId => "META_DESC";
    public IEnumerable<RuleFinding> Evaluate(SeoPageContext p)
    {
        if (p.Html is null) yield break;
        var desc = SeoHtml.MetaContent(p.Html, "description");
        if (desc is null || desc.Length == 0)
        {
            yield return new RuleFinding("SEO_META_DESC_MISSING", SeoCategory.Content, SeoSeverity.Warning, p.FinalUrl,
                "No meta description.", "Add a meta description of about 50–160 characters summarising the page.");
            yield break;
        }
        if (desc.Length < 50 || desc.Length > 160)
            yield return new RuleFinding("SEO_META_DESC_LENGTH", SeoCategory.Content, SeoSeverity.Info, p.FinalUrl,
                $"Meta description is {desc.Length} chars.", "Aim for a meta description of about 50–160 characters.");
    }
}

public sealed class H1Rule : IRule
{
    public string RuleId => "H1";
    public IEnumerable<RuleFinding> Evaluate(SeoPageContext p)
    {
        if (p.Html is null) yield break;
        var count = SeoHtml.CountTag(p.Html, "h1");
        if (count == 0)
            yield return new RuleFinding("SEO_H1_MISSING", SeoCategory.Content, SeoSeverity.Warning, p.FinalUrl,
                "No <h1> heading.", "Add a single <h1> that describes the page's main topic.");
        else if (count > 1)
            yield return new RuleFinding("SEO_H1_MULTIPLE", SeoCategory.Content, SeoSeverity.Info, p.FinalUrl,
                $"{count} <h1> headings.", "Use exactly one <h1> per page for a clear content hierarchy.");
    }
}
