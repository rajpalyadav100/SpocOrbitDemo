using System.Text.RegularExpressions;

namespace SpocOrbit.Platform.Application.Seo;

/// <summary>Small pure HTML extractors shared by the SEO rules.</summary>
public static partial class SeoHtml
{
    public static string? Title(string html)
    {
        var m = TitleRegex().Match(html);
        return m.Success ? Decode(m.Groups[1].Value).Trim() : null;
    }

    public static string? MetaContent(string html, string name)
    {
        foreach (Match m in MetaRegex().Matches(html))
        {
            var tag = m.Value;
            var n = AttrRegex("name").Match(tag);
            if (n.Success && string.Equals(n.Groups[1].Value, name, StringComparison.OrdinalIgnoreCase))
            {
                var c = AttrRegex("content").Match(tag);
                return c.Success ? Decode(c.Groups[1].Value).Trim() : string.Empty;
            }
        }
        return null;
    }

    public static string? LinkHref(string html, string rel)
    {
        foreach (Match m in LinkRegex().Matches(html))
        {
            var tag = m.Value;
            var r = AttrRegex("rel").Match(tag);
            if (r.Success && r.Groups[1].Value.Split(' ').Any(v => string.Equals(v, rel, StringComparison.OrdinalIgnoreCase)))
            {
                var h = AttrRegex("href").Match(tag);
                return h.Success ? h.Groups[1].Value.Trim() : string.Empty;
            }
        }
        return null;
    }

    public static int CountTag(string html, string tag) =>
        Regex.Matches(html, $"<{tag}\\b", RegexOptions.IgnoreCase).Count;

    /// <summary>Number of &lt;img&gt; tags with no non-empty alt attribute.</summary>
    public static int ImagesMissingAlt(string html)
    {
        var missing = 0;
        foreach (Match m in ImgRegex().Matches(html))
        {
            var alt = AttrRegex("alt").Match(m.Value);
            if (!alt.Success || alt.Groups[1].Value.Trim().Length == 0)
            {
                missing++;
            }
        }
        return missing;
    }

    public static IReadOnlyList<string> JsonLdBlocks(string html)
    {
        var blocks = new List<string>();
        foreach (Match m in JsonLdRegex().Matches(html))
        {
            blocks.Add(m.Groups[1].Value.Trim());
        }
        return blocks;
    }

    /// <summary>First &lt;h1&gt;'s text content, or null if there isn't one.</summary>
    public static string? FirstH1(string html)
    {
        var m = H1Regex().Match(html);
        return m.Success ? Decode(StripTags(m.Groups[1].Value)).Trim() : null;
    }

    /// <summary>Up to <paramref name="max"/> src values (resolved against <paramref name="pageUrl"/> when relative)
    /// of &lt;img&gt; tags missing a non-empty alt attribute — used to ground an AI alt-text suggestion.</summary>
    public static IReadOnlyList<string> ImagesMissingAltSrcs(string html, string pageUrl, int max = 5)
    {
        var result = new List<string>();
        foreach (Match m in ImgRegex().Matches(html))
        {
            if (result.Count >= max) break;
            var alt = AttrRegex("alt").Match(m.Value);
            if (alt.Success && alt.Groups[1].Value.Trim().Length > 0) continue;

            var src = AttrRegex("src").Match(m.Value);
            if (!src.Success || string.IsNullOrWhiteSpace(src.Groups[1].Value)) continue;

            var raw = src.Groups[1].Value.Trim();
            var resolved = Uri.TryCreate(new Uri(pageUrl), raw, out var abs) ? abs.ToString() : raw;
            result.Add(resolved);
        }
        return result;
    }

    /// <summary>Rough plain-text extraction of the page body for AI context: strips script/style blocks
    /// and markup, collapses whitespace, and truncates to <paramref name="maxChars"/>. Not a full HTML
    /// parser — good enough to ground a copy suggestion, not for rendering.</summary>
    public static string VisibleText(string html, int maxChars)
    {
        var noScripts = ScriptOrStyleRegex().Replace(html, " ");
        var noTags = StripTags(noScripts);
        var decoded = Decode(noTags);
        var collapsed = WhitespaceRegex().Replace(decoded, " ").Trim();
        return collapsed.Length <= maxChars ? collapsed : collapsed[..maxChars];
    }

    private static string StripTags(string html) => TagRegex().Replace(html, " ");

    /// <summary>Real mixed-content resources on an https page: things the browser actively loads
    /// (img/script/iframe/audio/video/source/embed src, or a &lt;link&gt; stylesheet/preload href) —
    /// NOT a plain &lt;a href="http://..."&gt; hyperlink, which browsers never flag as mixed content
    /// and which this rule must not treat as something to "fix" (a page can legitimately link to a
    /// non-HTTPS site; that was the bug — the old regex matched any href, including anchors, so a
    /// page with an ordinary outbound link could never pass this rule no matter what was changed).</summary>
    public static bool HasInsecureResource(string html) => InsecureResRegex().IsMatch(html);

    private static string Decode(string s) => System.Net.WebUtility.HtmlDecode(s);

    private static Regex AttrRegex(string attr) =>
        new($"{attr}\\s*=\\s*[\"']([^\"']*)[\"']", RegexOptions.IgnoreCase);

    [GeneratedRegex("<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex TitleRegex();
    [GeneratedRegex("<meta\\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex MetaRegex();
    [GeneratedRegex("<link\\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex LinkRegex();
    [GeneratedRegex("<img\\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex ImgRegex();
    [GeneratedRegex("<script[^>]*type\\s*=\\s*[\"']application/ld\\+json[\"'][^>]*>(.*?)</script>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex JsonLdRegex();
    [GeneratedRegex("\\bsrc\\s*=\\s*[\"']http://|<link\\b[^>]*\\bhref\\s*=\\s*[\"']http://", RegexOptions.IgnoreCase)]
    private static partial Regex InsecureResRegex();
    [GeneratedRegex("<h1\\b[^>]*>(.*?)</h1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex H1Regex();
    [GeneratedRegex("<(script|style)\\b[^>]*>.*?</\\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ScriptOrStyleRegex();
    [GeneratedRegex("<[^>]+>")]
    private static partial Regex TagRegex();
    [GeneratedRegex("\\s+")]
    private static partial Regex WhitespaceRegex();
}
