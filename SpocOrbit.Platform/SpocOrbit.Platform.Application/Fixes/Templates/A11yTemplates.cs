using System.Globalization;
using System.Text.RegularExpressions;

namespace SpocOrbit.Platform.Application.Fixes.Templates;

// Accessibility templates (BE-FIX-001). Each changes one attribute of the element axe reported, through
// HtmlSnippetEditor, and uses [placeholders] for wording only a person can write.

public sealed class A11yImageAltTemplate : FixTemplateBase
{
    public A11yImageAltTemplate() : base("fix.a11y.image_alt", 1, FixTypes.ContentChange, 60,
        "A11Y_IMAGE_ALT", "A11Y_INPUT_IMAGE_ALT", "A11Y_AREA_ALT", "A11Y_OBJECT_ALT") { }

    public override FixDraft Generate(FixContext ctx) =>
        BuildElementDraft(ctx, "html", tag => tag == "object", (_, html, tag) =>
        {
            var placeholder = Ph("Describe what the image shows", "For a payment logo, the card name, e.g. 'Visa'.");
            var after = tag switch
            {
                "img" or "input" or "area" => HtmlSnippetEditor.SetAttribute(html, "alt", placeholder.Token),
                "object" => HtmlSnippetEditor.SetAttribute(html, "aria-label", placeholder.Token),
                _ => null
            };
            return after is null
                ? null
                : new ElementOutcome(after, "If the image is decorative, use alt=\"\" instead.", new[] { placeholder });
        });
}

public sealed class A11yFormLabelTemplate : FixTemplateBase
{
    public A11yFormLabelTemplate() : base("fix.a11y.form_label", 1, FixTypes.CodeChange, 70, "A11Y_FORM_LABEL", "A11Y_SELECT_NAME") { }

    public override FixDraft Generate(FixContext ctx) =>
        BuildElementDraft(ctx, "html", null, (element, html, tag) =>
        {
            if (tag is not ("input" or "select" or "textarea")) return null;

            var placeholder = Ph("Field name", "What a person should enter here, e.g. 'Email address'.");
            var id = HtmlSnippetEditor.GetAttribute(html, "id");
            var field = html;
            if (string.IsNullOrWhiteSpace(id))
            {
                // Stable id from facts, never random.
                id = "f-" + Hash8((element.LastSelector ?? html) + "|" + ctx.Fingerprint);
                field = HtmlSnippetEditor.SetAttribute(html, "id", id);
                if (field is null) return null;
            }

            var label = $"<label for=\"{ContentSafetyGuard.EncodeAttribute(id)}\">{placeholder.Token}</label>";
            return new ElementOutcome(label + "\n" + field, "Place the label next to the field it describes.", new[] { placeholder });
        });
}

public sealed class A11yButtonNameTemplate : FixTemplateBase
{
    public A11yButtonNameTemplate() : base("fix.a11y.button_name", 1, FixTypes.ContentChange, 65, "A11Y_BUTTON_NAME") { }

    public override FixDraft Generate(FixContext ctx) =>
        BuildElementDraft(ctx, "html", null, (_, html, tag) =>
        {
            if (tag is not ("button" or "input")) return null;

            var placeholder = Ph("What the button does", "e.g. 'Close dialog' or 'Add to basket'.");
            var after = HtmlSnippetEditor.SetAttribute(html, "aria-label", placeholder.Token);
            return after is null
                ? null
                : new ElementOutcome(after, "If the button can show visible text, that is better than a hidden label.", new[] { placeholder });
        });
}

public sealed class A11yLinkNameTemplate : FixTemplateBase
{
    public A11yLinkNameTemplate() : base("fix.a11y.link_name", 1, FixTypes.ContentChange, 65, "A11Y_LINK_NAME") { }

    public override FixDraft Generate(FixContext ctx) =>
        BuildElementDraft(ctx, "html", null, (_, html, tag) =>
        {
            if (tag != "a") return null;

            var placeholder = Ph("Where this link goes", "e.g. 'View your order history'.");
            var after = HtmlSnippetEditor.SetAttribute(html, "aria-label", placeholder.Token);
            return after is null
                ? null
                : new ElementOutcome(after, "For an image link, you can put the description in the image's alt text instead.", new[] { placeholder });
        });
}

public sealed class A11yHtmlLangTemplate : FixTemplateBase
{
    public A11yHtmlLangTemplate() : base("fix.a11y.html_lang", 1, FixTypes.CodeChange, 75, "A11Y_HTML_LANG_MISSING", "A11Y_HTML_LANG_INVALID") { }

    public override FixDraft Generate(FixContext ctx) =>
        BuildElementDraft(ctx, "html", null, (_, html, tag) =>
        {
            if (tag != "html") return null;

            // The page language isn't part of the evidence, so "en" is an assumption the person must confirm.
            const string lang = "en";
            if (!ContentSafetyGuard.IsValidLang(lang)) return null;

            var after = HtmlSnippetEditor.SetAttribute(html, "lang", lang);
            return after is null
                ? null
                : new ElementOutcome(after, "Use the language the page is actually written in, for example fr or de.",
                    Array.Empty<PlaceholderDto>(), AssumedValue: true);
        });
}

public sealed class A11yFrameTitleTemplate : FixTemplateBase
{
    public A11yFrameTitleTemplate() : base("fix.a11y.frame_title", 1, FixTypes.ContentChange, 65, "A11Y_FRAME_TITLE") { }

    public override FixDraft Generate(FixContext ctx) =>
        BuildElementDraft(ctx, "html", tag => tag is "iframe" or "frame", (_, html, tag) =>
        {
            if (tag is not ("iframe" or "frame")) return null;

            var placeholder = Ph("Purpose of this frame", "e.g. 'Store locator map'.");
            var after = HtmlSnippetEditor.SetAttribute(html, "title", placeholder.Token);
            return after is null ? null : new ElementOutcome(after, null, new[] { placeholder });
        });
}

public sealed class A11yMetaViewportTemplate : FixTemplateBase
{
    private static readonly Regex NumberPart = new(@"^[0-9]+(\.[0-9]+)?$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public A11yMetaViewportTemplate() : base("fix.a11y.meta_viewport", 1, FixTypes.CodeChange, 90, "A11Y_VIEWPORT_ZOOM_DISABLED") { }

    public override FixDraft Generate(FixContext ctx) =>
        BuildElementDraft(ctx, "html", null, (_, html, tag) =>
        {
            if (tag != "meta") return null;
            var content = HtmlSnippetEditor.GetAttribute(html, "content");
            if (string.IsNullOrWhiteSpace(content)) return null;

            var kept = new List<string>();
            var removed = new List<string>();
            foreach (var part in content.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (BlocksZoom(part)) removed.Add(part);
                else kept.Add(part);
            }

            if (removed.Count == 0) return null;

            var after = HtmlSnippetEditor.SetAttribute(html, "content", string.Join(", ", kept));
            return after is null
                ? null
                : new ElementOutcome(after, "Zooming should stay available to everyone.", Array.Empty<PlaceholderDto>(),
                    ValueDerived: true, Metadata: new Dictionary<string, object?> { ["removed"] = removed });
        });

    private static bool BlocksZoom(string part)
    {
        var pieces = part.Split('=', 2, StringSplitOptions.TrimEntries);
        if (pieces.Length != 2) return false;

        var name = pieces[0].ToLowerInvariant();
        var value = pieces[1].ToLowerInvariant();
        if (name == "user-scalable") return value is "no" or "0";
        return name == "maximum-scale" && NumberPart.IsMatch(value)
            && double.Parse(value, CultureInfo.InvariantCulture) < 2;
    }
}

public sealed class A11yAriaAttrsTemplate : FixTemplateBase
{
    private static readonly Regex AriaName = new(@"\baria-[a-z]+\b", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public A11yAriaAttrsTemplate() : base("fix.a11y.aria_attrs", 1, FixTypes.CodeChange, 55,
        "A11Y_ARIA_REQUIRED_ATTR", "A11Y_ARIA_ATTR_VALUE_INVALID") { }

    public override FixDraft Generate(FixContext ctx) =>
        BuildElementDraft(ctx, "html", null, (element, html, _) =>
        {
            var names = AriaName.Matches(element.FailureSummary ?? string.Empty).Select(m => m.Value).Distinct().Take(5).ToList();
            if (names.Count == 0) return null;

            var after = html;
            var placeholders = new List<PlaceholderDto>();
            foreach (var name in names)
            {
                var placeholder = Ph($"Valid value for {name}", "See the linked guidance for the allowed values.");
                after = HtmlSnippetEditor.SetAttribute(after, name, placeholder.Token);
                if (after is null) return null;
                placeholders.Add(placeholder);
            }

            return new ElementOutcome(after, "Prefer a native HTML element when one does the same job.", placeholders,
                Metadata: new Dictionary<string, object?> { ["attributes"] = names });
        });
}

public sealed class A11yColorContrastTemplate : FixTemplateBase
{
    private static readonly Regex Foreground = new(@"foreground color:\s*(#[0-9a-fA-F]{6})", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex Background = new(@"background color:\s*(#[0-9a-fA-F]{6})", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex Required = new(@"Expected contrast ratio of\s*([0-9]+(\.[0-9]+)?):1", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex FontSize = new(@"font size:\s*[0-9.]+pt\s*\(([0-9.]+px)\)", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public A11yColorContrastTemplate() : base("fix.a11y.color_contrast", 1, FixTypes.CodeChange, 60, "A11Y_COLOR_CONTRAST") { }

    public override FixDraft Generate(FixContext ctx) =>
        BuildElementDraft(ctx, "css", null, (element, html, _) =>
        {
            var summary = element.FailureSummary ?? string.Empty;
            var fg = Foreground.Match(summary);
            var bg = Background.Match(summary);
            var req = Required.Match(summary);
            var selector = element.LastSelector;
            if (!fg.Success || !bg.Success || !req.Success || selector is null || !ContentSafetyGuard.IsSafeCssSelector(selector))
                return null;

            var required = double.Parse(req.Groups[1].Value, CultureInfo.InvariantCulture);
            if (!ColorMath.TryParseHex(fg.Groups[1].Value, out var fgRgb) || !ColorMath.TryParseHex(bg.Groups[1].Value, out var bgRgb)) return null;
            if (!ColorMath.TrySuggestForeground(fg.Groups[1].Value.ToLowerInvariant(), bg.Groups[1].Value.ToLowerInvariant(), required,
                    out var suggested, out var achieved)) return null;

            var before = $"{selector} {{\n  color: {fg.Groups[1].Value.ToLowerInvariant()};\n}}";
            var after = $"{selector} {{\n  color: {suggested};\n}}";

            var metadata = new Dictionary<string, object?>
            {
                ["foreground"] = fg.Groups[1].Value.ToLowerInvariant(),
                ["background"] = bg.Groups[1].Value.ToLowerInvariant(),
                ["contrastBefore"] = Math.Round(ColorMath.Contrast(fgRgb, bgRgb), 2),
                ["requiredRatio"] = required,
                ["suggestedForeground"] = suggested,
                ["contrastAfter"] = achieved
            };
            var size = FontSize.Match(summary);
            if (size.Success) metadata["fontSize"] = size.Groups[1].Value;

            // The colour is computed, but changing it is a design decision, so a person should confirm it.
            return new ElementOutcome(after, "Check the new colour with your designer before using it.", Array.Empty<PlaceholderDto>(),
                AssumedValue: true, Before: before, Metadata: metadata);
        });
}
