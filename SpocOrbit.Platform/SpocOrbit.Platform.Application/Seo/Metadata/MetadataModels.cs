using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Seo.Technical;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Metadata;

// DG-ON-005: pure, I/O-free inputs and contracts of the Metadata and Heading rule engine. These types deliberately implement neither the
// crawl-time IRule nor ITechnicalRule (IRule implementations are auto-registered and run during the crawl).

public sealed record MetadataHeading(int Level, string Text, int Order);

/// <summary>One crawled URL with its normalized facts. <see cref="HasFacts"/> is true only when extraction Completed, so skipped,
/// failed and not-yet-extracted pages can never be reported as "missing metadata".</summary>
public sealed class MetadataPage
{
    public Guid CrawlPageId { get; init; }
    public string Url { get; init; } = string.Empty;
    public string ExtractionStatus { get; init; } = "None";
    public string? Title { get; init; }
    public string? MetaDescription { get; init; }
    public string? CanonicalUrl { get; init; }
    public string? Language { get; init; }
    public string? Viewport { get; init; }
    public int? WordCount { get; init; }
    public string? ContentType { get; init; }
    public DateTimeOffset? FetchedAt { get; init; }
    public IReadOnlyList<MetadataHeading> Headings { get; init; } = Array.Empty<MetadataHeading>();
    public IReadOnlyCollection<string> OpenGraphKeys { get; init; } = Array.Empty<string>();
    public IReadOnlyCollection<string> TwitterKeys { get; init; } = Array.Empty<string>();

    /// <summary>The same page in the Technical SEO model; reused for redirect detection and the indexability class.</summary>
    public TechnicalPage Technical { get; init; } = new();

    public bool HasFacts => Technical.HasFacts;

    /// <summary>Extracted and not a redirect source: the page the facts describe.</summary>
    public bool IsAnalyzable => Technical.IsAnalyzable;
}

/// <summary>Everything one analysis needs. Built once per audit; rules read it and never mutate it.</summary>
public sealed class MetadataAuditContext
{
    public MetadataAuditContext(IReadOnlyList<MetadataPage> pages)
    {
        Pages = pages;
        Analyzable = pages.Where(p => p.IsAnalyzable).ToList();
        Technical = new TechnicalAuditContext(pages.Select(p => p.Technical).ToList());
    }

    public IReadOnlyList<MetadataPage> Pages { get; }
    public IReadOnlyList<MetadataPage> Analyzable { get; }
    public TechnicalAuditContext Technical { get; }
}

/// <summary>A rule hit for one page. <see cref="Actual"/> is the original (un-normalized) extracted value, <see cref="Expected"/> the missing or target value.</summary>
public sealed record MetadataFinding(Guid CrawlPageId, string Url, string Evidence, string? Actual, string? Expected);

/// <summary>Static definition of a rule. <see cref="Group"/> is "Metadata" or "Heading"; <see cref="IssueKind"/> is a stable machine label.</summary>
public sealed record MetadataRuleDefinition(string RuleCode, string RuleName, string Group, string IssueKind, string Category,
    SeoSeverity Severity, string RuleVersion, string Description, string Recommendation, bool IsGuidance);

/// <summary>A pure rule over an audit. Implementations are registered by <c>IMetadataRule</c> assembly scan.</summary>
public interface IMetadataRule
{
    /// <summary>Stable code: META-001..META-011 (metadata) or HEAD-001..HEAD-004 (headings).</summary>
    string RuleCode { get; }

    IEnumerable<MetadataFinding> Evaluate(MetadataAuditContext audit, MetadataAnalysisOptions options);
}

/// <summary>Outcome of one rule: its findings, or <see cref="Failed"/> when the rule threw (logged; never aborts the run).</summary>
public sealed record MetadataRuleOutcome(MetadataRuleDefinition Rule, IReadOnlyList<MetadataFinding> Findings, bool Failed);
