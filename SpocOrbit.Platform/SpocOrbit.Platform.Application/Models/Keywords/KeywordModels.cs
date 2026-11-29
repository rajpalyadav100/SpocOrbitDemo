namespace SpocOrbit.Platform.Application.Models.Keywords;

// ---- Metrics (BE-ON-010.2): only ever filled by an authorized provider; unavailable otherwise. Never generated. ----

/// <summary>One point of a keyword's ranking history, as reported by the provider.</summary>
public sealed record KeywordTrendPointDto(DateTimeOffset Date, int? Position);

/// <summary>Keyword performance as reported by an authorized provider. <see cref="Available"/> is false (and every value null) when no provider supplied data.</summary>
public sealed record KeywordMetricsDto(
    bool Available,
    long? SearchVolume,
    double? KeywordDifficulty,
    int? CurrentPosition,
    string? RankingUrl,
    IReadOnlyList<string> RankingUrls,
    IReadOnlyList<KeywordTrendPointDto> History,
    string? Source)
{
    public static KeywordMetricsDto Unavailable { get; } =
        new(false, null, null, null, null, Array.Empty<string>(), Array.Empty<KeywordTrendPointDto>(), null);
}

// ---- Mappings ----

/// <summary>A keyword assigned to a page (one mapping row).</summary>
public sealed record KeywordRefDto(Guid MappingId, Guid KeywordId, string Keyword, string MappingType, string Status, string Source,
    string? SearchIntent, KeywordMetricsDto Metrics);

/// <summary>One page of the mapping grid: the page, its primary keyword, its secondary keywords and metrics where available. <c>MappingId</c> is the
/// primary mapping's id (or the first secondary's when the page has no primary).</summary>
public sealed record KeywordPageMappingDto(
    Guid? MappingId,
    Guid WebsiteId,
    string PageUrl,
    KeywordRefDto? Primary,
    IReadOnlyList<KeywordRefDto> Secondary,
    string? SearchIntent,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>A keyword of the shared library with the number of pages of the website it is actively mapped to.</summary>
public sealed record KeywordSuggestionDto(Guid KeywordId, string Keyword, int MappedPages);

public sealed record KeywordMappingHistoryDto(
    Guid Id,
    Guid MappingId,
    Guid WebsiteId,
    string PageUrl,
    string Action,
    string? PreviousKeyword,
    string? NewKeyword,
    string? PreviousMappingType,
    string? NewMappingType,
    Guid? ChangedBy,
    DateTimeOffset ChangedAt);

public sealed record KeywordMappingFilter(string? Search, string? Status, string? Intent);

// ---- Cannibalization candidates ----

/// <summary>A detected signal and whether it applied (BE-ON-010.4). Weight feeds the impact score.</summary>
public sealed record EvidenceSignalDto(string Code, bool Detected, int Weight, string Detail);

public sealed record EvidencePageDto(string Url, string MappingType, string? Intent, string? Title, string? H1, string? PageType, int? WordCount,
    string? CanonicalUrl);

public sealed record EvidencePairDto(string PageA, string PageB, double? Similarity);

/// <summary>Advisory recommendation with the evidence that supports it. Never applied automatically.</summary>
public sealed record RecommendationDto(string Code, string Text, IReadOnlyList<string> Evidence);

public sealed record CannibalizationEvidenceDto(
    string Keyword,
    IReadOnlyList<EvidenceSignalDto> Signals,
    IReadOnlyList<EvidencePageDto> Pages,
    IReadOnlyList<EvidencePairDto> Pairs,
    IReadOnlyList<RecommendationDto> Recommendations,
    string Limitations);

public sealed record CompetingPageDto(string Url, string MappingType, string? Intent);

public sealed record CannibalizationHistoryDto(string Action, string? PreviousStatus, string? NewStatus, string? Note, Guid? ChangedBy, DateTimeOffset ChangedAt);

/// <summary>A potential cannibalization candidate. <c>Label</c> is always "Potential candidate": a heuristic result for review, never a diagnosis or penalty.</summary>
public sealed record CannibalizationCandidateDto(
    Guid Id,
    Guid WebsiteId,
    Guid AuditId,
    Guid KeywordId,
    string Keyword,
    IReadOnlyList<CompetingPageDto> CompetingPages,
    IReadOnlyList<string> MappingTypes,
    IReadOnlyList<string> IntentLabels,
    string? SearchIntent,
    double? ContentSimilarity,
    string ImpactLevel,
    string Status,
    string DetectionReason,
    string RecommendedAction,
    string? ReviewNotes,
    Guid? ReviewedBy,
    DateTimeOffset? ReviewedAt,
    bool HasFixTask,
    DateTimeOffset FirstDetectedAt,
    DateTimeOffset LastDetectedAt,
    string Label,
    string Limitations);

public sealed record CannibalizationDetailDto(CannibalizationCandidateDto Candidate, CannibalizationEvidenceDto Evidence,
    IReadOnlyList<CannibalizationHistoryDto> ReviewHistory);

public sealed record CannibalizationFilter(string? Search, string? Status, string? Intent, string? Impact, double? MinSimilarity, double? MaxSimilarity,
    Guid? AuditId, string? SortBy, bool Descending);

public sealed record CannibalizationRunResultDto(Guid WebsiteId, Guid AuditId, Guid RunId, string Status, string Message, bool AlreadyInProgress);

public sealed record CannibalizationStatusUpdateDto(Guid CandidateId, string Status, string? ReviewNotes);

public sealed record CannibalizationFixTaskDto(Guid CandidateId, Guid FindingId, bool Created);

// ---- Dashboard ----

public sealed record KeywordInsightDto(string Severity, string Text);

public sealed record KeywordMappingSummaryDto(
    Guid WebsiteId,
    Guid? AuditId,
    int PagesAnalyzed,
    int PagesMapped,
    int TotalKeywords,
    int PrimaryKeywords,
    int SecondaryKeywords,
    int CannibalizationCandidates,
    IReadOnlyDictionary<string, int> MappingStatusDistribution,
    IReadOnlyDictionary<string, int> CandidatesByIntent,
    IReadOnlyList<KeywordInsightDto> Insights,
    bool MetricsAvailable,
    string Note);

// ---- Persistence rows (Dapper) ----

public sealed class KeywordMappingRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid KeywordId { get; set; }
    public string Keyword { get; set; } = string.Empty;
    public string PageUrl { get; set; } = string.Empty;
    public string MappingType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string? SearchIntent { get; set; }
    public Guid? CreatedBy { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class KeywordPageRow
{
    public string PageUrl { get; set; } = string.Empty;
}

public sealed class KeywordSuggestionRow
{
    public Guid KeywordId { get; set; }
    public string Keyword { get; set; } = string.Empty;
    public int MappedPages { get; set; }
}

public sealed class KeywordMappingCountsRow
{
    public int PagesMapped { get; set; }
    public int TotalKeywords { get; set; }
    public int PrimaryKeywords { get; set; }
    public int SecondaryKeywords { get; set; }
}

public sealed class KeywordMappingHistoryRow
{
    public Guid Id { get; set; }
    public Guid MappingId { get; set; }
    public Guid WebsiteId { get; set; }
    public string PageUrl { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string? PreviousKeyword { get; set; }
    public string? NewKeyword { get; set; }
    public string? PreviousMappingType { get; set; }
    public string? NewMappingType { get; set; }
    public Guid? ChangedBy { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
}

public sealed class CannibalizationRow
{
    public Guid Id { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid KeywordId { get; set; }
    public string Keyword { get; set; } = string.Empty;
    public Guid CrawlJobId { get; set; }
    public string Fingerprint { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string ImpactLevel { get; set; } = string.Empty;
    public string? SearchIntent { get; set; }
    public decimal? SimilarityScore { get; set; }
    public string DetectionReason { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public string EvidenceJson { get; set; } = "{}";
    public string? ReviewNotes { get; set; }
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public Guid? FindingId { get; set; }
    public DateTimeOffset FirstDetectedAt { get; set; }
    public DateTimeOffset LastDetectedAt { get; set; }
}

public sealed class CannibalizationHistoryRow
{
    public string Action { get; set; } = string.Empty;
    public string? PreviousStatus { get; set; }
    public string? NewStatus { get; set; }
    public string? Note { get; set; }
    public Guid? ChangedBy { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
}

public sealed class CannibalizationCountRow
{
    public string? SearchIntent { get; set; }
    public int Count { get; set; }
}

public sealed class CannibalizationWorkItem
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
    public int AttemptCount { get; set; }
}

public sealed class CannibalizationRunRow
{
    public Guid Id { get; set; }
    public Guid CrawlJobId { get; set; }
    public string Status { get; set; } = string.Empty;
}

/// <summary>A candidate produced by the detection engine, ready to be upserted by (website, fingerprint).</summary>
public sealed record CandidateUpsert(
    Guid KeywordId,
    string Fingerprint,
    string ImpactLevel,
    string? SearchIntent,
    decimal? SimilarityScore,
    int CompetingPages,
    string DetectionReason,
    string RecommendedAction,
    string EvidenceJson);
