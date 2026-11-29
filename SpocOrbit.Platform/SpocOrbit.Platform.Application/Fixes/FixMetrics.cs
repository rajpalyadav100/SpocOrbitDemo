using System.Diagnostics.Metrics;

namespace SpocOrbit.Platform.Application.Fixes;

/// <summary>BE-FIX-001 monitoring signals (same approach as <c>ProblemMetrics</c>). Tags are template keys, bands and
/// counts only — never snippets, code, notes or URLs.</summary>
public static class FixMetrics
{
    public const string MeterName = "SpocOrbit.Fixes";

    private static readonly Meter Meter = new(MeterName);
    private static readonly Counter<long> Generated = Meter.CreateCounter<long>("fix.generated");
    private static readonly Histogram<long> GenerationDuration = Meter.CreateHistogram<long>("fix.generation.duration_ms", "ms");
    private static readonly Counter<long> Rejected = Meter.CreateCounter<long>("fix.generation.rejected");
    private static readonly Counter<long> UnsafeEvidence = Meter.CreateCounter<long>("fix.unsafe_evidence");
    private static readonly Counter<long> Copied = Meter.CreateCounter<long>("fix.copied");
    private static readonly Counter<long> ReviewMarked = Meter.CreateCounter<long>("fix.review.marked");
    private static readonly Counter<long> ReviewCleared = Meter.CreateCounter<long>("fix.review.cleared");
    private static readonly Counter<long> NoTemplate = Meter.CreateCounter<long>("fix.no_template");

    public static void RecordGenerated(string templateKey, string band, string reviewRequirement, long durationMs)
    {
        Generated.Add(1,
            new KeyValuePair<string, object?>("templateKey", templateKey),
            new KeyValuePair<string, object?>("band", band),
            new KeyValuePair<string, object?>("reviewRequirement", reviewRequirement));
        GenerationDuration.Record(durationMs, new KeyValuePair<string, object?>("templateKey", templateKey));
    }

    public static void RecordRejected(string templateKey, string rule) =>
        Rejected.Add(1, new KeyValuePair<string, object?>("templateKey", templateKey), new KeyValuePair<string, object?>("rule", rule));

    public static void RecordUnsafeEvidence(string templateKey) =>
        UnsafeEvidence.Add(1, new KeyValuePair<string, object?>("templateKey", templateKey));

    public static void RecordCopied(string templateKey, string band) =>
        Copied.Add(1, new KeyValuePair<string, object?>("templateKey", templateKey), new KeyValuePair<string, object?>("band", band));

    public static void RecordReviewMarked() => ReviewMarked.Add(1);
    public static void RecordReviewCleared() => ReviewCleared.Add(1);

    public static void RecordNoTemplate(string ruleCode) =>
        NoTemplate.Add(1, new KeyValuePair<string, object?>("ruleCode", ruleCode));
}
