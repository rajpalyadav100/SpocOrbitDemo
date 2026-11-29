namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>How a finding's fingerprint compares between one crawl and the previous one for the
/// same website (DG-MON-001). Independent of FindingStatus/ProblemStatus — this is purely about
/// crawl-to-crawl presence, computed from immutable comparison history, never from live mutable
/// finding state.</summary>
public enum ComparisonClassification
{
    /// <summary>The very first crawl for this website (or the first since this feature went live) —
    /// nothing to compare against, so nothing is flagged New. Existing technical debt at the time
    /// monitoring starts is never presented as a regression.</summary>
    Baseline = 0,
    /// <summary>Present now, wasn't present in the previous crawl, and has never been seen before.</summary>
    New = 1,
    /// <summary>Was present in the previous crawl, no longer detected now.</summary>
    Resolved = 2,
    /// <summary>Present in both the previous crawl and this one — no change.</summary>
    Unchanged = 3,
    /// <summary>Was seen before, absent from the immediately preceding crawl, and has reappeared.</summary>
    Regressed = 4,
    /// <summary>BE-PROB-001: was present in the previous crawl, absent now, but its page was not checked
    /// again (not crawled, fetch failed, accessibility scan failed/skipped) — so it is not known to be fixed.
    /// Kept in the "previous" set until the page is checked again or Problems:NotRecheckedMaxCrawls passes.</summary>
    NotRechecked = 5
}
