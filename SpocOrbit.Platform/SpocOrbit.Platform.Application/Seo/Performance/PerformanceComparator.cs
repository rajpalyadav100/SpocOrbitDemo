using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Seo.Performance;

/// <summary>
/// DG-ON-012 Flow 2: pure before/after comparison of two measurements of the same page. A baseline and an updated value are only compared when they are the same metric, the same device
/// and the same measurement type (Lab is never compared with Field) from the same provider; anything else is reported as Unavailable with a reason, never as a difference. For every metric
/// except the score a lower value is better. The percentage is only calculated when the baseline is not zero (otherwise it is null, never infinity or 0).
/// </summary>
public static class PerformanceComparator
{
    private const int ValueDecimals = 4;

    /// <summary>Compares the baseline and updated metric rows (one per device, measurement type and metric each). <paramref name="newRow"/> supplies a row pre-filled with the page, audit and plan context.</summary>
    public static IReadOnlyList<FixComparisonRow> Compare(IReadOnlyList<PerformanceMetricRow> baseline, IReadOnlyList<PerformanceMetricRow> updated, Func<FixComparisonRow> newRow)
    {
        var keys = baseline.Select(Key).Concat(updated.Select(Key)).Distinct()
            .OrderBy(k => k.Device, StringComparer.Ordinal).ThenBy(k => k.Type, StringComparer.Ordinal).ThenBy(k => MetricOrder(k.Metric)).ToList();

        var rows = new List<FixComparisonRow>(keys.Count);
        foreach (var key in keys)
        {
            var b = baseline.FirstOrDefault(m => Key(m) == key);
            var u = updated.FirstOrDefault(m => Key(m) == key);
            var row = newRow();
            row.MetricCode = key.Metric;
            row.Device = key.Device;
            row.MeasurementType = key.Type;
            row.BaselineValue = b?.MetricValue;
            row.UpdatedValue = u?.MetricValue;
            row.BaselineMeasurementType = b?.MeasurementType;
            row.UpdatedMeasurementType = u?.MeasurementType;
            row.BaselineProvider = b?.Provider;
            row.UpdatedProvider = u?.Provider;
            row.BaselineMeasuredAt = b?.MeasuredAt;
            row.UpdatedMeasuredAt = u?.MeasuredAt;

            if (b is null || u is null)
            {
                row.Outcome = PerformanceComparisonOutcomes.Unavailable;
                row.UnavailableReason = b is null
                    ? $"No baseline {key.Type} {key.Metric} measurement for {key.Device}."
                    : $"No updated {key.Type} {key.Metric} measurement for {key.Device}.";
            }
            else if (!string.Equals(b.Provider, u.Provider, StringComparison.OrdinalIgnoreCase))
            {
                row.Outcome = PerformanceComparisonOutcomes.Unavailable;
                row.UnavailableReason = "The baseline and updated measurements come from different providers, so they are not directly comparable.";
            }
            else
            {
                Fill(row, key.Metric, b.MetricValue, u.MetricValue);
            }
            rows.Add(row);
        }
        return rows;
    }

    /// <summary>Whether a higher value is the better one (only the provider score).</summary>
    public static bool HigherIsBetter(string metricCode) => metricCode == PerformanceMetricCodes.Score;

    private static void Fill(FixComparisonRow row, string metric, decimal baseline, decimal updated)
    {
        var difference = Math.Round(updated - baseline, ValueDecimals);
        row.Difference = difference;
        // Positive = better. The sign of the difference alone says nothing for "lower is better" metrics, so the direction is applied here.
        var gain = HigherIsBetter(metric) ? updated - baseline : baseline - updated;
        row.ImprovementPercent = baseline == 0m ? null : Math.Round(gain / baseline * 100m, 2);
        row.Outcome = difference == 0m ? PerformanceComparisonOutcomes.Unchanged : gain > 0m ? PerformanceComparisonOutcomes.Improved : PerformanceComparisonOutcomes.Regressed;
    }

    private static (string Device, string Type, string Metric) Key(PerformanceMetricRow m) => (m.Device, m.MeasurementType, m.MetricCode);

    private static int MetricOrder(string code)
    {
        for (var i = 0; i < PerformanceMetricCodes.All.Count; i++)
        {
            if (PerformanceMetricCodes.All[i] == code) return i;
        }
        return int.MaxValue;
    }
}
