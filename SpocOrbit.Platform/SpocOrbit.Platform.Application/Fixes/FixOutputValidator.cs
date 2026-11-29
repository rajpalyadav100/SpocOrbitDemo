using System.Text.Json;
using System.Text.RegularExpressions;

namespace SpocOrbit.Platform.Application.Fixes;

/// <summary>Last line of defence on every generated recommendation (BE-FIX-001 section 6). A failure means the
/// caller falls back to guidance only and audits <c>GenerationRejected</c>.</summary>
public static class FixOutputValidator
{
    public const int MaxAfterChars = 4000;
    public const int MaxTotalBytes = 64 * 1024;

    // Generated fixes are suggestions the user copies; wording must never promise or imply an automatic change.
    private static readonly Regex BannedWording = new(
        @"\b(automatic(ally)?|auto-?fix(es|ed)?|one-click|guaranteed?|will fix)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Returns the name of the first rule the output breaks, or null when it is acceptable.</summary>
    public static string? Validate(string impact, IReadOnlyList<string> steps, IReadOnlyList<CodeExampleDto> examples,
        string? reviewWarning)
    {
        var text = new List<string> { impact };
        text.AddRange(steps);
        if (reviewWarning is not null) text.Add(reviewWarning);

        foreach (var e in examples)
        {
            text.Add(e.Label);
            if (e.Notes is not null) text.Add(e.Notes);
        }

        if (text.Any(t => BannedWording.IsMatch(t))) return "banned_wording";

        foreach (var e in examples)
        {
            if (e.After.Length > MaxAfterChars) return "after_too_long";
            if (ContentSafetyGuard.HasBidiControl(e.After)) return "bidi_control";

            // Anything dangerous in the output (script-capable tags, handlers, script URLs) is rejected even when the
            // template intended it: suggested fixes never introduce executable content.
            if (e.Language == "html" && ContentSafetyGuard.IsUnsafeHtml(e.After, RootTag(e.After))) return "unsafe_html_introduced";

            foreach (var p in e.Placeholders)
            {
                if (!ContentSafetyGuard.IsValidPlaceholder(p.Token)) return "placeholder_syntax";
                if (!e.After.Contains(p.Token, StringComparison.Ordinal)) return "placeholder_missing";
            }
        }

        if (JsonSerializer.SerializeToUtf8Bytes(examples).Length > MaxTotalBytes) return "recommendation_too_large";
        return null;
    }

    // Only elements a template legitimately targets may keep their own tag (a frame, for the frame title fix);
    // any other root, including script, is judged like the rest of the markup.
    private static string? RootTag(string html) =>
        HtmlSnippetEditor.TagName(html) is "iframe" or "frame" or "object" ? HtmlSnippetEditor.TagName(html) : null;
}
