using SpocOrbit.Platform.Domain.Constants;

namespace SpocOrbit.Platform.Application.Seo;

/// <summary>
/// GAP-14: the On-Page metered feature codes. They alias the persisted <see cref="FeatureCodes"/> values (nothing is renamed).
/// D2: for these codes a missing plan row means "not included in the plan" (blocked), not unlimited.
/// </summary>
public static class OnPageFeatureCodes
{
    /// <summary>Codes consumed per UTC month (counter in <c>usage_counters</c>, reset each month).</summary>
    public static readonly IReadOnlyList<string> Monthly = new[]
    {
        FeatureCodes.OnPagePagesPerMonth,
        FeatureCodes.OnPagePerformancePages,
        FeatureCodes.OnPageAiCredits,
        FeatureCodes.OnPageReportsPerMonth,
        FeatureCodes.OnPageReportExportsPerMonth,
        FeatureCodes.OnPageCmsChangesPerMonth
    };

    /// <summary>Codes measured as a live count of existing rows (never reset).</summary>
    public static readonly IReadOnlyList<string> LiveCount = new[]
    {
        FeatureCodes.OnPageKeywordMappings
    };

    private static readonly HashSet<string> MeteredSet = new(Monthly.Concat(LiveCount), StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> MonthlySet = new(Monthly, StringComparer.OrdinalIgnoreCase);

    /// <summary>True for every On-Page metered code (monthly or live count).</summary>
    public static bool IsMetered(string featureCode) => MeteredSet.Contains(featureCode);

    /// <summary>True for the codes that reset each UTC month.</summary>
    public static bool IsMonthly(string featureCode) => MonthlySet.Contains(featureCode);
}
