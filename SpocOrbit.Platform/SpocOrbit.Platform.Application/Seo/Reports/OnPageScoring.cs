namespace SpocOrbit.Platform.Application.Seo.Reports;

/// <summary>
/// DG-ON-014: the report-time scoring rules. Section scores are derived when a report is built from the same data the audit APIs return; they are never
/// fabricated (a section without enough data scores null = "Unavailable"). The overall score is also stored on each audit snapshot when it is created
/// (AuditSnapshotRepository.CreateSnapshotAsync) so the dashboard's SEO health can read it; that SQL mirrors <see cref="OverallScore"/>. Snapshots created
/// before that change keep a null stored score (the table is immutable); reports still derive it here.
///
/// Overall score = 100 - 10 x (weighted issues per crawled page), clamped to 0..100, where an issue weighs Critical 10, High 5, Medium 2, Low 0.5.
/// Section scores (0..100): Technical uses the same density with Error 5 / Warning 2 / Info 0.5; Metadata is the average coverage of title, meta description and H1;
/// Content is the audit's content quality score; Links is the share of healthy internal links minus an orphan penalty; Sitemap is the share of valid sitemap URLs
/// (warnings count half); Performance is the average provider score of the measured devices.
/// Critical severity: the audit classifies findings as High/Medium/Low only, so a report treats a High finding in the Indexability category (a page that cannot be
/// indexed) as Critical. The total is unchanged; only the split between Critical and High differs from the snapshot.
/// </summary>
public static class OnPageScoring
{
    public const string Method = "weighted-severity-density-v1";
    public const string CriticalCategory = "Indexability";

    private const double Critical = 10, High = 5, Medium = 2, Low = 0.5, DensityFactor = 10;

    public static bool IsCriticalCategory(string? category) =>
        string.Equals(category, CriticalCategory, StringComparison.OrdinalIgnoreCase);

    /// <summary>The label of an issue in a report: a High finding in the Indexability category is Critical, everything else keeps the audit's label.</summary>
    public static string SeverityLabel(string severity, string? category) =>
        string.Equals(severity, "High", StringComparison.OrdinalIgnoreCase) && IsCriticalCategory(category) ? "Critical" : severity;

    /// <summary>Splits the audit's counts: <paramref name="criticalHigh"/> High findings in the critical category move from High to Critical.</summary>
    public static (int Critical, int High) SplitCritical(int snapshotCritical, int snapshotHigh, int criticalHigh)
    {
        var moved = Math.Clamp(criticalHigh, 0, Math.Max(0, snapshotHigh));
        return (snapshotCritical + moved, snapshotHigh - moved);
    }

    public static decimal OverallScore(int pages, int critical, int high, int medium, int low) =>
        Density(pages, Critical * critical + High * high + Medium * medium + Low * low);

    /// <summary>Technical SEO: errors weigh like High, warnings like Medium, info like Low. Null when nothing was analyzed.</summary>
    public static decimal? TechnicalScore(int pagesAnalyzed, int errors, int warnings, int info) =>
        pagesAnalyzed <= 0 ? null : Density(pagesAnalyzed, High * errors + Medium * warnings + Low * info);

    /// <summary>Metadata: the average coverage (0..100) of title, meta description and H1 over the analyzed pages. Null when no page was analyzed.</summary>
    public static decimal? MetadataScore(int pagesAnalyzed, int withTitle, int withMetaDescription, int withH1)
    {
        if (pagesAnalyzed <= 0) return null;
        double Share(int n) => Math.Clamp(n, 0, pagesAnalyzed) / (double)pagesAnalyzed;
        return Clamp(100 * (Share(withTitle) + Share(withMetaDescription) + Share(withH1)) / 3);
    }

    /// <summary>Content: the audit's own 0..100 content quality score; null when it was not calculated.</summary>
    public static decimal? ContentScore(double? contentQualityScore) =>
        contentQualityScore is { } v ? Clamp(v) : null;

    /// <summary>Links: 100 minus the share of broken (full) and redirecting (half) internal links minus half the share of orphan candidates over the pages. Null without any internal link or page.</summary>
    public static decimal? LinksScore(int totalInternalLinks, int broken, int redirecting, int orphanCandidates, int pages)
    {
        if (totalInternalLinks <= 0 && pages <= 0) return null;
        var linkPenalty = totalInternalLinks <= 0 ? 0 : 100.0 * (broken + 0.5 * redirecting) / totalInternalLinks;
        var orphanPenalty = pages <= 0 ? 0 : 50.0 * orphanCandidates / pages;
        return Clamp(100 - linkPenalty - orphanPenalty);
    }

    /// <summary>Sitemap: valid URLs (plus half the warnings) over all sitemap URLs. Null when no sitemap URL was found.</summary>
    public static decimal? SitemapScore(int totalUrls, int validUrls, int warningUrls) =>
        totalUrls <= 0 ? null : Clamp(100.0 * (validUrls + 0.5 * warningUrls) / totalUrls);

    /// <summary>Performance: the average provider score of the devices that were measured. Null when none was.</summary>
    public static decimal? PerformanceScore(decimal? mobile, decimal? desktop)
    {
        var values = new[] { mobile, desktop }.Where(v => v.HasValue).Select(v => (double)v!.Value).ToList();
        return values.Count == 0 ? null : Clamp(values.Average());
    }

    /// <summary>Points gained or lost against the previous audit; null when either score is unknown.</summary>
    public static decimal? Change(decimal? current, decimal? previous) =>
        current is { } c && previous is { } p ? c - p : null;

    private static decimal Density(int pages, double weighted) =>
        Clamp(100 - DensityFactor * weighted / Math.Max(1, pages));

    private static decimal Clamp(double score) => Math.Round((decimal)Math.Clamp(score, 0, 100), 0, MidpointRounding.AwayFromZero);
}
