namespace SpocOrbit.Platform.Application.Models.Monitoring;

// ---- Persistence rows ----

/// <summary>A single fingerprint's classification within one crawl's comparison. Also doubles as the
/// "snapshot" the next crawl's comparison reads as its "previous" set (see V015 migration comment).</summary>
public sealed class ComparisonItemRow
{
    public string Source { get; set; } = string.Empty;
    public Guid FindingId { get; set; }
    public string Fingerprint { get; set; } = string.Empty;
    public string RuleCode { get; set; } = string.Empty;
    public string Classification { get; set; } = string.Empty;
    /// <summary>Severity at classification time (SeoSeverity/A11ySeverity numeric space — both
    /// agree Info=0/Warning=1/Error=2). Added for DG-MON-002's critical-alert rule.</summary>
    public int Severity { get; set; }
}

public sealed class ComparisonSummaryRow
{
    public Guid Id { get; set; }
    public Guid CrawlJobId { get; set; }
    public Guid? PreviousCrawlJobId { get; set; }
    public bool IsBaseline { get; set; }
    public int NewCount { get; set; }
    public int ResolvedCount { get; set; }
    public int UnchangedCount { get; set; }
    public int RegressedCount { get; set; }
    public int BaselineCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>BE-PROB-001: for a previously-current finding that this crawl did not detect — was its page checked again
/// in this crawl, and how many crawls in a row it has already gone unchecked.</summary>
public sealed class AbsentFindingStateRow
{
    public string Source { get; set; } = string.Empty;
    public Guid FindingId { get; set; }
    public bool PageRechecked { get; set; }
    public int NotRecheckedCrawls { get; set; }
}

/// <summary>What a crawl's own findings look like right after that crawl finished — the raw input
/// to comparison, read once, right after the crawl's own upserts (see RegressionEngineService).</summary>
public sealed record CurrentFindingRow(string Source, Guid FindingId, string Fingerprint, string RuleCode, DateTimeOffset FirstSeenAt, int Severity);

// ---- API DTOs ----

public sealed record ComparisonItemDto(string Source, Guid FindingId, string Fingerprint, string RuleCode, string Classification);

public sealed record ComparisonSummaryDto(
    Guid Id, Guid CrawlJobId, Guid? PreviousCrawlJobId, bool IsBaseline,
    int NewCount, int ResolvedCount, int UnchangedCount, int RegressedCount, int BaselineCount,
    DateTimeOffset CreatedAt);

public sealed record ComparisonDetailDto(ComparisonSummaryDto Summary, IReadOnlyList<ComparisonItemDto> Items);
