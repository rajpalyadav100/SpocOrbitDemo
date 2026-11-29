using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Accessibility;

/// <summary>Maps axe-core's rule IDs onto SpocOrbit's platform rule codes and severities.
/// Curated names for the most common/impactful axe rules; anything not explicitly listed still
/// gets a valid, stable platform code so no finding is ever dropped.</summary>
public static class AxeRuleMap
{
    // A curated subset of axe-core's ~100 rules — the ones users hit most often.
    // See https://dequeuniversity.com/rules/axe/4.x for the full catalogue.
    private static readonly IReadOnlyDictionary<string, string> KnownRules = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["image-alt"] = "A11Y_IMAGE_ALT",
        ["area-alt"] = "A11Y_AREA_ALT",
        ["color-contrast"] = "A11Y_COLOR_CONTRAST",
        ["label"] = "A11Y_FORM_LABEL",
        ["link-name"] = "A11Y_LINK_NAME",
        ["button-name"] = "A11Y_BUTTON_NAME",
        ["document-title"] = "A11Y_DOCUMENT_TITLE",
        ["html-has-lang"] = "A11Y_HTML_LANG_MISSING",
        ["html-lang-valid"] = "A11Y_HTML_LANG_INVALID",
        ["frame-title"] = "A11Y_FRAME_TITLE",
        ["aria-allowed-attr"] = "A11Y_ARIA_ALLOWED_ATTR",
        ["aria-required-attr"] = "A11Y_ARIA_REQUIRED_ATTR",
        ["aria-roles"] = "A11Y_ARIA_ROLE_INVALID",
        ["aria-valid-attr"] = "A11Y_ARIA_ATTR_INVALID",
        ["aria-valid-attr-value"] = "A11Y_ARIA_ATTR_VALUE_INVALID",
        ["aria-hidden-focus"] = "A11Y_ARIA_HIDDEN_FOCUSABLE",
        ["duplicate-id"] = "A11Y_DUPLICATE_ID",
        ["duplicate-id-active"] = "A11Y_DUPLICATE_ID",
        ["duplicate-id-aria"] = "A11Y_DUPLICATE_ID",
        ["heading-order"] = "A11Y_HEADING_ORDER",
        ["landmark-one-main"] = "A11Y_LANDMARK_MAIN_MISSING",
        ["list"] = "A11Y_LIST_STRUCTURE",
        ["listitem"] = "A11Y_LIST_STRUCTURE",
        ["meta-viewport"] = "A11Y_VIEWPORT_ZOOM_DISABLED",
        ["tabindex"] = "A11Y_TABINDEX_POSITIVE",
        ["video-caption"] = "A11Y_VIDEO_CAPTION_MISSING",
        ["object-alt"] = "A11Y_OBJECT_ALT",
        ["input-image-alt"] = "A11Y_INPUT_IMAGE_ALT",
        ["select-name"] = "A11Y_SELECT_NAME",
        ["form-field-multiple-labels"] = "A11Y_FORM_FIELD_MULTIPLE_LABELS",
        ["nested-interactive"] = "A11Y_NESTED_INTERACTIVE",
    };

    /// <summary>Platform rule code for an axe rule id. Falls back to a stable derived code
    /// (A11Y_ + upper-snake-case of the axe id) for any rule not in the curated list above.</summary>
    public static string ToPlatformRuleCode(string axeRuleId)
    {
        if (KnownRules.TryGetValue(axeRuleId, out var code)) return code;
        return "A11Y_" + axeRuleId.Replace('-', '_').ToUpperInvariant();
    }

    /// <summary>axe "impact" (minor/moderate/serious/critical) → our A11yImpact enum.</summary>
    public static A11yImpact? ParseImpact(string? impact) => impact?.ToLowerInvariant() switch
    {
        "minor" => A11yImpact.Minor,
        "moderate" => A11yImpact.Moderate,
        "serious" => A11yImpact.Serious,
        "critical" => A11yImpact.Critical,
        _ => null
    };

    /// <summary>Serious/critical are treated as blocking (Error); moderate as Warning; minor as Info.
    /// A finding with no impact (manual-review / "incomplete" result) is a Warning — it's not yet
    /// known to be a real failure, but it isn't nothing either.</summary>
    public static A11ySeverity SeverityFor(A11yImpact? impact) => impact switch
    {
        A11yImpact.Critical or A11yImpact.Serious => A11ySeverity.Error,
        A11yImpact.Moderate => A11ySeverity.Warning,
        A11yImpact.Minor => A11ySeverity.Info,
        null => A11ySeverity.Warning
    };
}
