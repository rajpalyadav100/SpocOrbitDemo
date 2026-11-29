using System.Text.Json;
using SpocOrbit.Platform.Application.Models.Metadata;
using SpocOrbit.Platform.Application.Models.Technical;
using SpocOrbit.Platform.Application.Seo.Technical;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Metadata;

/// <summary>DG-ON-005: turns a persisted crawl-page + SEO_PageFacts row into the pure <see cref="MetadataPage"/>. Facts are exposed only when
/// extraction Completed; malformed JSON degrades to "no data" and never throws.</summary>
public static class MetadataPageFactory
{
    public static MetadataPage Build(MetadataPageRow r)
    {
        var technical = TechnicalPageFactory.Build(new TechnicalPageRow
        {
            CrawlPageId = r.CrawlPageId, Url = r.Url, FinalUrl = r.FinalUrl, CrawlStatus = r.CrawlStatus, StatusCode = r.StatusCode,
            ContentType = r.ContentType, SkippedReason = r.SkippedReason, RedirectChainJson = r.RedirectChainJson,
            ExtractionStatus = r.ExtractionStatus, PageTitle = r.PageTitle, MetaDescription = r.MetaDescription, CanonicalUrl = r.CanonicalUrl,
            RobotsMeta = r.RobotsMeta, XRobotsTag = r.XRobotsTag
        });
        var hasFacts = r.ExtractionStatus == (int)ExtractionStatus.Completed;

        return new MetadataPage
        {
            CrawlPageId = r.CrawlPageId,
            Url = technical.Url,
            ExtractionStatus = technical.ExtractionStatus,
            Title = hasFacts ? r.PageTitle : null,
            MetaDescription = hasFacts ? r.MetaDescription : null,
            CanonicalUrl = hasFacts ? r.CanonicalUrl : null,
            Language = hasFacts ? r.Language : null,
            Viewport = hasFacts ? r.Viewport : null,
            WordCount = hasFacts ? r.WordCount : null,
            ContentType = r.ContentType,
            FetchedAt = r.FetchedAt,
            Headings = hasFacts ? ParseHeadings(r.HeadingsJson) : Array.Empty<MetadataHeading>(),
            OpenGraphKeys = hasFacts ? ParseKeys(r.OpenGraphJson) : Array.Empty<string>(),
            TwitterKeys = hasFacts ? ParseKeys(r.SocialMetadataJson) : Array.Empty<string>(),
            Technical = technical
        };
    }

    private static IReadOnlyList<MetadataHeading> ParseHeadings(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<MetadataHeading>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return Array.Empty<MetadataHeading>();
            var list = new List<MetadataHeading>();
            var index = 0;
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                index++;
                if (e.ValueKind != JsonValueKind.Object) continue;
                var level = Int(e, "level");
                if (level is < 1 or > 6) continue;
                var order = Int(e, "order");
                list.Add(new MetadataHeading(level, Str(e, "text") ?? string.Empty, order > 0 ? order : index));
            }
            return list.OrderBy(h => h.Order).ToList();
        }
        catch (JsonException)
        {
            return Array.Empty<MetadataHeading>();
        }
    }

    private static IReadOnlyCollection<string> ParseKeys(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<string>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return Array.Empty<string>();
            return doc.RootElement.EnumerateObject()
                .Where(p => !(p.Value.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(p.Value.GetString())) && p.Value.ValueKind != JsonValueKind.Null)
                .Select(p => p.Name).ToList();
        }
        catch (JsonException)
        {
            return Array.Empty<string>();
        }
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static int Int(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : 0;
}
