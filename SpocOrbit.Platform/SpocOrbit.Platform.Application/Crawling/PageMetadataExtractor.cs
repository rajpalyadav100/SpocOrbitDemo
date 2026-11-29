using System.Net;
using System.Text.RegularExpressions;

namespace SpocOrbit.Platform.Application.Crawling;

public sealed record PageHeading(int Level, string Text);

/// <summary>An outbound link with its anchor text and rel attribute (null when absent).</summary>
public sealed record PageLink(string Url, string? Anchor, string? Rel);

public sealed record PageMetadata(
    string? Title, string? MetaDescription, string? CanonicalUrl, IReadOnlyList<PageHeading> Headings, IReadOnlyList<PageLink> Links);

/// <summary>
/// DG-OFF-002: pure, regex-based extraction of the discovery fields (title, meta description, canonical, H1-H6, links with anchor and rel).
/// Reuses <see cref="HtmlAnalyzer.ExtractTitle"/> and <see cref="UrlNormalizer.NormalizeForCrawl"/>. Malformed HTML never throws: each part is
/// extracted independently and a regex timeout simply ends that part with what was collected so far.
/// </summary>
public static class PageMetadataExtractor
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(250);
    private const RegexOptions Opts = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline;

    private static readonly Regex Attr = new("([a-zA-Z_:][-a-zA-Z0-9_:.]*)\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)'|([^\\s\"'>]+))", Opts, Timeout);
    private static readonly Regex MetaTag = new("<meta\\b[^>]*>", Opts, Timeout);
    private static readonly Regex LinkTag = new("<link\\b[^>]*>", Opts, Timeout);
    private static readonly Regex Heading = new("<h([1-6])\\b[^>]*>(.*?)</h\\1\\s*>", Opts, Timeout);
    private static readonly Regex Anchor = new("<a\\b([^>]*)>(.*?)</a\\s*>", Opts, Timeout);
    private static readonly Regex Tags = new("<[^>]+>", Opts, Timeout);
    private static readonly Regex Spaces = new("\\s+", Opts, Timeout);

    public static PageMetadata Extract(string html, Uri pageUri, int maxLinks)
    {
        string? title = null, description = null, canonical = null;
        var headings = new List<PageHeading>();
        var links = new List<PageLink>();

        Safe(() => title = HtmlAnalyzer.ExtractTitle(html));
        Safe(() => description = FindMetaDescription(html));
        Safe(() => canonical = FindCanonical(html, pageUri));
        Safe(() => CollectHeadings(html, headings));
        Safe(() => CollectLinks(html, pageUri, maxLinks, links));
        return new PageMetadata(title, description, canonical, headings, links);
    }

    private static void Safe(Action action)
    {
        try { action(); }
        catch (RegexMatchTimeoutException) { /* keep what was collected */ }
        catch (ArgumentException) { /* malformed value: skip this part */ }
    }

    private static Dictionary<string, string> Attributes(string tag)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in Attr.Matches(tag))
        {
            var value = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Success ? m.Groups[3].Value : m.Groups[4].Value;
            map.TryAdd(m.Groups[1].Value, WebUtility.HtmlDecode(value));
        }
        return map;
    }

    private static string? FindMetaDescription(string html)
    {
        foreach (Match m in MetaTag.Matches(html))
        {
            var a = Attributes(m.Value);
            if (a.TryGetValue("name", out var name) && name.Equals("description", StringComparison.OrdinalIgnoreCase) && a.TryGetValue("content", out var content))
            {
                var text = Collapse(content);
                return text.Length == 0 ? null : Truncate(text, 2000);
            }
        }
        return null;
    }

    private static string? FindCanonical(string html, Uri pageUri)
    {
        foreach (Match m in LinkTag.Matches(html))
        {
            var a = Attributes(m.Value);
            if (a.TryGetValue("rel", out var rel) && rel.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains("canonical", StringComparer.OrdinalIgnoreCase)
                && a.TryGetValue("href", out var href))
            {
                return UrlNormalizer.NormalizeForCrawl(href, pageUri);
            }
        }
        return null;
    }

    private static void CollectHeadings(string html, List<PageHeading> into)
    {
        foreach (Match m in Heading.Matches(html))
        {
            var text = Collapse(Tags.Replace(m.Groups[2].Value, " "));
            if (text.Length > 0) into.Add(new PageHeading(int.Parse(m.Groups[1].Value), Truncate(text, 300)));
            if (into.Count >= 100) break;
        }
    }

    private static void CollectLinks(string html, Uri pageUri, int maxLinks, List<PageLink> into)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in Anchor.Matches(html))
        {
            var a = Attributes(m.Groups[1].Value);
            if (!a.TryGetValue("href", out var href)) continue;
            href = href.Trim();
            if (href.StartsWith('#') || href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)
                || href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) || href.StartsWith("tel:", StringComparison.OrdinalIgnoreCase)) continue;

            var url = UrlNormalizer.NormalizeForCrawl(href, pageUri);
            if (url is null || !seen.Add(url)) continue;

            var anchor = Collapse(Tags.Replace(m.Groups[2].Value, " "));
            a.TryGetValue("rel", out var rel);
            into.Add(new PageLink(url, anchor.Length == 0 ? null : Truncate(anchor, 200), string.IsNullOrWhiteSpace(rel) ? null : Truncate(rel.Trim(), 100)));
            if (into.Count >= maxLinks) break;
        }
    }

    private static string Collapse(string s) => Spaces.Replace(WebUtility.HtmlDecode(s), " ").Trim();
    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}
