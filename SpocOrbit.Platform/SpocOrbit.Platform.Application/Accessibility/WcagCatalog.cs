using SpocOrbit.Platform.Application.Models.Accessibility;

namespace SpocOrbit.Platform.Application.Accessibility;

/// <summary>Static WCAG success-criterion → title / w3.org "Understanding" page. Lives in code (never taken from
/// axe or the scanned page) so every link is a known w3.org URL.</summary>
public static class WcagCatalog
{
    private const string Base = "https://www.w3.org/WAI/WCAG22/Understanding/";

    private static readonly IReadOnlyDictionary<string, (string Title, string Slug)> Criteria =
        new Dictionary<string, (string, string)>(StringComparer.Ordinal)
        {
            ["1.1.1"] = ("Non-text Content", "non-text-content"),
            ["1.2.2"] = ("Captions (Prerecorded)", "captions-prerecorded"),
            ["1.3.1"] = ("Info and Relationships", "info-and-relationships"),
            ["1.3.5"] = ("Identify Input Purpose", "identify-input-purpose"),
            ["1.4.1"] = ("Use of Color", "use-of-color"),
            ["1.4.3"] = ("Contrast (Minimum)", "contrast-minimum"),
            ["1.4.4"] = ("Resize Text", "resize-text"),
            ["2.1.1"] = ("Keyboard", "keyboard"),
            ["2.4.1"] = ("Bypass Blocks", "bypass-blocks"),
            ["2.4.2"] = ("Page Titled", "page-titled"),
            ["2.4.4"] = ("Link Purpose (In Context)", "link-purpose-in-context"),
            ["3.1.1"] = ("Language of Page", "language-of-page"),
            ["3.1.2"] = ("Language of Parts", "language-of-parts"),
            ["3.3.2"] = ("Labels or Instructions", "labels-or-instructions"),
            ["4.1.1"] = ("Parsing", "parsing"),
            ["4.1.2"] = ("Name, Role, Value", "name-role-value"),
        };

    /// <summary>Links for the criteria we know about; unknown criteria are skipped rather than guessed.</summary>
    public static IReadOnlyList<A11yWcagLinkDto> LinksFor(IEnumerable<string> criteria) =>
        criteria.Where(Criteria.ContainsKey)
            .Select(c => new A11yWcagLinkDto(c, Criteria[c].Title, Base + Criteria[c].Slug + ".html"))
            .ToList();
}
