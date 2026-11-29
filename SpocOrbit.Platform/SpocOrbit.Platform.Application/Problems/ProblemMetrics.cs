using System.Diagnostics.Metrics;

namespace SpocOrbit.Platform.Application.Problems;

/// <summary>BE-PROB-001 monitoring signals on a <see cref="System.Diagnostics.Metrics"/> meter (same approach as
/// <c>A11yMetrics</c>; no exporter is wired in this repo yet). Tags are operation names and counts only —
/// never filter values, URLs or evidence.</summary>
public static class ProblemMetrics
{
    public const string MeterName = "SpocOrbit.Problems";

    private static readonly Meter Meter = new(MeterName);
    private static readonly Histogram<long> QueryDuration = Meter.CreateHistogram<long>("problems.query.duration_ms", "ms");
    private static readonly Counter<long> OffsetRejected = Meter.CreateCounter<long>("problems.offset.rejected");
    private static readonly Histogram<long> ClassifierDuration = Meter.CreateHistogram<long>("problems.classifier.duration_ms", "ms");
    private static readonly Counter<long> ClassifierRows = Meter.CreateCounter<long>("problems.classifier.rows");
    private static readonly Counter<long> ClassifierFailed = Meter.CreateCounter<long>("problems.classifier.failed");

    public static void RecordQuery(string operation, long durationMs, bool hasSearch, bool cacheHit) =>
        QueryDuration.Record(durationMs,
            new KeyValuePair<string, object?>("operation", operation),
            new KeyValuePair<string, object?>("hasSearch", hasSearch),
            new KeyValuePair<string, object?>("cacheHit", cacheHit));

    public static void RecordOffsetRejected() => OffsetRejected.Add(1);

    public static void RecordClassifier(long durationMs, string changeStatus, int rows)
    {
        ClassifierDuration.Record(durationMs);
        ClassifierRows.Add(rows, new KeyValuePair<string, object?>("changeStatus", changeStatus));
    }

    public static void RecordClassifierFailed() => ClassifierFailed.Add(1);
}
