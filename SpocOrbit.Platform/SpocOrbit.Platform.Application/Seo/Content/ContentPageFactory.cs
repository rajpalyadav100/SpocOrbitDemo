using System.Globalization;
using System.Text.Json;
using SpocOrbit.Platform.Application.Models.Content;
using SpocOrbit.Platform.Application.Models.Technical;
using SpocOrbit.Platform.Application.Seo.Technical;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Content;

/// <summary>DG-ON-006: turns a persisted crawl-page + SEO_PageFacts row into the pure <see cref="ContentPage"/>. Facts are exposed only when extraction
/// Completed; malformed JSON degrades to "no data" and never throws. Page type comes from structured-data types first, then URL path segments.</summary>
public static class ContentPageFactory
{
    private static readonly HashSet<string> UtilitySegments = new(StringComparer.OrdinalIgnoreCase)
    {
        "contact", "contact-us", "privacy", "privacy-policy", "terms", "terms-of-service", "terms-and-conditions", "login", "signin", "sign-in",
        "register", "signup", "sign-up", "cart", "checkout", "account", "search", "sitemap", "cookie-policy", "cookies", "thank-you", "404"
    };

    private static readonly HashSet<string> ProductSegments = new(StringComparer.OrdinalIgnoreCase) { "product", "products", "shop", "store", "item", "items" };
    private static readonly HashSet<string> ServiceSegments = new(StringComparer.OrdinalIgnoreCase) { "service", "services", "solutions" };
    private static readonly HashSet<string> ArticleSegments = new(StringComparer.OrdinalIgnoreCase)
        { "blog", "news", "article", "articles", "post", "posts", "guide", "guides" };
    private static readonly HashSet<string> LandingSegments = new(StringComparer.OrdinalIgnoreCase) { "lp", "landing", "campaign" };

    public static ContentPage Build(ContentPageRow r)
    {
        var technical = TechnicalPageFactory.Build(new TechnicalPageRow
        {
            CrawlPageId = r.CrawlPageId, Url = r.Url, FinalUrl = r.FinalUrl, CrawlStatus = r.CrawlStatus, StatusCode = r.StatusCode,
            ContentType = r.ContentType, SkippedReason = r.SkippedReason, RedirectChainJson = r.RedirectChainJson,
            ExtractionStatus = r.ExtractionStatus, PageTitle = r.PageTitle, MetaDescription = r.MetaDescription, CanonicalUrl = r.CanonicalUrl,
            RobotsMeta = r.RobotsMeta, XRobotsTag = r.XRobotsTag
        });
        var hasFacts = r.ExtractionStatus == (int)ExtractionStatus.Completed;
        var (types, date) = hasFacts ? ParseStructuredData(r.StructuredDataJson) : (Array.Empty<string>(), (DateTimeOffset?)null);

        return new ContentPage
        {
            CrawlPageId = r.CrawlPageId,
            Url = r.Url,
            Title = hasFacts ? r.PageTitle : null,
            Language = hasFacts ? r.Language : null,
            ExtractionStatus = technical.ExtractionStatus,
            FetchedAt = r.FetchedAt,
            PageType = Classify(r.Url, types),
            Headings = hasFacts ? ParseHeadings(r.HeadingsJson) : Array.Empty<ContentHeading>(),
            IsAnalyzable = technical.IsAnalyzable,
            MainText = hasFacts ? r.MainContentText : null,
            DateSignal = date
        };
    }

    public static string Classify(string url, IReadOnlyCollection<string> structuredTypes)
    {
        bool Has(params string[] names) => structuredTypes.Any(t => names.Contains(t, StringComparer.OrdinalIgnoreCase));

        if (Has("ContactPage", "CheckoutPage", "SearchResultsPage", "PrivacyPolicy")) return ContentPageTypes.Utility;
        if (Has("Product", "ProductGroup")) return ContentPageTypes.Product;
        if (Has("Article", "BlogPosting", "NewsArticle", "TechArticle")) return ContentPageTypes.Article;
        if (Has("Service", "ProfessionalService")) return ContentPageTypes.Service;

        var path = Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.AbsolutePath : url;
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0) return ContentPageTypes.Landing;
        if (segments.Any(UtilitySegments.Contains)) return ContentPageTypes.Utility;
        if (segments.Any(ProductSegments.Contains)) return ContentPageTypes.Product;
        if (segments.Any(ServiceSegments.Contains)) return ContentPageTypes.Service;
        if (segments.Any(ArticleSegments.Contains)) return ContentPageTypes.Article;
        if (segments.Any(LandingSegments.Contains)) return ContentPageTypes.Landing;
        return ContentPageTypes.General;
    }

    private static (string[] Types, DateTimeOffset? Date) ParseStructuredData(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return (Array.Empty<string>(), null);
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return (Array.Empty<string>(), null);

            var types = new List<string>();
            DateTimeOffset? modified = null, published = null;
            foreach (var node in doc.RootElement.EnumerateArray())
            {
                if (node.ValueKind != JsonValueKind.Object) continue;
                if (node.TryGetProperty("types", out var t) && t.ValueKind == JsonValueKind.Array)
                    types.AddRange(t.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!));
                if (node.TryGetProperty("data", out var data)) CollectDates(data, 0, ref modified, ref published);
            }
            return (types.ToArray(), modified ?? published);
        }
        catch (JsonException)
        {
            return (Array.Empty<string>(), null);
        }
    }

    private static void CollectDates(JsonElement e, int depth, ref DateTimeOffset? modified, ref DateTimeOffset? published)
    {
        if (depth > 6) return;
        switch (e.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var p in e.EnumerateObject())
                {
                    if (p.Value.ValueKind == JsonValueKind.String && TryDate(p.Value.GetString(), out var d))
                    {
                        if (p.NameEquals("dateModified")) modified = Max(modified, d);
                        else if (p.NameEquals("datePublished")) published = Max(published, d);
                    }
                    else
                    {
                        CollectDates(p.Value, depth + 1, ref modified, ref published);
                    }
                }
                break;
            case JsonValueKind.Array:
                foreach (var i in e.EnumerateArray()) CollectDates(i, depth + 1, ref modified, ref published);
                break;
        }
    }

    private static bool TryDate(string? s, out DateTimeOffset d) =>
        DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out d);

    private static DateTimeOffset Max(DateTimeOffset? a, DateTimeOffset b) => a is { } x && x > b ? x : b;

    private static IReadOnlyList<ContentHeading> ParseHeadings(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<ContentHeading>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return Array.Empty<ContentHeading>();
            var list = new List<ContentHeading>();
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                if (e.ValueKind != JsonValueKind.Object) continue;
                var level = e.TryGetProperty("level", out var l) && l.ValueKind == JsonValueKind.Number && l.TryGetInt32(out var i) ? i : 0;
                if (level is < 1 or > 6) continue;
                var text = e.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() ?? string.Empty : string.Empty;
                list.Add(new ContentHeading(level, text));
            }
            return list;
        }
        catch (JsonException)
        {
            return Array.Empty<ContentHeading>();
        }
    }
}
