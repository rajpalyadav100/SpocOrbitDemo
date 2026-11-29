using System.Text.Json;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Application.Models.Technical;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Technical;

/// <summary>DG-ON-004: turns persisted crawl-page + SEO_PageFacts rows into the pure <see cref="TechnicalPage"/> model.
/// Malformed JSON degrades to "no data" for that element and never throws.</summary>
public static class TechnicalPageFactory
{
    public static TechnicalPage Build(TechnicalPageRow r)
    {
        var url = UrlNormalizer.Normalize(r.Url) ?? r.Url;
        var final = string.IsNullOrWhiteSpace(r.FinalUrl) ? null : UrlNormalizer.Normalize(r.FinalUrl) ?? r.FinalUrl;
        var hasFacts = r.ExtractionStatus == (int)ExtractionStatus.Completed;

        return new TechnicalPage
        {
            CrawlPageId = r.CrawlPageId,
            Url = url,
            FinalUrl = final,
            CrawlStatus = r.CrawlStatus,
            StatusCode = r.StatusCode,
            ContentType = r.ContentType,
            ContentLength = r.ResponseBytes,
            SkippedReason = r.SkippedReason,
            RedirectChain = ParseChain(r.RedirectChainJson),
            ExtractionStatus = r.ExtractionStatus is { } s ? ((ExtractionStatus)s).ToString() : "None",
            HasFacts = hasFacts,
            Title = hasFacts ? r.PageTitle : null,
            MetaDescription = hasFacts ? r.MetaDescription : null,
            CanonicalUrl = hasFacts ? r.CanonicalUrl : null,
            RobotsMeta = hasFacts ? r.RobotsMeta : null,
            XRobotsTag = hasFacts ? r.XRobotsTag : null,
            Headings = hasFacts ? ParseArray(r.HeadingsJson, e => new TechnicalHeading(Int(e, "level"), Str(e, "text") ?? string.Empty)) : Array.Empty<TechnicalHeading>(),
            Images = hasFacts ? ParseArray(r.ImagesJson, e => new TechnicalImage(Str(e, "url"), Bool(e, "altMissing"))) : Array.Empty<TechnicalImage>(),
            Links = hasFacts ? ParseLinks(r.LinksJson) : Array.Empty<TechnicalLink>(),
            Headers = ParseHeaders(r.ResponseHeadersJson),
            Hreflang = hasFacts ? ParseHreflang(r.HreflangJson) : Array.Empty<TechnicalHreflang>(),
            InsecureResources = hasFacts && !string.IsNullOrWhiteSpace(r.InsecureResourcesJson)
                ? ParseArray(r.InsecureResourcesJson, e => e.ValueKind == JsonValueKind.String ? e.GetString() : null)
                : null,
            DiscoverySource = r.DiscoverySource
        };
    }

    // GAP-08: hreflang URLs are normalized like crawl_pages.url so self-reference and return-link checks compare like with like.
    private static IReadOnlyList<TechnicalHreflang> ParseHreflang(string? json) =>
        ParseArray(json, e => Str(e, "hreflang") is { Length: > 0 } code && Str(e, "url") is { Length: > 0 } url
                ? new TechnicalHreflang(code.Trim(), UrlNormalizer.Normalize(url) ?? url)
                : null);

    private static IReadOnlyList<string> ParseChain(string? json) =>
        ParseArray(json, e => e.ValueKind == JsonValueKind.String ? e.GetString() : null)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => UrlNormalizer.Normalize(s) ?? s!)
            .ToList();

    private static IReadOnlyList<TechnicalLink> ParseLinks(string? json) =>
        ParseArray(json, e => new TechnicalLink(Str(e, "url") ?? string.Empty, string.Equals(Str(e, "type"), "internal", StringComparison.OrdinalIgnoreCase)))
            .Where(l => l.Url.Length > 0)
            .Select(l => l with { Url = UrlNormalizer.Normalize(l.Url) ?? l.Url })
            .ToList();

    private static IReadOnlyDictionary<string, string> ParseHeaders(string? json)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json)) return map;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return map;
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                if (p.Value.ValueKind == JsonValueKind.String) map[p.Name] = p.Value.GetString() ?? string.Empty;
            }
        }
        catch (JsonException)
        {
            // malformed headers JSON = no headers
        }
        return map;
    }

    private static IReadOnlyList<T> ParseArray<T>(string? json, Func<JsonElement, T?> map)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<T>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return Array.Empty<T>();
            return doc.RootElement.EnumerateArray().Select(map).Where(x => x is not null).Select(x => x!).ToList();
        }
        catch (JsonException)
        {
            return Array.Empty<T>();
        }
    }

    private static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static int Int(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : 0;

    private static bool Bool(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
}
