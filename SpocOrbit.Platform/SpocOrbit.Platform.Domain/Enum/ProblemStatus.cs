namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>Derived, dashboard-facing status — richer than the underlying FindingStatus (Open/
/// Resolved/Ignored). "New" and "Regressed" are both stored as FindingStatus.Open underneath;
/// this is what actually distinguishes "just found" from "came back after being fixed".</summary>
public enum ProblemStatus
{
    /// <summary>Open, seen for the first time (first_seen_at == last_seen_at).</summary>
    New = 0,
    /// <summary>Open, seen across more than one scan, never resolved.</summary>
    Confirmed = 1,
    /// <summary>Open again after previously being marked Resolved.</summary>
    Regressed = 2,
    Resolved = 3,
    Ignored = 4
}
