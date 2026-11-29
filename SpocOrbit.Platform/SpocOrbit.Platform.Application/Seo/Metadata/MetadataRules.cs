using System.Text.RegularExpressions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Metadata;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Metadata;

// DG-ON-005: META-001..META-011 (metadata) and HEAD-001..HEAD-004 (headings). Every rule runs over Analyzable pages only (extraction
// Completed, not a redirect source), so extraction failures, skipped and pending pages are never reported as "missing". Length rules are
// guidance (Info), never a ranking claim. Multiple H1 is Info by definition: it is not a ranking penalty.

/// <summary>Static rule definitions (name, severity, guidance text). Code-defined and versioned: a change to a definition bumps <see cref="Version"/>.</summary>
public static class MetadataRuleCatalog
{
    public const string Version = "1.0.0";
    private const string Structure = "Page Structure";

    public static IReadOnlyList<MetadataRuleDefinition> Definitions { get; } = new[]
    {
        Meta("META-001", "Missing Title", "MissingTitle", Structure, SeoSeverity.Error,
            "Pages without a title give search engines and users no clear label for the page.",
            "Add a unique, descriptive <title> to each affected page."),
        Meta("META-002", "Duplicate Title", "DuplicateTitle", Structure, SeoSeverity.Warning,
            "Pages in the same language that share one title are hard to tell apart in search results.",
            "Give each page a unique title that describes its own content."),
        Meta("META-003", "Missing Meta Description", "MissingMetaDescription", Structure, SeoSeverity.Error,
            "Pages without a meta description may reduce click-through rate and miss the chance to summarize the page in search results.",
            "Add a unique, descriptive meta description for each affected page. Include the main topic and a clear value proposition."),
        Meta("META-004", "Duplicate Meta Description", "DuplicateMetaDescription", Structure, SeoSeverity.Warning,
            "Pages in the same language that share one meta description do not summarize their own content.",
            "Write a distinct meta description for each page."),
        Meta("META-005", "Title Length (Guidance)", "TitleLength", "Length Guidance", SeoSeverity.Info,
            "The title is shorter or longer than the configured guidance range. This is guidance, not a guaranteed ranking penalty.",
            "Keep titles within the configured length range so they are likely to display fully.", guidance: true),
        Meta("META-006", "Meta Description Length (Guidance)", "MetaDescriptionLength", "Length Guidance", SeoSeverity.Info,
            "The meta description is shorter or longer than the configured guidance range. This is guidance, not a guaranteed ranking penalty.",
            "Keep descriptions within the configured length range so they are likely to display fully.", guidance: true),
        Meta("META-007", "Missing Viewport Meta", "MissingViewport", "Technical Metadata", SeoSeverity.Warning,
            "Pages without a viewport meta tag may not render well on mobile devices.",
            "Add <meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">."),
        Meta("META-008", "Missing Language Attribute", "MissingLanguage", "Technical Metadata", SeoSeverity.Warning,
            "Pages without a language declaration make language targeting and duplicate comparison less reliable.",
            "Declare the page language with the lang attribute on the html element."),
        Meta("META-009", "Missing Open Graph Metadata", "MissingOpenGraph", "Social Metadata", SeoSeverity.Info,
            "Pages without og:title and og:description may display poorly when shared.",
            "Add og:title and og:description (and og:image) to the page head."),
        Meta("META-010", "Missing Twitter Card Metadata", "MissingTwitterCard", "Social Metadata", SeoSeverity.Info,
            "Pages without a twitter:card tag may display poorly when shared.",
            "Add a twitter:card tag (for example summary_large_image)."),
        Meta("META-011", "Invalid Language Code", "InvalidLanguage", "Technical Metadata", SeoSeverity.Warning,
            "The declared language is not a well-formed language tag.",
            "Use a valid language tag such as en or en-US."),

        Head("HEAD-001", "Missing H1", "MissingH1", SeoSeverity.Warning,
            "Pages without an H1 lack a clear primary heading.",
            "Add one descriptive H1 that matches the page topic."),
        Head("HEAD-002", "Multiple H1 Elements", "MultipleH1", SeoSeverity.Info,
            "Pages with more than one H1. This is a structure observation, not a search-ranking penalty.",
            "Consider whether one H1 would describe the page more clearly."),
        Head("HEAD-003", "Empty Heading", "EmptyHeading", SeoSeverity.Warning,
            "Headings with no text add no meaning and can confuse assistive technology.",
            "Add text to the empty heading or remove it."),
        Head("HEAD-004", "Skipped Heading Level", "SkippedHeadingLevel", SeoSeverity.Info,
            "A heading level is skipped (for example H2 followed by H4), which weakens the outline of the page.",
            "Use consecutive heading levels so the outline stays logical.")
    };

    public static MetadataRuleDefinition? Find(string ruleCode) =>
        Definitions.FirstOrDefault(d => d.RuleCode.Equals(ruleCode, StringComparison.OrdinalIgnoreCase));

    private static MetadataRuleDefinition Meta(string code, string name, string kind, string category, SeoSeverity severity, string description,
        string recommendation, bool guidance = false) =>
        new(code, name, MetadataGroups.Metadata, kind, category, severity, Version, description, recommendation, guidance);

    private static MetadataRuleDefinition Head(string code, string name, string kind, SeoSeverity severity, string description, string recommendation) =>
        new(code, name, MetadataGroups.Heading, kind, "Heading Structure", severity, Version, description, recommendation, false);
}

internal static class MetadataRuleHelpers
{
    internal static IEnumerable<MetadataFinding> Where(MetadataAuditContext audit, Func<MetadataPage, (string Evidence, string? Actual, string? Expected)?> check)
    {
        foreach (var p in audit.Analyzable)
        {
            if (check(p) is { } hit) yield return new MetadataFinding(p.CrawlPageId, p.Url, hit.Evidence, hit.Actual, hit.Expected);
        }
    }

    /// <summary>Duplicates are scoped to the audit's analyzable pages and to one language bucket; comparison is on the normalized value,
    /// the original value is kept as evidence.</summary>
    internal static IEnumerable<MetadataFinding> Duplicates(MetadataAuditContext audit, Func<MetadataPage, string?> select, string label)
    {
        var groups = audit.Analyzable
            .Select(p => (Page: p, Value: select(p)))
            .Where(x => !string.IsNullOrWhiteSpace(x.Value))
            .GroupBy(x => (Language: MetadataNormalizer.LanguageBucket(x.Page.Language), Key: MetadataNormalizer.Normalize(x.Value)))
            .Where(g => g.Count() > 1);

        foreach (var g in groups)
        {
            foreach (var (page, value) in g)
            {
                yield return new MetadataFinding(page.CrawlPageId, page.Url, $"{label} is shared with {g.Count() - 1} other page(s) in this audit", value,
                    $"A unique {label.ToLowerInvariant()}");
            }
        }
    }
}

public sealed class MissingTitleRule : IMetadataRule
{
    public string RuleCode => "META-001";
    public IEnumerable<MetadataFinding> Evaluate(MetadataAuditContext audit, MetadataAnalysisOptions options) =>
        MetadataRuleHelpers.Where(audit, p => string.IsNullOrWhiteSpace(p.Title) ? ("Title tag is missing or empty", null, "A descriptive title") : null);
}

public sealed class DuplicateTitleRule : IMetadataRule
{
    public string RuleCode => "META-002";
    public IEnumerable<MetadataFinding> Evaluate(MetadataAuditContext audit, MetadataAnalysisOptions options) =>
        MetadataRuleHelpers.Duplicates(audit, p => p.Title, "Title");
}

public sealed class MissingMetaDescriptionRule : IMetadataRule
{
    public string RuleCode => "META-003";
    public IEnumerable<MetadataFinding> Evaluate(MetadataAuditContext audit, MetadataAnalysisOptions options) =>
        MetadataRuleHelpers.Where(audit, p => string.IsNullOrWhiteSpace(p.MetaDescription)
            ? ("Meta description is missing or empty", null, "A descriptive meta description") : null);
}

public sealed class DuplicateMetaDescriptionRule : IMetadataRule
{
    public string RuleCode => "META-004";
    public IEnumerable<MetadataFinding> Evaluate(MetadataAuditContext audit, MetadataAnalysisOptions options) =>
        MetadataRuleHelpers.Duplicates(audit, p => p.MetaDescription, "Meta description");
}

public sealed class TitleLengthRule : IMetadataRule
{
    public string RuleCode => "META-005";
    public IEnumerable<MetadataFinding> Evaluate(MetadataAuditContext audit, MetadataAnalysisOptions options) =>
        MetadataRuleHelpers.Where(audit, p =>
        {
            if (string.IsNullOrWhiteSpace(p.Title)) return null; // missing titles belong to META-001
            var len = MetadataNormalizer.DisplayLength(p.Title);
            return len < options.TitleMinLength || len > options.TitleMaxLength
                ? ($"Title is {len} characters (guidance {options.TitleMinLength}-{options.TitleMaxLength})", p.Title, $"{options.TitleMinLength}-{options.TitleMaxLength} characters")
                : null;
        });
}

public sealed class MetaDescriptionLengthRule : IMetadataRule
{
    public string RuleCode => "META-006";
    public IEnumerable<MetadataFinding> Evaluate(MetadataAuditContext audit, MetadataAnalysisOptions options) =>
        MetadataRuleHelpers.Where(audit, p =>
        {
            if (string.IsNullOrWhiteSpace(p.MetaDescription)) return null; // missing descriptions belong to META-003
            var len = MetadataNormalizer.DisplayLength(p.MetaDescription);
            return len < options.DescriptionMinLength || len > options.DescriptionMaxLength
                ? ($"Meta description is {len} characters (guidance {options.DescriptionMinLength}-{options.DescriptionMaxLength})", p.MetaDescription,
                    $"{options.DescriptionMinLength}-{options.DescriptionMaxLength} characters")
                : null;
        });
}

public sealed class MissingViewportRule : IMetadataRule
{
    public string RuleCode => "META-007";
    public IEnumerable<MetadataFinding> Evaluate(MetadataAuditContext audit, MetadataAnalysisOptions options) =>
        MetadataRuleHelpers.Where(audit, p => string.IsNullOrWhiteSpace(p.Viewport)
            ? ("Viewport meta tag is missing", null, "width=device-width, initial-scale=1") : null);
}

public sealed class MissingLanguageRule : IMetadataRule
{
    public string RuleCode => "META-008";
    public IEnumerable<MetadataFinding> Evaluate(MetadataAuditContext audit, MetadataAnalysisOptions options) =>
        MetadataRuleHelpers.Where(audit, p => string.IsNullOrWhiteSpace(p.Language) ? ("lang attribute is missing on the html element", null, "A language tag such as en") : null);
}

public sealed class MissingOpenGraphRule : IMetadataRule
{
    public string RuleCode => "META-009";
    public IEnumerable<MetadataFinding> Evaluate(MetadataAuditContext audit, MetadataAnalysisOptions options) =>
        MetadataRuleHelpers.Where(audit, p =>
        {
            var missing = new[] { "og:title", "og:description" }.Where(k => !p.OpenGraphKeys.Contains(k, StringComparer.OrdinalIgnoreCase)).ToList();
            return missing.Count > 0 ? ($"Missing {string.Join(", ", missing)}", null, string.Join(", ", missing)) : null;
        });
}

public sealed class MissingTwitterCardRule : IMetadataRule
{
    public string RuleCode => "META-010";
    public IEnumerable<MetadataFinding> Evaluate(MetadataAuditContext audit, MetadataAnalysisOptions options) =>
        MetadataRuleHelpers.Where(audit, p => p.TwitterKeys.Contains("twitter:card", StringComparer.OrdinalIgnoreCase)
            ? null : ("twitter:card tag is missing", null, "twitter:card"));
}

public sealed class InvalidLanguageRule : IMetadataRule
{
    private static readonly Regex Tag = new(@"^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8})*$", RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    public string RuleCode => "META-011";
    public IEnumerable<MetadataFinding> Evaluate(MetadataAuditContext audit, MetadataAnalysisOptions options) =>
        MetadataRuleHelpers.Where(audit, p =>
            !string.IsNullOrWhiteSpace(p.Language) && !Tag.IsMatch(p.Language.Trim())
                ? ($"Language '{p.Language}' is not a well-formed language tag", p.Language, "A tag such as en or en-US") : null);
}

public sealed class MissingH1Rule : IMetadataRule
{
    public string RuleCode => "HEAD-001";
    public IEnumerable<MetadataFinding> Evaluate(MetadataAuditContext audit, MetadataAnalysisOptions options) =>
        MetadataRuleHelpers.Where(audit, p => p.Headings.Any(h => h.Level == 1) ? null : ("No H1 element found", null, "One descriptive H1"));
}

public sealed class MultipleH1Rule : IMetadataRule
{
    public string RuleCode => "HEAD-002";
    public IEnumerable<MetadataFinding> Evaluate(MetadataAuditContext audit, MetadataAnalysisOptions options) =>
        MetadataRuleHelpers.Where(audit, p =>
        {
            var h1 = p.Headings.Where(h => h.Level == 1).OrderBy(h => h.Order).ToList();
            return h1.Count > 1
                ? ($"{h1.Count} H1 elements found", string.Join(" | ", h1.Take(3).Select(h => h.Text)), "One H1 (structure guidance, not a ranking penalty)")
                : null;
        });
}

public sealed class EmptyHeadingRule : IMetadataRule
{
    public string RuleCode => "HEAD-003";
    public IEnumerable<MetadataFinding> Evaluate(MetadataAuditContext audit, MetadataAnalysisOptions options) =>
        MetadataRuleHelpers.Where(audit, p =>
        {
            var empty = p.Headings.Where(h => string.IsNullOrWhiteSpace(h.Text)).OrderBy(h => h.Order).ToList();
            return empty.Count > 0
                ? ($"{empty.Count} empty heading(s); first is an empty H{empty[0].Level} at position {empty[0].Order}", null, "Heading text")
                : null;
        });
}

public sealed class SkippedHeadingLevelRule : IMetadataRule
{
    public string RuleCode => "HEAD-004";
    public IEnumerable<MetadataFinding> Evaluate(MetadataAuditContext audit, MetadataAnalysisOptions options) =>
        MetadataRuleHelpers.Where(audit, p =>
        {
            var ordered = p.Headings.OrderBy(h => h.Order).ToList();
            for (var i = 1; i < ordered.Count; i++)
            {
                if (ordered[i].Level > ordered[i - 1].Level + 1)
                {
                    return ($"H{ordered[i - 1].Level} is followed by H{ordered[i].Level}", ordered[i].Text, $"H{ordered[i - 1].Level + 1}");
                }
            }
            return null;
        });
}
