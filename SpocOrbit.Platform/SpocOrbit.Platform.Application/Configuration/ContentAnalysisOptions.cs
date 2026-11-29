namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>DG-ON-006: content thresholds for one page type. Word counts are guidance for a review, never a ranking claim.</summary>
public sealed class ContentTypeThreshold
{
    /// <summary>Main content below this many words is thin (CONTENT-001). 0 disables the check for the page type.</summary>
    public int ThinWords { get; set; }

    /// <summary>A page with fewer words than this and too few sub-headings has limited topic coverage (CONTENT-003). 0 disables the check.</summary>
    public int DepthWords { get; set; }

    /// <summary>Minimum sub-headings (H2-H6) expected on a page that is below <see cref="DepthWords"/>.</summary>
    public int MinSubheadings { get; set; }

    /// <summary>Minimum paragraphs (blocks of main content) expected by CONTENT-008. 0 disables the check.</summary>
    public int MinParagraphs { get; set; }

    /// <summary>CONTENT-008 also expects a non-empty H1.</summary>
    public bool RequireH1 { get; set; } = true;
}

/// <summary>DG-ON-006 tunables, bound from the "Analysis:Content" section (every default works without any setting). Plain singleton, same pattern
/// as <see cref="MetadataAnalysisOptions"/>. Thresholds are keyed by page type (Product, Article, Landing, Service, Utility, General); a configured
/// entry replaces the default of that type, so the analysis engine never needs to change to tune a threshold.</summary>
public sealed class ContentAnalysisOptions
{
    public const string SectionName = "Analysis:Content";

    /// <summary>Gate for the background worker (the API still accepts and queues runs when it is off).</summary>
    public bool Enabled { get; set; } = true;

    public int PollIntervalSeconds { get; set; } = 5;

    /// <summary>A claimed run older than this is considered abandoned (worker crash) and is claimed again.</summary>
    public int LeaseSeconds { get; set; } = 600;

    /// <summary>Analysis cap; larger audits fail safely instead of being half-analyzed.</summary>
    public int MaxPages { get; set; } = 5_000;

    public Dictionary<string, ContentTypeThreshold> PageTypes { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Article"] = new() { ThinWords = 300, DepthWords = 600, MinSubheadings = 2, MinParagraphs = 3 },
        ["Product"] = new() { ThinWords = 100, DepthWords = 150, MinSubheadings = 0, MinParagraphs = 1 },
        ["Landing"] = new() { ThinWords = 150, DepthWords = 250, MinSubheadings = 1, MinParagraphs = 1 },
        ["Service"] = new() { ThinWords = 200, DepthWords = 400, MinSubheadings = 2, MinParagraphs = 2 },
        ["General"] = new() { ThinWords = 200, DepthWords = 400, MinSubheadings = 1, MinParagraphs = 1 },
        // Utility pages (contact, legal, cart, login...) are exempt from word-count expectations.
        ["Utility"] = new() { ThinWords = 0, DepthWords = 0, MinSubheadings = 0, MinParagraphs = 0, RequireH1 = false }
    };

    /// <summary>Pages with fewer words than this are not compared for similarity (too little text to be meaningful).</summary>
    public int MinWordsForSimilarity { get; set; } = 50;

    /// <summary>Jaccard similarity (0-1) at or above which two non-identical pages are a near-duplicate candidate (CONTENT-002).</summary>
    public double NearDuplicateThreshold { get; set; } = 0.85;

    /// <summary>Upper bound of similarity pairs kept per audit (the highest scores win).</summary>
    public int MaxSimilarityPairs { get; set; } = 1_000;

    /// <summary>A paragraph shorter than this is never boilerplate evidence.</summary>
    public int BoilerplateMinParagraphChars { get; set; } = 40;

    /// <summary>A paragraph repeated on at least this share (0-1) of the analyzed pages is boilerplate.</summary>
    public double BoilerplatePageShare { get; set; } = 0.5;

    /// <summary>Boilerplate detection needs at least this many analyzable pages to be reliable.</summary>
    public int BoilerplateMinPages { get; set; } = 5;

    /// <summary>CONTENT-006 flags a page whose main content is more than this share (0-1) repeated boilerplate.</summary>
    public double BoilerplateRatioThreshold { get; set; } = 0.6;

    /// <summary>CONTENT-007 flags a page whose newest date signal (modified, else published) is older than this many months.</summary>
    public int OutdatedMonths { get; set; } = 24;

    /// <summary>Per-page quality score (0-100) at or above this is "Good"; below <see cref="PoorScore"/> is "Poor".</summary>
    public int GoodScore { get; set; } = 80;

    public int PoorScore { get; set; } = 50;

    public ContentTypeThreshold For(string pageType) =>
        PageTypes.TryGetValue(pageType, out var t) ? t : PageTypes.TryGetValue("General", out var g) ? g : new ContentTypeThreshold();
}
