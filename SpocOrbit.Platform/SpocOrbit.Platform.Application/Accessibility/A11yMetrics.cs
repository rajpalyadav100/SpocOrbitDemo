using System.Diagnostics.Metrics;

namespace SpocOrbit.Platform.Application.Accessibility;

/// <summary>
/// BE-A11Y-001 monitoring signals. Published through <see cref="System.Diagnostics.Metrics"/> so any
/// OpenTelemetry/Application Insights exporter can pick up the <c>SpocOrbit.Accessibility</c> meter later;
/// nothing here depends on a specific sink. Tag values are IDs/codes only — never HTML, selectors or page text.
/// </summary>
public static class A11yMetrics
{
    public const string MeterName = "SpocOrbit.Accessibility";

    private static readonly Meter Meter = new(MeterName);

    private static readonly Histogram<long> ScanDuration = Meter.CreateHistogram<long>("a11y.scan.duration_ms", "ms");
    private static readonly Counter<long> ScanFailed = Meter.CreateCounter<long>("a11y.scan.failed");
    private static readonly Counter<long> FindingsWritten = Meter.CreateCounter<long>("a11y.findings.written");
    private static readonly Counter<long> UnmappedRule = Meter.CreateCounter<long>("a11y.unmapped_rule");
    private static readonly Counter<long> ResultDropped = Meter.CreateCounter<long>("a11y.result.dropped");

    public static void RecordScan(long durationMs, Guid websiteId, string outcome) =>
        ScanDuration.Record(durationMs,
            new KeyValuePair<string, object?>("websiteId", websiteId),
            new KeyValuePair<string, object?>("outcome", outcome));

    public static void RecordFailure(string errorCode) =>
        ScanFailed.Add(1, new KeyValuePair<string, object?>("errorCode", errorCode));

    public static void RecordFindingWritten(string severity, string reviewType) =>
        FindingsWritten.Add(1,
            new KeyValuePair<string, object?>("severity", severity),
            new KeyValuePair<string, object?>("reviewType", reviewType));

    public static void RecordUnmapped(string axeRuleId) =>
        UnmappedRule.Add(1, new KeyValuePair<string, object?>("axeRuleId", axeRuleId));

    public static void RecordDropped(string reason, long count) =>
        ResultDropped.Add(count, new KeyValuePair<string, object?>("reason", reason));
}
