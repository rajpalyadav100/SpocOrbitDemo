using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Content;

// DG-ON-006: pure, I/O-free inputs and contracts of the Content Quality rule engine. These types deliberately implement neither the crawl-time
// IRule, ITechnicalRule nor IMetadataRule (each interface is auto-registered by its own assembly scan).

public sealed record ContentHeading(int Level, string Text);

/// <summary>Page types with their own thresholds. "General" is the fallback.</summary>
public static class ContentPageTypes
{
    public const string Article = "Article";
    public const string Product = "Product";
    public const string Landing = "Landing";
    public const string Service = "Service";
    public const string Utility = "Utility";
    public const string General = "General";
}

/// <summary>One crawled URL with the facts content analysis needs. <see cref="ContentAvailable"/> is true only when extraction Completed AND the main
/// text was persisted (extractor 1.1.0+), so failed, skipped and not-yet-re-extracted pages can never be reported as thin or empty.</summary>
public sealed class ContentPage
{
    public Guid CrawlPageId { get; init; }
    public string Url { get; init; } = string.Empty;
    public string? Title { get; init; }
    public string? Language { get; init; }
    public string ExtractionStatus { get; init; } = "None";
    public DateTimeOffset? FetchedAt { get; init; }
    public string PageType { get; init; } = ContentPageTypes.General;
    public IReadOnlyList<ContentHeading> Headings { get; init; } = Array.Empty<ContentHeading>();

    /// <summary>Extraction Completed and not a redirect source.</summary>
    public bool IsAnalyzable { get; init; }

    /// <summary>Normalized main content (one block per line); null when it was not captured.</summary>
    public string? MainText { get; init; }

    /// <summary>Newest date signal found in structured data (dateModified, else datePublished).</summary>
    public DateTimeOffset? DateSignal { get; init; }

    private IReadOnlyList<string>? _paragraphs;
    private int? _words;
    private string? _hash;

    public bool ContentAvailable => IsAnalyzable && MainText is not null;

    // Derived values are computed once per page: rules and similarity read them many times.
    public IReadOnlyList<string> Paragraphs => _paragraphs ??= ContentText.Paragraphs(MainText);
    public int WordCount => _words ??= ContentText.CountWords(MainText);
    public int CharacterCount => MainText?.Length ?? 0;
    public string ContentHash => _hash ??= ContentText.Hash(MainText);
    public int SubheadingCount => Headings.Count(h => h.Level is >= 2 and <= 6 && !string.IsNullOrWhiteSpace(h.Text));
    public bool HasH1 => Headings.Any(h => h.Level == 1 && !string.IsNullOrWhiteSpace(h.Text));
}

/// <summary>Topics a page is mapped to (target context). The first topic is the primary one. No mapping source exists yet, so the service passes none
/// and CONTENT-004/005 report "unavailable" instead of inventing findings.</summary>
public sealed record ContentTarget(Guid CrawlPageId, IReadOnlyList<string> Topics);

/// <summary>Everything one analysis needs. Built once per audit; rules read it and never mutate it.</summary>
public sealed class ContentAuditContext
{
    private readonly Lazy<SimilarityResult> _similarity;
    private readonly Lazy<IReadOnlyDictionary<Guid, BoilerplateInfo>> _boilerplate;

    public ContentAuditContext(IReadOnlyList<ContentPage> pages, ContentAnalysisOptions options, DateTimeOffset now,
        IReadOnlyList<ContentTarget>? targets = null)
    {
        Pages = pages;
        Options = options;
        Now = now;
        Analyzable = pages.Where(p => p.ContentAvailable).ToList();
        Targets = (targets ?? Array.Empty<ContentTarget>()).Where(t => t.Topics.Count > 0).GroupBy(t => t.CrawlPageId)
            .ToDictionary(g => g.Key, g => g.First());
        _similarity = new Lazy<SimilarityResult>(() => ContentSimilarity.Analyze(Analyzable, options));
        _boilerplate = new Lazy<IReadOnlyDictionary<Guid, BoilerplateInfo>>(() => ContentBoilerplate.Analyze(Analyzable, options));
    }

    public IReadOnlyList<ContentPage> Pages { get; }
    public IReadOnlyList<ContentPage> Analyzable { get; }
    public ContentAnalysisOptions Options { get; }
    public DateTimeOffset Now { get; }
    public IReadOnlyDictionary<Guid, ContentTarget> Targets { get; }

    /// <summary>False until a target-context source exists; relevance rules then produce nothing.</summary>
    public bool RelevanceAvailable => Targets.Count > 0;

    public SimilarityResult Similarity => _similarity.Value;
    public IReadOnlyDictionary<Guid, BoilerplateInfo> Boilerplate => _boilerplate.Value;
}

/// <summary>A rule hit for one page. <see cref="Score"/> and <see cref="RelatedUrl"/> are set by similarity rules.</summary>
public sealed record ContentFinding(Guid CrawlPageId, string Url, string Evidence, string? Actual, string? Expected, double? Score = null,
    string? RelatedUrl = null, Guid? RelatedPageId = null);

/// <summary>Static definition of a rule. <see cref="Category"/> is the display category; the persisted <c>SeoCategory</c> is always Content.</summary>
public sealed record ContentRuleDefinition(string RuleCode, string RuleName, string IssueKind, string Category, SeoSeverity Severity,
    string RuleVersion, string Description, string Recommendation, bool IsGuidance);

/// <summary>A pure rule over an audit. Implementations are registered by <c>IContentRule</c> assembly scan.</summary>
public interface IContentRule
{
    /// <summary>Stable code CONTENT-001..CONTENT-009.</summary>
    string RuleCode { get; }

    IEnumerable<ContentFinding> Evaluate(ContentAuditContext audit);
}

/// <summary>Outcome of one rule: its findings, or <see cref="Failed"/> when the rule threw (logged; never aborts the run).</summary>
public sealed record ContentRuleOutcome(ContentRuleDefinition Rule, IReadOnlyList<ContentFinding> Findings, bool Failed);

public sealed record SimilarityPair(Guid PrimaryPageId, string PrimaryUrl, Guid SimilarPageId, string SimilarUrl, double Score);

/// <summary><see cref="ExactGroups"/> are pages with identical normalized main content; <see cref="Pairs"/> are near-duplicate candidates (never
/// identical, never repeated in both directions); <see cref="GroupIdByPage"/> links every page of either kind to a stable similarity group.</summary>
public sealed record SimilarityResult(IReadOnlyList<IReadOnlyList<ContentPage>> ExactGroups, IReadOnlyList<SimilarityPair> Pairs,
    IReadOnlyDictionary<Guid, Guid> GroupIdByPage);

public sealed record BoilerplateInfo(double Ratio, int RepeatedParagraphs, int TotalParagraphs, string? Sample);
