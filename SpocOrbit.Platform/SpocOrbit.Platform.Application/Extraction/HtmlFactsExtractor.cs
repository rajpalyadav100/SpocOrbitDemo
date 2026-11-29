using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Extraction;

/// <summary>
/// DG-ON-003: pure, deterministic HTML -> normalized facts extractor. Same HTML + same <see cref="Version"/> always yields the same
/// output (and the same <see cref="ExtractedPageFacts.ContentHash"/>). It never throws: malformed markup degrades to missing
/// elements, and an unexpected parser error becomes a Failed result with a safe code/message. Raw HTML is never returned.
/// Regex-based like <c>SeoHtml</c> (no HTML parser package is referenced); bump <see cref="Version"/> whenever output can change.
/// </summary>
public static partial class HtmlFactsExtractor
{
    /// <summary>Stored in <c>SEO_PageFacts.extraction_version</c>; bump on any change to extraction output.</summary>
    public const string Version = "1.3.0"; // 1.1.0 (DG-ON-006): main content text; 1.2.0 (BE-ON-009): Microdata nodes and invalid JSON-LD snippets in structured_data_json; 1.3.0 (GAP-08): insecure_resources_json

    /// <summary>DG-ON-006: cap on the persisted main text so very large pages cannot bloat storage or analysis memory.</summary>
    private const int MaxMainTextChars = 50_000;

    public const string NonHtmlCode = "NON_HTML";
    public const string EmptyHtmlCode = "EMPTY_HTML";
    public const string ParseErrorCode = "PARSE_ERROR";

    private const int MaxImages = 2000;
    private const int MaxLinks = 5000;
    private const int MaxStructuredDataChars = 20_000;
    private const int MaxInsecureResources = 50;

    /// <summary>GAP-08: &lt;link&gt; rel values the browser actively loads (mixed content). Other rels (alternate, canonical) are only references.</summary>
    private static readonly string[] LoadedLinkRels = { "stylesheet", "preload", "modulepreload", "icon" };

    /// <summary>Response headers that may be persisted/returned. Anything else (cookies, auth, tokens) is dropped.</summary>
    private static readonly string[] AllowedHeaders = { "x-robots-tag", "age", "cf-cache-status", "x-cache" };

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Extracts normalized facts. <paramref name="contentType"/> null is treated as HTML (unknown).</summary>
    public static ExtractedPageFacts Extract(string? html, string pageUrl, string? contentType,
        IReadOnlyDictionary<string, string>? headers)
    {
        if (!string.IsNullOrWhiteSpace(contentType) && !IsHtmlContentType(contentType))
        {
            return new ExtractedPageFacts(ExtractionStatus.Skipped, Version, ErrorCode: NonHtmlCode,
                ErrorMessage: "Response is not HTML.");
        }

        if (string.IsNullOrWhiteSpace(html))
        {
            return new ExtractedPageFacts(ExtractionStatus.Skipped, Version, ErrorCode: EmptyHtmlCode,
                ErrorMessage: "Response body is empty.");
        }

        try
        {
            return Parse(html, pageUrl, contentType, headers);
        }
        catch (Exception)
        {
            // Safe diagnostics only: never the exception text or any fragment of the page.
            return new ExtractedPageFacts(ExtractionStatus.Failed, Version, ErrorCode: ParseErrorCode,
                ErrorMessage: "HTML could not be parsed.");
        }
    }

    private static bool IsHtmlContentType(string contentType) =>
        contentType.Contains("html", StringComparison.OrdinalIgnoreCase);

    private static ExtractedPageFacts Parse(string rawHtml, string pageUrl, string? contentType,
        IReadOnlyDictionary<string, string>? headers)
    {
        var html = CommentRegex().Replace(rawHtml, " ");
        Uri.TryCreate(pageUrl, UriKind.Absolute, out var baseUri);

        // ---- <head> metadata ----
        var title = Clean(TitleRegex().Match(html) is { Success: true } t ? t.Groups[1].Value : null);

        var metas = new List<Dictionary<string, string>>();
        foreach (Match m in MetaRegex().Matches(html)) metas.Add(ParseAttrs(m.Value));

        string? MetaByName(string name) => metas
            .Where(a => a.TryGetValue("name", out var n) && n.Equals(name, StringComparison.OrdinalIgnoreCase))
            .Select(a => a.TryGetValue("content", out var c) ? Clean(c) : null).FirstOrDefault();

        var openGraph = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var social = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var a in metas)
        {
            var key = a.TryGetValue("property", out var p) ? p : a.GetValueOrDefault("name");
            var content = a.TryGetValue("content", out var c) ? Clean(c) : null;
            if (key is null || content is null) continue;
            key = key.Trim().ToLowerInvariant();
            if (key.StartsWith("og:", StringComparison.Ordinal)) openGraph.TryAdd(key, content);
            else if (key.StartsWith("twitter:", StringComparison.Ordinal)) social.TryAdd(key, content);
        }

        string? canonical = null;
        var hreflang = new List<object>();
        var insecure = new List<string>();
        void AddInsecure(string? url)
        {
            if (url is not null && insecure.Count < MaxInsecureResources && url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                && !insecure.Contains(url, StringComparer.Ordinal))
                insecure.Add(url);
        }

        foreach (Match m in LinkTagRegex().Matches(html))
        {
            var a = ParseAttrs(m.Value);
            if (!a.TryGetValue("rel", out var rel) || !a.TryGetValue("href", out var href)) continue;
            var rels = rel.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var resolved = Resolve(baseUri, href);
            if (resolved is null) continue;
            if (rels.Any(r => LoadedLinkRels.Contains(r, StringComparer.OrdinalIgnoreCase))) AddInsecure(resolved);
            if (canonical is null && rels.Contains("canonical", StringComparer.OrdinalIgnoreCase)) canonical = resolved;
            if (rels.Contains("alternate", StringComparer.OrdinalIgnoreCase) && a.TryGetValue("hreflang", out var lang)
                && !string.IsNullOrWhiteSpace(lang))
                hreflang.Add(new { hreflang = lang.Trim(), url = resolved });
        }

        var language = HtmlTagRegex().Match(html) is { Success: true } h && ParseAttrs(h.Value).TryGetValue("lang", out var l)
            ? Clean(l) : null;

        // ---- headings ----
        var headings = new List<object>();
        var order = 0;
        foreach (Match m in HeadingRegex().Matches(html))
        {
            order++;
            headings.Add(new { level = int.Parse(m.Groups[1].Value), text = Clean(StripTags(m.Groups[2].Value)) ?? string.Empty,
                order, position = m.Index });
        }

        // ---- images ----
        var images = new List<object>();
        foreach (Match m in ImgRegex().Matches(html))
        {
            if (images.Count >= MaxImages) break;
            var a = ParseAttrs(m.Value);
            var src = a.GetValueOrDefault("src") ?? a.GetValueOrDefault("data-src");
            var url = string.IsNullOrWhiteSpace(src) ? null : Resolve(baseUri, src) ?? src.Trim();
            images.Add(new
            {
                url,
                alt = a.TryGetValue("alt", out var alt) ? Clean(alt) ?? string.Empty : null,
                altMissing = !a.ContainsKey("alt"),
                width = ToInt(a.GetValueOrDefault("width")),
                height = ToInt(a.GetValueOrDefault("height")),
                loading = a.GetValueOrDefault("loading")?.Trim().ToLowerInvariant()
            });
        }

        // ---- links ----
        var links = new List<object>();
        foreach (Match m in AnchorRegex().Matches(html))
        {
            if (links.Count >= MaxLinks) break;
            var a = ParseAttrs(m.Groups[1].Value);
            if (!a.TryGetValue("href", out var href) || string.IsNullOrWhiteSpace(href)) continue;
            var resolved = Resolve(baseUri, href);
            if (resolved is null) continue; // fragments, mailto:, tel:, javascript: ...
            var rel = a.GetValueOrDefault("rel")?.Trim().ToLowerInvariant() ?? string.Empty;
            var internalLink = baseUri is not null && new Uri(resolved).Host.Equals(baseUri.Host, StringComparison.OrdinalIgnoreCase);
            links.Add(new
            {
                url = resolved,
                text = Clean(StripTags(m.Groups[2].Value)) ?? string.Empty,
                type = internalLink ? "internal" : "external",
                rel,
                nofollow = rel.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains("nofollow")
            });
        }

        // ---- structured data (JSON-LD) ----
        var structured = new List<JsonNode>();
        foreach (Match m in ScriptRegex().Matches(html))
        {
            var a = ParseAttrs(m.Groups[1].Value);
            if (!a.TryGetValue("type", out var type) || !type.Trim().Equals("application/ld+json", StringComparison.OrdinalIgnoreCase)) continue;
            structured.Add(ParseJsonLd(m.Groups[2].Value.Trim()));
        }
        // BE-ON-009: Microdata is added as one node (format "microdata") next to the JSON-LD nodes, so no schema change is needed.
        if (MicrodataExtractor.Extract(html, MaxStructuredDataChars) is { } microdata) structured.Add(microdata);

        // ---- GAP-08: insecure (http://) resources the browser loads; a plain <a href="http://..."> is not mixed content ----
        foreach (Match m in SrcTagRegex().Matches(html))
        {
            if (ParseAttrs(m.Value).TryGetValue("src", out var src) && !string.IsNullOrWhiteSpace(src)) AddInsecure(Resolve(baseUri, src));
        }

        // ---- main content ----
        var mainText = MainText(html);
        var wordCount = CountWords(mainText);

        var respHeaders = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(contentType)) respHeaders["content-type"] = contentType.Trim();
        if (headers is not null)
        {
            foreach (var name in AllowedHeaders)
            {
                var v = headers.FirstOrDefault(kv => kv.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;
                if (!string.IsNullOrWhiteSpace(v)) respHeaders[name] = Truncate(v.Trim(), 500)!;
            }
        }

        var headingsJson = JsonSerializer.Serialize(headings, Json);
        var imagesJson = JsonSerializer.Serialize(images, Json);
        var linksJson = JsonSerializer.Serialize(links, Json);
        var structuredJson = new JsonArray(structured.ToArray()).ToJsonString();
        var openGraphJson = JsonSerializer.Serialize(openGraph, Json);
        var socialJson = JsonSerializer.Serialize(social, Json);
        var hreflangJson = JsonSerializer.Serialize(hreflang, Json);
        var respJson = JsonSerializer.Serialize(respHeaders, Json);

        var metaDescription = Truncate(MetaByName("description"), 4000);
        var robots = Truncate(MetaByName("robots"), 1000);
        var viewport = Truncate(MetaByName("viewport"), 500);
        var xRobots = respHeaders.GetValueOrDefault("x-robots-tag");

        // Fingerprint of the extracted content (not of raw markup) so cosmetic markup changes do not look like content changes.
        var hash = Hash(string.Join('\n', Version, title, metaDescription, canonical, robots, language, wordCount,
            headingsJson, imagesJson, linksJson, structuredJson, mainText));

        return new ExtractedPageFacts(ExtractionStatus.Completed, Version, hash,
            Truncate(title, 2000), metaDescription, canonical, robots, Truncate(xRobots, 1000), Truncate(language, 20), viewport,
            wordCount, headingsJson, imagesJson, linksJson, structuredJson, openGraphJson, socialJson, hreflangJson, respJson,
            MainContentText: Truncate(mainText, MaxMainTextChars), InsecureResourcesJson: JsonSerializer.Serialize(insecure, Json));
    }

    private static JsonNode ParseJsonLd(string raw)
    {
        var node = new JsonObject { ["format"] = "json-ld" };
        try
        {
            var parsed = JsonNode.Parse(raw)!;
            var types = new SortedSet<string>(StringComparer.Ordinal);
            CollectTypes(parsed, types);
            node["valid"] = true;
            node["types"] = new JsonArray(types.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray());
            if (raw.Length <= MaxStructuredDataChars) node["data"] = parsed;
            else node["truncated"] = true;
        }
        catch (Exception)
        {
            node["valid"] = false;
            node["types"] = new JsonArray();
            node["error"] = "Invalid JSON-LD.";
            node["raw"] = Truncate(raw, 500); // BE-ON-009: bounded source snippet kept as evidence (never executed)
        }
        return node;
    }

    private static void CollectTypes(JsonNode? node, ISet<string> types)
    {
        switch (node)
        {
            case JsonObject o:
                foreach (var (k, v) in o)
                {
                    if (k == "@type")
                    {
                        if (v is JsonValue jv && jv.TryGetValue<string>(out var s)) types.Add(s);
                        else if (v is JsonArray arr)
                            foreach (var i in arr) if (i is JsonValue iv && iv.TryGetValue<string>(out var s2)) types.Add(s2);
                    }
                    else CollectTypes(v, types);
                }
                break;
            case JsonArray a:
                foreach (var i in a) CollectTypes(i, types);
                break;
        }
    }

    /// <summary>Visible main text: main/article if present, else body, minus script/style/nav/header/footer/aside. Block-level elements become
    /// separate lines (whitespace collapsed, empty lines dropped) so later analysis can reason about paragraphs; the word count is unaffected.</summary>
    private static string MainText(string html)
    {
        var s = ScriptOrStyleRegex().Replace(html, " ");
        var scope = MainRegex().Match(s) is { Success: true } m ? m.Groups[2].Value
            : BodyRegex().Match(s) is { Success: true } b ? b.Groups[1].Value : s;
        scope = ChromeRegex().Replace(scope, " ");
        scope = BlockBreakRegex().Replace(scope, "\n");
        var text = System.Net.WebUtility.HtmlDecode(TagRegex().Replace(scope, " "));
        var lines = text.Split('\n').Select(l => WhitespaceRegex().Replace(l, " ").Trim()).Where(l => l.Length > 0);
        return string.Join('\n', lines);
    }

    private static int CountWords(string text) => WordRegex().Matches(text).Count;

    private static string? Resolve(Uri? baseUri, string raw)
    {
        raw = System.Net.WebUtility.HtmlDecode(raw).Trim();
        if (raw.Length == 0 || raw.StartsWith('#')) return null;
        Uri? abs;
        if (!(baseUri is not null ? Uri.TryCreate(baseUri, raw, out abs) : Uri.TryCreate(raw, UriKind.Absolute, out abs))) return null;
        if (abs.Scheme is not ("http" or "https")) return null;
        return abs.GetLeftPart(UriPartial.Path) + abs.Query; // drops the fragment
    }

    private static Dictionary<string, string> ParseAttrs(string tag)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in AttrRegex().Matches(tag))
        {
            var v = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Success ? m.Groups[3].Value : m.Groups[4].Value;
            d.TryAdd(m.Groups[1].Value, System.Net.WebUtility.HtmlDecode(v));
        }
        return d;
    }

    private static string? Clean(string? s)
    {
        if (s is null) return null;
        var c = WhitespaceRegex().Replace(System.Net.WebUtility.HtmlDecode(s), " ").Trim();
        return c.Length == 0 ? null : c;
    }

    private static string StripTags(string s) => TagRegex().Replace(s, " ");
    private static string? Truncate(string? s, int max) => s is null || s.Length <= max ? s : s[..max];
    private static int? ToInt(string? s) => int.TryParse(s?.Trim(), out var n) && n >= 0 ? n : null;
    private static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();

    [GeneratedRegex("<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex CommentRegex();
    [GeneratedRegex("<title\\b[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex TitleRegex();
    [GeneratedRegex("<meta\\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex MetaRegex();
    [GeneratedRegex("<link\\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex LinkTagRegex();
    [GeneratedRegex("<html\\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex HtmlTagRegex();
    [GeneratedRegex("<h([1-6])\\b[^>]*>(.*?)</h\\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex HeadingRegex();
    [GeneratedRegex("<img\\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex ImgRegex();
    [GeneratedRegex("<(?:img|script|iframe|frame|audio|video|source|embed|track)\\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex SrcTagRegex();
    [GeneratedRegex("<a\\b([^>]*)>(.*?)</a>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex AnchorRegex();
    [GeneratedRegex("<script\\b([^>]*)>(.*?)</script>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ScriptRegex();
    [GeneratedRegex("<(script|style|noscript)\\b[^>]*>.*?</\\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ScriptOrStyleRegex();
    [GeneratedRegex("<(main|article)\\b[^>]*>(.*?)</\\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex MainRegex();
    [GeneratedRegex("<body\\b[^>]*>(.*?)(?:</body>|$)", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex BodyRegex();
    [GeneratedRegex("<(nav|header|footer|aside)\\b[^>]*>.*?</\\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ChromeRegex();
    [GeneratedRegex("</?(?:p|div|li|ul|ol|tr|td|th|table|section|h[1-6]|blockquote|pre|br|hr|dd|dt|figcaption)\\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockBreakRegex();
    [GeneratedRegex("<[^>]+>")]
    private static partial Regex TagRegex();
    [GeneratedRegex("\\s+")]
    private static partial Regex WhitespaceRegex();
    [GeneratedRegex("[\\p{L}\\p{N}]+(?:['’-][\\p{L}\\p{N}]+)*")]
    private static partial Regex WordRegex();
    [GeneratedRegex("([a-zA-Z_:][-a-zA-Z0-9_:.]*)\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)'|([^\\s\"'>]+))")]
    private static partial Regex AttrRegex();
}
