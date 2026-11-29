using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Verification;

/// <summary>How one rule is re-checked: the strategy, the version of that check (stored on every run so an old result is
/// never read as if a newer check had produced it) and, when unsupported, a reader-safe reason.</summary>
public sealed record VerificationRuleInfo(string RuleCode, string Strategy, string RuleVersion, bool UsesRendering,
    string? UnsupportedReason)
{
    public bool IsSupported => Strategy != VerificationStrategy.NotSupported;
}

/// <summary>BE-FIX-002 rule registry. Every rule the scanners can emit has an entry; a coverage test compares it with
/// the Fix Center template catalogue, so a new rule cannot ship without deciding how (or whether) it can be verified.</summary>
public static class VerificationRuleRegistry
{
    public const string SeoRuleVersion = "seo-1";
    public const string AxeRuleVersion = "axe-1";

    private const string NeedsCrawl = "This check needs the whole site crawled, so a single-page re-check can't confirm it. Run a new crawl instead.";

    private static readonly string[] SeoPageRules =
    {
        "SEO_BROKEN_PAGE", "SEO_CANONICAL_MISMATCH", "SEO_CANONICAL_MISSING", "SEO_H1_MISSING", "SEO_H1_MULTIPLE", "SEO_IMG_ALT_MISSING",
        "SEO_META_DESC_LENGTH", "SEO_META_DESC_MISSING", "SEO_MIXED_CONTENT", "SEO_NOINDEX", "SEO_NOT_HTTPS", "SEO_REDIRECT",
        "SEO_STRUCTURED_DATA_INVALID", "SEO_STRUCTURED_DATA_MISSING", "SEO_TITLE_LONG", "SEO_TITLE_MISSING", "SEO_TITLE_SHORT",
        // GAP-05: owner codes the crawl-time engine now reports under (re-checked by the same page rules, matched by owner).
        "META-001", "META-003", "HEAD-001", "HEAD-002", "TECH-004", "TECH-005",
        // GAP-08: HTTPS / mixed content owners. TECH-011 (hreflang) compares several pages, so it is not single-page verifiable.
        "TECH-012", "TECH-013"
    };

    private static readonly string[] SeoUnsupported = { "SEO_NO_INTERNAL_LINKS" };

    /// <summary>SEO rule codes that have an explicit entry (accessibility rules are covered by prefix).</summary>
    public static IReadOnlyList<string> RegisteredSeoRuleCodes { get; } = SeoPageRules.Concat(SeoUnsupported).ToArray();

    public static VerificationRuleInfo Get(ProblemSource source, string ruleCode)
    {
        if (source == ProblemSource.Accessibility)
        {
            // Every accessibility rule (including ones added to the catalogue later) is re-checked by running axe again.
            return ruleCode.StartsWith("A11Y_", StringComparison.Ordinal)
                ? new VerificationRuleInfo(ruleCode, VerificationStrategy.AxeRule, AxeRuleVersion, true, null)
                : NotSupported(ruleCode, "Unknown accessibility rule.");
        }

        if (SeoPageRules.Contains(ruleCode, StringComparer.Ordinal))
            return new VerificationRuleInfo(ruleCode, VerificationStrategy.PageRule, SeoRuleVersion, false, null);

        return SeoUnsupported.Contains(ruleCode, StringComparer.Ordinal)
            ? NotSupported(ruleCode, NeedsCrawl)
            : NotSupported(ruleCode, "This rule can't be re-checked automatically yet.");
    }

    private static VerificationRuleInfo NotSupported(string ruleCode, string reason) =>
        new(ruleCode, VerificationStrategy.NotSupported, "n/a", false, reason);
}
