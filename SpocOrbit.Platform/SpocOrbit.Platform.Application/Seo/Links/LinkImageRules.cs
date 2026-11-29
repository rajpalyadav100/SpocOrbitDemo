using System.Globalization;
using System.Text.RegularExpressions;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Links;

// DG-ON-007: LINK-001..LINK-006 and IMG-001..IMG-004. IMG-005 and IMG-006 have no approved definition in the rule catalog yet, so they are intentionally
// not implemented here (rule meanings and codes are never invented). Link rules only act on links whose validation Checked them, so a timeout or network
// failure is never reported as a broken link. Orphan results are candidates and carry crawl-coverage evidence. Thresholds come from LinksImagesOptions.

/// <summary>Static rule definitions. Code-defined and versioned: a change to a definition bumps <see cref="Version"/>.</summary>
public static class LinkImageRuleCatalog
{
    public const string Version = "1.0.0";
    public const string LinkIssueKind = "Link";
    public const string ImageIssueKind = "Image";
    public const string InternalLinks = "Internal Links";
    public const string Images = "Images";

    public static IReadOnlyList<LinkImageRuleDefinition> Definitions { get; } = new[]
    {
        Link("LINK-001", "Broken Internal Link", SeoSeverity.Error,
            "Pages contain internal links that return a 4xx/5xx status code (for example 404 Not Found).",
            "Update the broken link to a relevant, working page, remove it, or set up a 301 redirect to the most relevant page."),
        Link("LINK-002", "Redirecting Internal Link", SeoSeverity.Warning,
            "Pages contain internal links that redirect to another URL.",
            "Update the internal link to point directly to the final destination URL."),
        Link("LINK-003", "Orphan Page (Candidate)", SeoSeverity.Warning,
            "Pages with no detected incoming internal links. A candidate only: pages outside the crawl, or links added by scripts, may still link to the page.",
            "Add relevant internal links to this page from related pages, or confirm it should not be reachable."),
        Link("LINK-004", "Low Internal Links", SeoSeverity.Info,
            "Pages with fewer incoming internal links than the configured threshold.",
            "Add more relevant internal links to the page from related content."),
        Link("LINK-005", "Excessive Redirect Chain", SeoSeverity.Warning,
            "Internal links whose redirect chain has more hops than the configured limit.",
            "Simplify the redirect chain to a single redirect and update the link to the final URL."),
        Link("LINK-006", "Non-Canonical Internal Link", SeoSeverity.Info,
            "Internal links pointing to a URL variant whose canonical URL is a different page.",
            "Update the internal link to the canonical URL."),
        Image("IMG-001", "Missing Alt Attribute", SeoSeverity.Error,
            "Images with no alt attribute, or an alt text that is not descriptive. An intentionally empty alt on a decorative image is not reported.",
            "Add a short, descriptive alt attribute. Use an empty alt only for purely decorative images."),
        Image("IMG-002", "Large Image Payload", SeoSeverity.Warning,
            "Images larger than the configured payload guidance.",
            "Compress the image or serve a modern format to reduce its file size."),
        Image("IMG-003", "Non-Optimal Dimensions", SeoSeverity.Warning,
            "Images whose natural dimensions are much larger than the dimensions they are displayed at.",
            "Serve appropriately sized images (for example with srcset) instead of scaling large images down in the browser."),
        Image("IMG-004", "Missing Width/Height", SeoSeverity.Info,
            "Images without width and height attributes can cause layout shifts while loading.",
            "Add width and height attributes that match the displayed size.")
    };

    public static LinkImageRuleDefinition? Find(string ruleCode) =>
        Definitions.FirstOrDefault(d => d.RuleCode.Equals(ruleCode, StringComparison.OrdinalIgnoreCase));

    private static LinkImageRuleDefinition Link(string code, string name, SeoSeverity severity, string description, string recommendation) =>
        new(code, name, LinkIssueKind, InternalLinks, SeoCategory.Links, severity, Version, description, recommendation);

    private static LinkImageRuleDefinition Image(string code, string name, SeoSeverity severity, string description, string recommendation) =>
        new(code, name, ImageIssueKind, Images, SeoCategory.Media, severity, Version, description, recommendation);
}

internal static class LinkImageRuleHelpers
{
    internal static bool Confirmed(LinkRecord l) => l.LinkType == LinkTypes.Internal && l.CheckStatus == LinkCheckStatuses.Checked;

    internal static LinkImageFinding LinkHit(LinkRecord l, string evidence) =>
        new(l.SourcePageId, l.SourceUrl, evidence, l.TargetUrl, l.TargetUrl, l.HttpStatus, l.FinalUrl, l.Hops);

    internal static LinkImageFinding ImageHit(ImageRecord i, string evidence) =>
        new(i.PageId, i.PageUrl, evidence, i.ImageUrl, null, i.HttpStatus, null, null, i.ImageUrl);

    internal static string Pct(double value) => value.ToString("0.#", CultureInfo.InvariantCulture) + "%";
}

/// <summary>LINK-001: an internal link whose validation Checked it and returned HTTP 4xx/5xx.</summary>
public sealed class BrokenInternalLinkRule : ILinkImageRule
{
    public string RuleCode => "LINK-001";

    public IEnumerable<LinkImageFinding> Evaluate(LinkImageAuditContext audit) =>
        audit.InternalLinks
            .Where(l => LinkImageRuleHelpers.Confirmed(l) && l.IsBroken == true && l.HttpStatus is not null)
            .Select(l => LinkImageRuleHelpers.LinkHit(l, $"Links to {l.TargetUrl}, which returns HTTP {l.HttpStatus}."));
}

/// <summary>LINK-002: an internal link that redirects (original and final URL, status and hop count recorded).</summary>
public sealed class RedirectingInternalLinkRule : ILinkImageRule
{
    public string RuleCode => "LINK-002";

    public IEnumerable<LinkImageFinding> Evaluate(LinkImageAuditContext audit) =>
        audit.InternalLinks
            .Where(l => LinkImageRuleHelpers.Confirmed(l) && l.IsBroken != true && l.Hops is >= 1 && !string.IsNullOrWhiteSpace(l.FinalUrl))
            .Select(l => LinkImageRuleHelpers.LinkHit(l,
                $"Links to {l.TargetUrl}, which redirects to {l.FinalUrl} ({l.Hops} hop(s){(l.Hops > 1 ? ", a redirect chain" : string.Empty)}). Update the link to the final URL."));
}

/// <summary>LINK-003: a successfully fetched page with no detected incoming internal link. A candidate: the evidence states the crawl coverage.</summary>
public sealed class OrphanPageCandidateRule : ILinkImageRule
{
    public string RuleCode => "LINK-003";

    public IEnumerable<LinkImageFinding> Evaluate(LinkImageAuditContext audit)
    {
        if (!audit.LinkDataAvailable) yield break; // no extracted links at all: nothing can be said about incoming links

        foreach (var p in audit.Evaluable)
        {
            if (LinkImageAuditContext.IsHomepage(p) || audit.IncomingCount(p.CrawlPageId) > 0) continue;
            yield return new LinkImageFinding(p.CrawlPageId, p.Url,
                $"Orphan page candidate: no incoming internal links were detected. Crawl coverage: links were extracted from {audit.PagesExtracted} of {audit.PagesDiscovered} " +
                $"discovered pages ({LinkImageRuleHelpers.Pct(audit.CoveragePercent)}). Discovered via {p.DiscoverySource ?? "unknown"}. " +
                "Pages that were not crawled may still link here.", string.Empty);
        }
    }
}

/// <summary>LINK-004: a page with at least one but fewer incoming internal-linking pages than the configured threshold (zero is LINK-003).</summary>
public sealed class LowInternalLinksRule : ILinkImageRule
{
    public string RuleCode => "LINK-004";

    public IEnumerable<LinkImageFinding> Evaluate(LinkImageAuditContext audit)
    {
        if (!audit.LinkDataAvailable) yield break;

        var threshold = audit.Options.LowIncomingLinkThreshold;
        foreach (var p in audit.Evaluable)
        {
            var incoming = audit.IncomingCount(p.CrawlPageId);
            if (LinkImageAuditContext.IsHomepage(p) || incoming == 0 || incoming >= threshold) continue;
            yield return new LinkImageFinding(p.CrawlPageId, p.Url,
                $"Only {incoming} internal page(s) link to this page (threshold: at least {threshold}).", string.Empty);
        }
    }
}

/// <summary>LINK-005: an internal link whose redirect chain is longer than the configured limit.</summary>
public sealed class ExcessiveRedirectChainRule : ILinkImageRule
{
    public string RuleCode => "LINK-005";

    public IEnumerable<LinkImageFinding> Evaluate(LinkImageAuditContext audit)
    {
        var limit = audit.Options.ExcessiveRedirectHops;
        return audit.InternalLinks
            .Where(l => LinkImageRuleHelpers.Confirmed(l) && l.IsBroken != true && l.Hops is { } h && h > limit)
            .Select(l => LinkImageRuleHelpers.LinkHit(l,
                $"Links to {l.TargetUrl}, which reaches {l.FinalUrl ?? "its destination"} after {l.Hops} redirect hop(s) (limit: {limit})."));
    }
}

/// <summary>LINK-006: an internal link to a crawled page whose canonical URL is a different URL.</summary>
public sealed class NonCanonicalInternalLinkRule : ILinkImageRule
{
    public string RuleCode => "LINK-006";

    public IEnumerable<LinkImageFinding> Evaluate(LinkImageAuditContext audit)
    {
        foreach (var l in audit.InternalLinks)
        {
            if (l.TargetPageId is not { } id || !audit.PageById.TryGetValue(id, out var target)) continue;
            var canonical = UrlNormalizer.Normalize(target.CanonicalUrl);
            if (canonical is null || id == l.SourcePageId) continue;
            if (string.Equals(canonical, UrlNormalizer.Normalize(target.Url), StringComparison.Ordinal)) continue;
            yield return LinkImageRuleHelpers.LinkHit(l, $"Links to {l.TargetUrl}, whose canonical URL is {target.CanonicalUrl}.");
        }
    }
}

/// <summary>IMG-001: a missing alt attribute, or a non-descriptive alt text. An empty alt (decorative image) is intentional and never reported.</summary>
public sealed class MissingAltAttributeRule : ILinkImageRule
{
    private static readonly Regex FileName = new(@"\.(jpe?g|png|gif|webp|svg|avif|bmp)$|^(img|dsc|image)[-_ ]?\d+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    public string RuleCode => "IMG-001";

    public IEnumerable<LinkImageFinding> Evaluate(LinkImageAuditContext audit)
    {
        var generic = new HashSet<string>(audit.Options.GenericAltTexts, StringComparer.OrdinalIgnoreCase);
        foreach (var i in audit.Images)
        {
            if (i.AltText is null)
            {
                yield return LinkImageRuleHelpers.ImageHit(i, $"Image {i.ImageUrl} has no alt attribute.");
            }
            else if (i.AltText.Length > 0 && !i.IsDecorativeCandidate && (generic.Contains(i.AltText.Trim()) || FileName.IsMatch(i.AltText.Trim())))
            {
                yield return LinkImageRuleHelpers.ImageHit(i, $"Image {i.ImageUrl} has a non-descriptive alt text: \"{i.AltText.Trim()}\".");
            }
        }
    }
}

/// <summary>IMG-002: a validated image whose size is above the configured payload guidance.</summary>
public sealed class LargeImagePayloadRule : ILinkImageRule
{
    public string RuleCode => "IMG-002";

    public IEnumerable<LinkImageFinding> Evaluate(LinkImageAuditContext audit)
    {
        var limit = audit.Options.LargeImageBytes;
        return audit.Images
            .Where(i => i.FileSizeBytes is { } size && size > limit)
            .Select(i => LinkImageRuleHelpers.ImageHit(i,
                $"Image {i.ImageUrl} is {(i.FileSizeBytes!.Value / 1024.0).ToString("0.#", CultureInfo.InvariantCulture)} KB (guidance: {(limit / 1024.0).ToString("0.#", CultureInfo.InvariantCulture)} KB)."));
    }
}

/// <summary>IMG-003: natural dimensions much larger than the displayed width/height attributes. Needs both values; nothing is reported otherwise.</summary>
public sealed class NonOptimalDimensionsRule : ILinkImageRule
{
    public string RuleCode => "IMG-003";

    public IEnumerable<LinkImageFinding> Evaluate(LinkImageAuditContext audit)
    {
        var ratio = audit.Options.OversizedDimensionRatio;
        foreach (var i in audit.Images)
        {
            if (i.NaturalWidth is not { } nw || i.NaturalHeight is not { } nh || i.WidthAttribute is not { } w || i.HeightAttribute is not { } h || w <= 0 || h <= 0) continue;
            if (nw > w * ratio || nh > h * ratio)
            {
                yield return LinkImageRuleHelpers.ImageHit(i, $"Image {i.ImageUrl} is {nw}x{nh} but displayed at {w}x{h}.");
            }
        }
    }
}

/// <summary>IMG-004: an image without a width or height attribute.</summary>
public sealed class MissingWidthHeightRule : ILinkImageRule
{
    public string RuleCode => "IMG-004";

    public IEnumerable<LinkImageFinding> Evaluate(LinkImageAuditContext audit) =>
        audit.Images
            .Where(i => i.WidthAttribute is null || i.HeightAttribute is null)
            .Select(i => LinkImageRuleHelpers.ImageHit(i, $"Image {i.ImageUrl} has no {(i.WidthAttribute is null && i.HeightAttribute is null ? "width or height" : i.WidthAttribute is null ? "width" : "height")} attribute."));
}
