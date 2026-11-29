namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>Settings for the accessibility scanner (bound from the "Accessibility" config section).</summary>
public sealed class AccessibilityOptions
{
    public const string SectionName = "Accessibility";

    /// <summary>Master switch. Independent of Crawler:RenderEnabled so it can be toggled without
    /// affecting JS-render crawling, and vice versa — scanning still requires a browser-capable host.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Affected elements kept per finding (BE-A11Y-001 "MaxElementsPerFinding"); the real total is
    /// still recorded in <c>element_count</c>.</summary>
    public int MaxNodesPerRule { get; set; } = 20;

    /// <summary>Max characters of the affected element's HTML kept as evidence.</summary>
    public int MaxEvidenceChars { get; set; } = 500;

    /// <summary>axe tags to run (WCAG A/AA plus best practice by default; AAA is intentionally excluded).</summary>
    public List<string> Tags { get; set; } = new() { "wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa", "best-practice" };

    /// <summary>false → <c>incomplete</c> results are ignored (no NeedsReview findings from axe).</summary>
    public bool IncludeIncomplete { get; set; } = true;

    /// <summary>Time allowed for the axe run on one page before it is abandoned (A11Y_TIMEOUT).</summary>
    public int PageTimeoutSeconds { get; set; } = 30;

    /// <summary>Serialized axe result larger than this is rejected (A11Y_RESULT_TOO_LARGE).</summary>
    public long MaxResultBytes { get; set; } = 5 * 1024 * 1024;

    /// <summary>The pinned axe-core version bundled with the worker (ThirdParty/axe.min.js). A different
    /// <c>axe.version</c> on the page means the page replaced axe (A11Y_INJECTION_FAILED).</summary>
    public string ExpectedAxeVersion { get; set; } = "4.13.0";

    /// <summary>Server-owned legal-safety text returned with every summary and detail response.</summary>
    public string DisclaimerText { get; set; } =
        "Automated testing finds only some accessibility issues. These results are not a legal compliance " +
        "certification or a WCAG conformance claim. Manual testing by a person is needed to confirm accessibility.";
}
