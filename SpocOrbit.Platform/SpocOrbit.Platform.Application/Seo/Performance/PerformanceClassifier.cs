using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Performance;

/// <summary>
/// DG-ON-012.F1.3: classification of a metric value against the published Core Web Vitals thresholds (LCP 2.5 s / 4 s, INP 200 ms / 500 ms, CLS 0.1 / 0.25; the boundary value
/// belongs to the better class). The provider's own performance score is always used as is: no alternative score is calculated here. Metrics without a Core Web Vitals
/// threshold are classified only when the provider supplied its own category; a missing value has no rating (null). Pure.
/// </summary>
public static class PerformanceClassifier
{
    public const decimal LcpGoodMs = 2500m, LcpPoorMs = 4000m;
    public const decimal InpGoodMs = 200m, InpPoorMs = 500m;
    public const decimal ClsGood = 0.1m, ClsPoor = 0.25m;
    /// <summary>DG-ON-012: Lighthouse Total Blocking Time bands (200 ms / 600 ms). TBT is not a Core Web Vital, so it is rated only for display and never raises a metric issue.</summary>
    public const decimal TbtGoodMs = 200m, TbtPoorMs = 600m;

    /// <summary>Rating for LCP, INP or CLS from the value; null for other metrics or a missing value.</summary>
    public static PerformanceRating? Classify(string metricCode, decimal? value)
    {
        if (value is null) return null;
        return metricCode switch
        {
            PerformanceMetricCodes.Lcp => Bucket(value.Value, LcpGoodMs, LcpPoorMs),
            PerformanceMetricCodes.Inp => Bucket(value.Value, InpGoodMs, InpPoorMs),
            PerformanceMetricCodes.Cls => Bucket(value.Value, ClsGood, ClsPoor),
            _ => null
        };
    }

    /// <summary>Rating to store: the threshold classification for LCP/INP/CLS, the Lighthouse bands for TBT, otherwise the provider's category when it gave one.</summary>
    public static string? RatingFor(string metricCode, decimal value, string? providerCategory) =>
        (Classify(metricCode, value)
         ?? (metricCode == PerformanceMetricCodes.Tbt ? Bucket(value, TbtGoodMs, TbtPoorMs) : (PerformanceRating?)null)
         ?? FromProviderCategory(providerCategory))?.ToString();

    /// <summary>Maps CrUX / PageSpeed categories (FAST, AVERAGE, SLOW and their equivalents) to a rating.</summary>
    public static PerformanceRating? FromProviderCategory(string? category) => category?.Trim().ToUpperInvariant() switch
    {
        "FAST" or "GOOD" => PerformanceRating.Good,
        "AVERAGE" or "NEEDS_IMPROVEMENT" => PerformanceRating.NeedsImprovement,
        "SLOW" or "POOR" => PerformanceRating.Poor,
        _ => null
    };

    /// <summary>Display name of a metric code.</summary>
    public static string MetricName(string code) => code switch
    {
        PerformanceMetricCodes.Score => "Performance score",
        PerformanceMetricCodes.Lcp => "Largest Contentful Paint",
        PerformanceMetricCodes.Inp => "Interaction to Next Paint",
        PerformanceMetricCodes.Cls => "Cumulative Layout Shift",
        PerformanceMetricCodes.Fcp => "First Contentful Paint",
        PerformanceMetricCodes.Ttfb => "Time to First Byte",
        PerformanceMetricCodes.SpeedIndex => "Speed Index",
        PerformanceMetricCodes.Tbt => "Total Blocking Time",
        _ => code
    };

    /// <summary>Unit of a metric code: milliseconds, points for the score, empty for the unitless CLS.</summary>
    public static string MetricUnit(string code) => code switch
    {
        PerformanceMetricCodes.Score => "points",
        PerformanceMetricCodes.Cls => string.Empty,
        _ => "ms"
    };

    /// <summary>1 Good, 2 NeedsImprovement, 3 Poor (the worst of several ratings); null when there is none.</summary>
    public static int? Rank(PerformanceRating? rating) => rating is null ? null : (int)rating.Value + 1;

    public static string? FromRank(int? rank) => rank switch
    {
        1 => nameof(PerformanceRating.Good),
        2 => nameof(PerformanceRating.NeedsImprovement),
        3 => nameof(PerformanceRating.Poor),
        _ => null
    };

    private static PerformanceRating Bucket(decimal value, decimal good, decimal poor) =>
        value <= good ? PerformanceRating.Good : value <= poor ? PerformanceRating.NeedsImprovement : PerformanceRating.Poor;
}
