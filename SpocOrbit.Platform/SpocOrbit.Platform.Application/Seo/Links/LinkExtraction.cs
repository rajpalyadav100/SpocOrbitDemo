using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SpocOrbit.Platform.Application.Crawling;

namespace SpocOrbit.Platform.Application.Seo.Links;

/// <summary>An internal or external link read from a page's stored facts. <see cref="NormalizedTarget"/> is the shared normalized form used for matching.</summary>
public sealed record ExtractedLink(string TargetUrl, string NormalizedTarget, bool Internal, string? Anchor, string? Rel, bool Nofollow);

/// <summary>An image read from a page's stored facts. <see cref="Decorative"/> is true when the alt attribute is present but empty (intentional).</summary>
public sealed record ExtractedImage(string ImageUrl, string NormalizedUrl, string? Alt, bool Decorative, int? Width, int? Height, string? Loading);

/// <summary>
/// DG-ON-007: pure conversion of the stored page facts (<c>links_json</c>, <c>images_json</c>) into normalized, classified, de-duplicated occurrences.
/// URL normalization is the shared <see cref="UrlNormalizer.Normalize"/> (scheme/host case, default ports, fragments, trailing slash, escaping; the query
/// string is kept, so URL semantics never change). Internal vs external is decided by host comparison, never by a substring of the URL.
/// </summary>
public static class LinkExtraction
{
    private const int MaxAnchor = 2000;
    private const int MaxRel = 500;

    /// <summary>True when the target host is the website host (also its www / non-www form), a sub-domain when permitted, or covered by an allowed domain.</summary>
    public static bool IsInternal(Uri site, Uri target, bool allowSubdomains, IReadOnlyList<string>? allowedDomains)
    {
        if (HostPolicy.IsInScope(site, target, allowSubdomains, allowedDomains)) return true;
        return string.Equals(BareHost(site.Host), BareHost(target.Host), StringComparison.Ordinal);
    }

    private static string BareHost(string host)
    {
        var h = host.Trim().TrimEnd('.').ToLowerInvariant();
        return h.StartsWith("www.", StringComparison.Ordinal) ? h[4..] : h;
    }

    public static IReadOnlyList<ExtractedLink> ParseLinks(string? json, Uri site, bool allowSubdomains, IReadOnlyList<string>? allowedDomains)
    {
        var result = new List<ExtractedLink>();
        if (string.IsNullOrWhiteSpace(json)) return result;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return result;
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                var url = Str(el, "url");
                var normalized = UrlNormalizer.Normalize(url);
                if (normalized is null || !Uri.TryCreate(normalized, UriKind.Absolute, out var uri)) continue;

                var anchor = Truncate(Str(el, "text"), MaxAnchor);
                if (!seen.Add(normalized + "\n" + anchor)) continue; // same target and anchor twice on one page is one occurrence

                var rel = Truncate(Str(el, "rel"), MaxRel);
                var nofollow = el.TryGetProperty("nofollow", out var nf) && nf.ValueKind == JsonValueKind.True;
                result.Add(new ExtractedLink(url!.Trim(), normalized, IsInternal(site, uri, allowSubdomains, allowedDomains), anchor, rel, nofollow));
            }
        }
        catch (JsonException)
        {
            // Malformed facts for one page never abort the run: the page simply contributes no links.
        }
        return result;
    }

    public static IReadOnlyList<ExtractedImage> ParseImages(string? json)
    {
        var result = new List<ExtractedImage>();
        if (string.IsNullOrWhiteSpace(json)) return result;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return result;
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                var url = Str(el, "url");
                var normalized = UrlNormalizer.Normalize(url); // data: URIs and relative leftovers are not fetchable images
                if (normalized is null || !seen.Add(normalized)) continue;

                var altMissing = el.TryGetProperty("altMissing", out var am) && am.ValueKind == JsonValueKind.True;
                var alt = altMissing ? null : Truncate(Str(el, "alt") ?? string.Empty, MaxAnchor);
                result.Add(new ExtractedImage(url!.Trim(), normalized, alt, alt is { Length: 0 }, Int(el, "width"), Int(el, "height"),
                    Truncate(Str(el, "loading"), 50)));
            }
        }
        catch (JsonException)
        {
        }
        return result;
    }

    /// <summary>Redirect hops recorded by the crawler for a page: the stored chain length, or 1 when only a differing final URL is known.</summary>
    public static int Hops(string? redirectChainJson, string url, string? finalUrl)
    {
        if (!string.IsNullOrWhiteSpace(redirectChainJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(redirectChainJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Array && doc.RootElement.GetArrayLength() > 0) return doc.RootElement.GetArrayLength();
            }
            catch (JsonException)
            {
            }
        }
        return !string.IsNullOrWhiteSpace(finalUrl) && !string.Equals(UrlNormalizer.Normalize(finalUrl), UrlNormalizer.Normalize(url), StringComparison.Ordinal) ? 1 : 0;
    }

    /// <summary>Lowercase hex SHA-256 of the parts; identifies one occurrence within an audit (unique index per crawl job).</summary>
    public static string OccurrenceHash(params string?[] parts) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\u001f", parts.Select(p => p ?? string.Empty))))).ToLowerInvariant();

    private static string? Str(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static int? Int(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) && i >= 0 ? i : null;

    private static string? Truncate(string? value, int max) => value is not null && value.Length > max ? value[..max] : value;
}
