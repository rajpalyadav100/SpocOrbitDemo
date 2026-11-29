using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SpocOrbit.Platform.Application.Crawling;

/// <summary>Pure HTML helpers: internal-link extraction, title, content hash.</summary>
public static partial class HtmlAnalyzer
{
    /// <summary>Absolute, normalized http(s) links found in &lt;a href&gt; that are on the same site.</summary>
    public static IReadOnlyList<string> ExtractInternalLinks(string html, Uri baseUri, bool allowSubdomains)
    {
        var results = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in HrefRegex().Matches(html))
        {
            var href = m.Groups[1].Value;
            if (href.StartsWith('#') || href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
                href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) ||
                href.StartsWith("tel:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var normalized = UrlNormalizer.Normalize(href, baseUri);
            if (normalized is null || !Uri.TryCreate(normalized, UriKind.Absolute, out var abs))
            {
                continue;
            }
            if (UrlNormalizer.IsSameSite(baseUri, abs, allowSubdomains) && seen.Add(normalized))
            {
                results.Add(normalized);
            }
        }
        return results;
    }

    /// <summary>
    /// DG-ON-002: every http(s) link in &lt;a href&gt;, resolved against <paramref name="pageUri"/> (the page that contains it) and
    /// normalised with the crawl-queue policy. Scope (same site / allowed domains) is decided by the caller.
    /// </summary>
    public static IReadOnlyList<string> ExtractLinks(string html, Uri pageUri)
    {
        var results = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in HrefRegex().Matches(html))
        {
            var href = m.Groups[1].Value;
            if (href.StartsWith('#') || href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
                href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) ||
                href.StartsWith("tel:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var normalized = UrlNormalizer.NormalizeForCrawl(href, pageUri);
            if (normalized is not null && seen.Add(normalized))
            {
                results.Add(normalized);
            }
        }
        return results;
    }

    public static string? ExtractTitle(string html)
    {
        var m = TitleRegex().Match(html);
        if (!m.Success)
        {
            return null;
        }
        var title = WebUtilityDecode(m.Groups[1].Value).Trim();
        return title.Length == 0 ? null : (title.Length > 300 ? title[..300] : title);
    }

    public static string ContentHash(string html)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(html));
        return Convert.ToHexString(bytes);
    }

    private static string WebUtilityDecode(string s) => System.Net.WebUtility.HtmlDecode(s);

    [GeneratedRegex("<a\\b[^>]*?href\\s*=\\s*[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase)]
    private static partial Regex HrefRegex();

    [GeneratedRegex("<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex TitleRegex();
}
