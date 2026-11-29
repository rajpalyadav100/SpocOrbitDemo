using System.Diagnostics.Metrics;

namespace SpocOrbit.Platform.Application.Verification;

/// <summary>BE-FIX-002 monitoring signals (same approach as <c>FixMetrics</c>). Tags are strategies, outcomes and reason
/// codes only — never URLs, evidence or user data.</summary>
public static class VerificationMetrics
{
    public const string MeterName = "SpocOrbit.Verification";

    private static readonly Meter Meter = new(MeterName);
    private static readonly Counter<long> Requested = Meter.CreateCounter<long>("verification.requested");
    private static readonly Counter<long> Completed = Meter.CreateCounter<long>("verification.completed");
    private static readonly Histogram<long> Duration = Meter.CreateHistogram<long>("verification.duration_ms", "ms");
    private static readonly Counter<long> Resolved = Meter.CreateCounter<long>("verification.problem_resolved");
    private static readonly Counter<long> Reopened = Meter.CreateCounter<long>("verification.problem_reopened");
    private static readonly Counter<long> Rejected = Meter.CreateCounter<long>("verification.resolution_rejected");
    private static readonly Counter<long> Retried = Meter.CreateCounter<long>("verification.retried");
    private static readonly Counter<long> Expired = Meter.CreateCounter<long>("verification.expired");
    private static readonly Counter<long> CacheHint = Meter.CreateCounter<long>("verification.cache_hint");

    public static void RecordRequested(string strategy, bool alreadyRunning) =>
        Requested.Add(1, Tag("strategy", strategy), Tag("alreadyRunning", alreadyRunning));

    public static void RecordCompleted(string strategy, string outcome, string? reason, long durationMs)
    {
        Completed.Add(1, Tag("strategy", strategy), Tag("outcome", outcome), Tag("reason", reason ?? "none"));
        Duration.Record(durationMs, Tag("strategy", strategy));
    }

    public static void RecordResolved(string strategy) => Resolved.Add(1, Tag("strategy", strategy));
    public static void RecordReopened(string reason) => Reopened.Add(1, Tag("reason", reason));
    public static void RecordRejected() => Rejected.Add(1);
    public static void RecordRetried(string strategy) => Retried.Add(1, Tag("strategy", strategy));
    public static void RecordExpired(string strategy) => Expired.Add(1, Tag("strategy", strategy));
    public static void RecordCacheHint(string strategy) => CacheHint.Add(1, Tag("strategy", strategy));

    private static KeyValuePair<string, object?> Tag(string key, object? value) => new(key, value);
}
