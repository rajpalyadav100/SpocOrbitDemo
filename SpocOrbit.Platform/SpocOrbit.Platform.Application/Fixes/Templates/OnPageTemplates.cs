namespace SpocOrbit.Platform.Application.Fixes.Templates;

// DG-GAP-06: snippet fixes for the On-Page Links and Images rules (DG-ON-007). SEO findings store only the free-text evidence written by
// the rules in Seo/Links/LinkImageRules.cs (no page HTML), so these templates read the URLs and values from that text and show the
// smallest tag that carries the change. Anything they cannot read safely degrades to guidance only. They never fetch the page.

/// <summary>IMG-001: add (or replace) the alt text of the image named in the evidence.</summary>
public sealed class OnPageImageAltTemplate : SeoTemplateBase
{
    public OnPageImageAltTemplate() : base("fix.seo.img_alt", FixTypes.ContentChange, 55, "IMG-001") { }

    /// <inheritdoc />
    public override FixDraft Generate(FixContext ctx)
    {
        var draft = new FixDraft(FixType);
        var evidence = ContentSafetyGuard.StripControl(ctx.Evidence ?? string.Empty);
        var src = FirstUrl(evidence);
        if (src is null || !OnPageTemplateHelpers.IsHttpUrl(src))
        {
            draft.FixType = FixTypes.GuidanceOnly;
            draft.EvidencePartial = true;
            return draft;
        }

        var currentAlt = FirstQuoted(evidence);
        var alt = Ph("Describe what the image shows", "A short phrase, e.g. 'Team photo at the Pune office'.");
        var before = currentAlt is null ? $"<img src=\"{Encode(src)}\">" : $"<img src=\"{Encode(src)}\" alt=\"{Encode(currentAlt)}\">";
        draft.Examples.Add(Example("img", "Add descriptive alt text", "html", before,
            $"<img src=\"{Encode(src)}\" alt=\"{alt.Token}\">",
            "Change only the alt attribute and keep the image's other attributes. Use alt=\"\" for images that are only decorative.",
            new[] { alt }));
        draft.Metadata["imageUrl"] = src;
        draft.Metadata["altBefore"] = currentAlt;
        return draft;
    }
}

/// <summary>IMG-004: add the missing width and/or height attributes to the image named in the evidence.</summary>
public sealed class OnPageImageDimensionsTemplate : SeoTemplateBase
{
    public OnPageImageDimensionsTemplate() : base("fix.seo.img_dimensions", FixTypes.CodeChange, 60, "IMG-004") { }

    /// <inheritdoc />
    public override FixDraft Generate(FixContext ctx)
    {
        var draft = new FixDraft(FixType);
        var evidence = ContentSafetyGuard.StripControl(ctx.Evidence ?? string.Empty);
        var src = FirstUrl(evidence);
        if (src is null || !OnPageTemplateHelpers.IsHttpUrl(src))
        {
            draft.FixType = FixTypes.GuidanceOnly;
            draft.EvidencePartial = true;
            return draft;
        }

        // Evidence wording (MissingWidthHeightRule): "has no width or height attribute." / "has no width attribute." / "has no height attribute."
        var both = evidence.Contains("no width or height", StringComparison.Ordinal);
        var missingWidth = both || evidence.Contains("no width attribute", StringComparison.Ordinal);
        var missingHeight = both || evidence.Contains("no height attribute", StringComparison.Ordinal);
        if (!missingWidth && !missingHeight)
        {
            missingWidth = missingHeight = true;
            draft.EvidencePartial = true;
        }

        var placeholders = new List<PlaceholderDto>();
        var after = $"<img src=\"{Encode(src)}\"";
        if (missingWidth)
        {
            var width = Ph("Displayed width in px", "The width the image is shown at, e.g. 640.");
            placeholders.Add(width);
            after += $" width=\"{width.Token}\"";
        }

        if (missingHeight)
        {
            var height = Ph("Displayed height in px", "The height the image is shown at, e.g. 480.");
            placeholders.Add(height);
            after += $" height=\"{height.Token}\"";
        }

        draft.Examples.Add(Example("img", "Add width and height", "html", $"<img src=\"{Encode(src)}\">", after + ">",
            "Keep the image's other attributes. Use the same aspect ratio as the image file; CSS height: auto keeps it responsive.",
            placeholders));
        draft.Metadata["imageUrl"] = src;
        draft.Metadata["missingWidth"] = missingWidth;
        draft.Metadata["missingHeight"] = missingHeight;
        return draft;
    }
}

/// <summary>LINK-001, LINK-002, LINK-005, LINK-006: point the internal link at the right address. The replacement is the final URL
/// (LINK-002/005) or the canonical URL (LINK-006) read from the evidence; a broken link (LINK-001) gets a placeholder.</summary>
public sealed class OnPageLinkTargetTemplate : SeoTemplateBase
{
    public const string BrokenLinkRuleCode = "LINK-001";

    public OnPageLinkTargetTemplate() : base("fix.seo.link_target", FixTypes.ContentChange, 70, BrokenLinkRuleCode, "LINK-002", "LINK-005", "LINK-006") { }

    /// <inheritdoc />
    public override FixDraft Generate(FixContext ctx)
    {
        var draft = new FixDraft(FixType);
        var urls = AllUrls(ContentSafetyGuard.StripControl(ctx.Evidence ?? string.Empty));
        var current = urls.Count > 0 ? urls[0] : null;
        if (current is null || !ContentSafetyGuard.IsHttpUrlOnDomain(current, ctx.WebsiteUrl))
        {
            draft.FixType = FixTypes.GuidanceOnly;
            draft.EvidencePartial = true;
            return draft;
        }

        var before = $"<a href=\"{Encode(current)}\">";
        if (ctx.RuleCode == BrokenLinkRuleCode)
        {
            var target = Ph("URL of a working, relevant page", "An internal page that covers what the link promised.");
            draft.Examples.Add(Example("a", "Point the link at a working page", "html", before, $"<a href=\"{target.Token}\">",
                "Change only the href and keep the link text. If no page fits, remove the link or add a 301 redirect from the old address.",
                new[] { target }));
            draft.Metadata["hrefBefore"] = current;
            return draft;
        }

        // LINK-005 may report "its destination" when the final URL is unknown: nothing safe to suggest.
        var replacement = urls.Count > 1 ? urls[1] : null;
        if (replacement is null || !ContentSafetyGuard.IsHttpUrlOnDomain(replacement, ctx.WebsiteUrl))
        {
            draft.FixType = FixTypes.GuidanceOnly;
            draft.EvidencePartial = true;
            return draft;
        }

        draft.Examples.Add(Example("a", ctx.RuleCode == "LINK-006" ? "Link to the canonical address" : "Link straight to the final address", "html", before, $"<a href=\"{Encode(replacement)}\">",
            "Change only the href and keep the link text. Update every link that uses the old address."));
        draft.ValueDerived = true;
        draft.Metadata["hrefBefore"] = current;
        draft.Metadata["hrefAfter"] = replacement;
        return draft;
    }
}

internal static class OnPageTemplateHelpers
{
    /// <summary>Absolute http(s) URL. Image sources may live on a CDN, so (unlike links) they are not tied to the site's domain;
    /// the template only echoes the image's own address back.</summary>
    internal static bool IsHttpUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
