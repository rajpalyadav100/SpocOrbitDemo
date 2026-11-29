using System.Globalization;
using SpocOrbit.Platform.Application.Models.Problems;

namespace SpocOrbit.Platform.Application.Problems;

/// <summary>Server-generated, plain-language reason a problem has its change status (BE-PROB-001). Pure, so the
/// wording is unit-tested without a database. Dates are UTC; "Resolved" here means "not detected in the latest
/// scan" — a verified fix is a separate (workflow) status.</summary>
public static class ChangeExplanations
{
    public static string Build(string? changeStatus, DateTimeOffset firstSeenAt, DateTimeOffset lastSeenAt,
        int consecutiveCrawls, IReadOnlyList<ProblemHistoryRow> history)
    {
        var first = Date(firstSeenAt);
        var last = Date(lastSeenAt);
        var latestScan = history.Count > 0 ? Date(history[0].CompletedAt) : last;

        return changeStatus switch
        {
            "Baseline" => $"Found in the first scan of this website on {first}.",
            "New" => $"First found in the scan completed on {last}. It wasn't present in any earlier scan.",
            "Unchanged" => $"Still present. Found in {consecutiveCrawls} scans in a row since {first}.",
            "Regressed" => RegressedText(last, history),
            "Resolved" => $"Not found in the scan on {latestScan}. The page was checked again.",
            "NotRechecked" => $"The page wasn't checked in the latest scan, so this result is from {last}.",
            _ => "This result has not been compared with an earlier scan yet."
        };
    }

    private static string RegressedText(string last, IReadOnlyList<ProblemHistoryRow> history)
    {
        var lastAbsent = history.FirstOrDefault(h => h.Detected == "NotDetected");
        return lastAbsent is null
            ? $"Came back in the scan on {last}."
            : $"Came back in the scan on {last}. It was last absent on {Date(lastAbsent.CompletedAt)}.";
    }

    private static string Date(DateTimeOffset value) => value.UtcDateTime.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
}
