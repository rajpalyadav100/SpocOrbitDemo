using System.Globalization;
using SpocOrbit.Platform.Application.Accessibility;

namespace SpocOrbit.Platform.Application.Fixes;

/// <summary>Human-readable rule titles for the Fix Center: accessibility titles come from the rule catalogue, SEO rules
/// (which have no title catalogue) get a readable form of their code. DG-GAP-04: On-Page rules (CONTENT-001, SM-001…) use the name from
/// their module's rule catalog, since their hyphenated codes do not humanize.</summary>
public static class FixRuleTitles
{
    public static string Title(string ruleCode, AccessibilityRuleSet rules)
    {
        var match = rules.All.FirstOrDefault(r => r.PlatformRuleCode == ruleCode);
        return match?.Title ?? OnPageFixContent.Name(ruleCode) ?? Humanize(ruleCode);
    }

    public static string Humanize(string ruleCode)
    {
        var parts = ruleCode.Split('_', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(p => p.ToLowerInvariant()).ToList();
        if (parts.Count == 0) return ruleCode;
        var text = string.Join(' ', parts);
        return CultureInfo.InvariantCulture.TextInfo.ToUpper(text[0]) + text[1..];
    }

    public static string Category(string source) => source == "Seo" ? "SEO" : source;
}
