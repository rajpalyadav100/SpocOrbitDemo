using System.Text.RegularExpressions;
using SpocOrbit.Platform.Application.Crawling;

namespace SpocOrbit.Platform.Application.Fixes.Templates;

// SEO templates (BE-FIX-001). SEO evidence is short free text and the page HTML isn't stored, so these templates use
// only what can be read from the evidence, the page URL and the website — and degrade to guidance (with a lower
// confidence) when the markup they would need isn't available. They never fetch the page.

public abstract class SeoTemplateBase : FixTemplateBase
{
    private static readonly Regex Quoted = new("\"([^\"]*)\"", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex AnyUrl = new(@"https?://[^\s""'<>]+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    protected SeoTemplateBase(string key, string fixType, int baseConfidence, params string[] ruleCodes)
        : base(key, 1, fixType, baseConfidence, ruleCodes) { }

    protected static string? FirstQuoted(string? evidence)
    {
        var m = Quoted.Match(evidence ?? string.Empty);
        return m.Success ? m.Groups[1].Value : null;
    }

    protected static string? FirstUrl(string? evidence)
    {
        var m = AnyUrl.Match(evidence ?? string.Empty);
        return m.Success ? m.Value.TrimEnd('.', ',', ';', ')') : null;
    }

    /// <summary>DG-GAP-06: every http(s) URL in the evidence, in the order written (e.g. the link target, then its final URL).</summary>
    protected static IReadOnlyList<string> AllUrls(string? evidence) =>
        AnyUrl.Matches(evidence ?? string.Empty).Select(m => m.Value.TrimEnd('.', ',', ';', ')')).ToList();

    protected static CodeExampleDto Example(string id, string label, string language, string? before, string after,
        string? notes = null, IReadOnlyList<PlaceholderDto>? placeholders = null, string? selector = null)
    {
        var preparedBefore = before is null ? null : ContentSafetyGuard.PrepareBefore(before, out _);
        var truncated = before is not null && ContentSafetyGuard.StripControl(before).Trim().Length > ContentSafetyGuard.MaxBeforeChars;
        return new CodeExampleDto(id, label, language, preparedBefore, truncated, after, notes, placeholders ?? Array.Empty<PlaceholderDto>(), selector);
    }

    protected static string Encode(string value) => ContentSafetyGuard.EncodeAttribute(value);
}

public sealed class SeoTitleMissingTemplate : SeoTemplateBase
{
    public SeoTitleMissingTemplate() : base("fix.seo.title_missing", FixTypes.ContentChange, 60, "SEO_TITLE_MISSING", "A11Y_DOCUMENT_TITLE") { }

    public override FixDraft Generate(FixContext ctx)
    {
        var draft = new FixDraft(FixType);
        var placeholder = Ph("Main topic of this page", "A short phrase describing this page, e.g. 'Pricing plans'.");
        var suffix = string.IsNullOrWhiteSpace(ctx.WebsiteName) ? string.Empty : " | " + Encode(ctx.WebsiteName.Trim());
        draft.Examples.Add(Example("head", "Add inside <head>", "html", null, $"<title>{placeholder.Token}{suffix}</title>",
            "Aim for about 30-60 characters.", new[] { placeholder }));
        draft.Metadata["titleLength"] = 0;
        draft.Metadata["recommendedLength"] = "30–60";
        return draft;
    }
}

public sealed class SeoTitleLengthTemplate : SeoTemplateBase
{
    public SeoTitleLengthTemplate() : base("fix.seo.title_length", FixTypes.ContentChange, 55, "SEO_TITLE_SHORT", "SEO_TITLE_LONG") { }

    public override FixDraft Generate(FixContext ctx)
    {
        var draft = new FixDraft(FixType);
        var current = FirstQuoted(ctx.Evidence);
        var placeholder = Ph("Rewrite the title to 30–60 characters", "Keep the main topic first.");
        draft.Examples.Add(Example("head", "Replace the title", "html",
            current is null ? null : $"<title>{Encode(current)}</title>", $"<title>{placeholder.Token}</title>",
            "Put the most important words at the front.", new[] { placeholder }));
        if (current is null) draft.EvidencePartial = true;
        else draft.Metadata["titleLength"] = current.Length;
        draft.Metadata["recommendedLength"] = "30–60";
        return draft;
    }
}

public sealed class SeoMetaDescriptionTemplate : SeoTemplateBase
{
    public SeoMetaDescriptionTemplate() : base("fix.seo.meta_description", FixTypes.ContentChange, 55, "SEO_META_DESC_MISSING", "SEO_META_DESC_LENGTH") { }

    public override FixDraft Generate(FixContext ctx)
    {
        var draft = new FixDraft(FixType);
        var current = ctx.RuleCode == "SEO_META_DESC_LENGTH" ? FirstQuoted(ctx.Evidence) : null;
        var placeholder = Ph("Summary of this page, 70–160 characters", "Say what a visitor will find here.");
        draft.Examples.Add(Example("head", "Add inside <head>", "html",
            current is null ? null : $"<meta name=\"description\" content=\"{Encode(current)}\">",
            $"<meta name=\"description\" content=\"{placeholder.Token}\">", null, new[] { placeholder }));
        if (ctx.RuleCode == "SEO_META_DESC_LENGTH" && current is null) draft.EvidencePartial = true;
        draft.Metadata["recommendedLength"] = "70–160";
        return draft;
    }
}

public sealed class SeoH1Template : SeoTemplateBase
{
    public SeoH1Template() : base("fix.seo.h1", FixTypes.ContentChange, 60, "SEO_H1_MISSING", "SEO_H1_MULTIPLE") { }

    public override FixDraft Generate(FixContext ctx)
    {
        var draft = new FixDraft(FixType);
        var multiple = ctx.RuleCode == "SEO_H1_MULTIPLE";
        var placeholder = Ph(multiple ? "Keep one main heading" : "Main heading of this page", "Name the page's main topic.");
        draft.Examples.Add(Example("h1", multiple ? "Keep a single h1" : "Add an h1", "html", null,
            $"<h1>{placeholder.Token}</h1>",
            multiple ? "Change the other h1 elements to h2." : null, new[] { placeholder }));
        draft.EvidencePartial = multiple; // we can't see which headings exist
        return draft;
    }
}

public sealed class SeoCanonicalMissingTemplate : SeoTemplateBase
{
    public SeoCanonicalMissingTemplate() : base("fix.seo.canonical_missing", FixTypes.CodeChange, 90, "SEO_CANONICAL_MISSING") { }

    public override FixDraft Generate(FixContext ctx)
    {
        var draft = new FixDraft(FixType);
        var url = UrlNormalizer.Normalize(ctx.Url) ?? ctx.Url;
        if (!ContentSafetyGuard.IsHttpUrlOnDomain(url, ctx.WebsiteUrl))
        {
            draft.FixType = FixTypes.GuidanceOnly;
            draft.EvidencePartial = true;
            return draft;
        }

        draft.Examples.Add(Example("head", "Add inside <head>", "html", null, $"<link rel=\"canonical\" href=\"{Encode(url)}\">",
            "Use the same address on every variant of this page (with tracking parameters, for example)."));
        draft.ValueDerived = true;
        draft.Metadata["canonicalBefore"] = null;
        draft.Metadata["canonicalAfter"] = url;
        return draft;
    }
}

public sealed class SeoCanonicalInvalidTemplate : SeoTemplateBase
{
    public SeoCanonicalInvalidTemplate() : base("fix.seo.canonical_invalid", FixTypes.CodeChange, 70, "SEO_CANONICAL_MISMATCH") { }

    public override FixDraft Generate(FixContext ctx)
    {
        var draft = new FixDraft(FixType);
        var current = FirstUrl(ctx.Evidence);
        var url = UrlNormalizer.Normalize(ctx.Url) ?? ctx.Url;
        if (!ContentSafetyGuard.IsHttpUrlOnDomain(url, ctx.WebsiteUrl))
        {
            draft.FixType = FixTypes.GuidanceOnly;
            draft.EvidencePartial = true;
            return draft;
        }

        draft.Examples.Add(Example("head", "Point the canonical at this page", "html",
            current is null ? null : $"<link rel=\"canonical\" href=\"{Encode(current)}\">",
            $"<link rel=\"canonical\" href=\"{Encode(url)}\">",
            "Keep the current value if pointing at the other page is intended."));
        draft.ValueDerived = true;
        draft.AssumedValue = true; // a canonical that points elsewhere may be deliberate
        draft.EvidencePartial = current is null;
        draft.Metadata["canonicalBefore"] = current;
        draft.Metadata["canonicalAfter"] = url;
        return draft;
    }
}

public sealed class SeoIndexabilityTemplate : SeoTemplateBase
{
    public SeoIndexabilityTemplate() : base("fix.seo.indexability", FixTypes.ConfigChange, 45, "SEO_NOINDEX") { }

    public override FixDraft Generate(FixContext ctx)
    {
        var draft = new FixDraft(FixType) { MayBeIntentional = true, ServerConfig = true };
        var current = FirstQuoted(ctx.Evidence);
        draft.Examples.Add(Example("meta", "Allow indexing", "html",
            current is null ? null : $"<meta name=\"robots\" content=\"{Encode(current)}\">",
            "<meta name=\"robots\" content=\"index, follow\">",
            "If the block comes from an X-Robots-Tag header or robots.txt, change it there instead."));
        draft.EvidencePartial = current is null;
        return draft;
    }
}

public sealed class SeoRedirectsTemplate : SeoTemplateBase
{
    private static readonly Regex SafePath = new(@"^/[A-Za-z0-9/_\-.~%]*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex SafeTarget = new(@"^[^\s;{}""'<>]+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public SeoRedirectsTemplate() : base("fix.seo.redirects", FixTypes.ConfigChange, 55, "SEO_REDIRECT") { }

    public override FixDraft Generate(FixContext ctx)
    {
        var draft = new FixDraft(FixType) { ServerConfig = true };
        var target = FirstUrl(ctx.Evidence);
        var path = Uri.TryCreate(ctx.Url, UriKind.Absolute, out var uri) ? uri.AbsolutePath : null;

        if (target is null || path is null || !SafePath.IsMatch(path) || !SafeTarget.IsMatch(target)
            || !ContentSafetyGuard.IsHttpUrlOnDomain(target, ctx.WebsiteUrl))
        {
            draft.FixType = FixTypes.GuidanceOnly;
            draft.EvidencePartial = true;
            return draft;
        }

        draft.Examples.Add(Example("nginx", "nginx", "nginx", null, $"location = {path} {{\n  return 301 {target};\n}}"));
        draft.Examples.Add(Example("apache", "Apache (.htaccess)", "apache", null, $"Redirect 301 {path} {target}"));
        draft.Examples.Add(Example("iis", "IIS (web.config)", "iis-xml", null,
            $"<rule name=\"Redirect {Hash8(path)}\" stopProcessing=\"true\">\n" +
            $"  <match url=\"^{Encode(Regex.Escape(path.TrimStart('/')))}$\" />\n" +
            $"  <action type=\"Redirect\" url=\"{Encode(target)}\" redirectType=\"Permanent\" />\n</rule>"));
        draft.ValueDerived = true;
        draft.Metadata["from"] = path;
        draft.Metadata["to"] = target;
        return draft;
    }
}

public sealed class SeoHttpsTemplate : SeoTemplateBase
{
    private static readonly Regex SafeHost = new(@"^[A-Za-z0-9.\-]+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    // GAP-08: TECH-012 / TECH-013 own the HTTPS checks; Generate does not depend on the rule code, so no version bump.
    public SeoHttpsTemplate() : base("fix.seo.https", FixTypes.ConfigChange, 75, "SEO_NOT_HTTPS", "SEO_MIXED_CONTENT", "TECH-012", "TECH-013") { }

    public override FixDraft Generate(FixContext ctx)
    {
        var draft = new FixDraft(FixType) { ServerConfig = true };
        var host = Uri.TryCreate(ctx.WebsiteUrl, UriKind.Absolute, out var site) ? site.Host : null;
        if (host is null || !SafeHost.IsMatch(host))
        {
            draft.FixType = FixTypes.GuidanceOnly;
            draft.EvidencePartial = true;
            return draft;
        }

        draft.Examples.Add(Example("nginx", "nginx", "nginx", null,
            $"server {{\n  listen 80;\n  server_name {host};\n  return 301 https://$host$request_uri;\n}}"));
        draft.Examples.Add(Example("apache", "Apache (.htaccess)", "apache", null,
            "RewriteEngine On\nRewriteCond %{HTTPS} off\nRewriteRule ^ https://%{HTTP_HOST}%{REQUEST_URI} [L,R=301]"));
        draft.Examples.Add(Example("iis", "IIS (web.config)", "iis-xml", null,
            "<rule name=\"HTTP to HTTPS\" stopProcessing=\"true\">\n  <match url=\"(.*)\" />\n" +
            "  <conditions><add input=\"{HTTPS}\" pattern=\"off\" /></conditions>\n" +
            "  <action type=\"Redirect\" url=\"https://{HTTP_HOST}/{R:1}\" redirectType=\"Permanent\" />\n</rule>"));
        draft.Examples.Add(Example("azure", "Azure App Service", "text", null,
            "Settings > Configuration > General settings > HTTPS Only: On"));
        draft.ValueDerived = true;
        draft.Metadata["host"] = host;
        return draft;
    }
}

public sealed class SeoImageAltTemplate : SeoTemplateBase
{
    public SeoImageAltTemplate() : base("fix.seo.image_alt", FixTypes.ContentChange, 55, "SEO_IMG_ALT_MISSING") { }

    public override FixDraft Generate(FixContext ctx)
    {
        var draft = new FixDraft(FixType) { EvidencePartial = true }; // the evidence only counts the images
        var altPlaceholder = Ph("Describe what the image shows", "A short phrase, e.g. 'Team photo at the Pune office'.");
        var srcPlaceholder = Ph("Image URL", "The address of the image you are describing.");
        draft.Examples.Add(Example("generic", "Add alt text to each image", "html", null,
            $"<img src=\"{srcPlaceholder.Token}\" alt=\"{altPlaceholder.Token}\">",
            "Use alt=\"\" for images that are only decorative.", new[] { srcPlaceholder, altPlaceholder }));
        return draft;
    }
}

public sealed class SeoStructuredDataTemplate : SeoTemplateBase
{
    public SeoStructuredDataTemplate() : base("fix.seo.structured_data", FixTypes.GuidanceOnly, 40,
        "SEO_STRUCTURED_DATA_MISSING", "SEO_STRUCTURED_DATA_INVALID",
        // BE-ON-009: structured data rules reuse this guidance-only template (never edits the site; informational rich-result wording stays in the finding).
        "SD-001", "SD-002", "SD-003", "SD-005", "SD-006", "SD-007", "SD-009", "SD-010",
        // DG-GAP-04: the informational SD-004 (unsupported type) and SD-008 (rich-result eligibility) are emitted too; same guidance, no version bump.
        "SD-004", "SD-008") { }

    public override FixDraft Generate(FixContext ctx)
    {
        var draft = new FixDraft(FixType) { EvidencePartial = true };
        var type = Ph("Type, e.g. Organization", "A schema.org type that fits the page.");
        var name = Ph("Name", "The name of the thing this page is about.");
        draft.Examples.Add(Example("jsonld", "JSON-LD skeleton", "json", null,
            $"{{\n  \"@context\": \"https://schema.org\",\n  \"@type\": \"{type.Token}\",\n  \"name\": \"{name.Token}\"\n}}",
            "Wrap it in a script element of type application/ld+json.", new[] { type, name }));
        if (ctx.Evidence is { Length: > 0 } e) draft.Metadata["parserMessage"] = ContentSafetyGuard.StripControl(e).Trim();
        return draft;
    }
}
