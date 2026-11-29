namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>User-driven workflow state for a fix recommendation — separate from the system-computed
/// <c>RequiresManualReview</c> flag (which comes from confidence). A user can mark any fix, even a
/// high-confidence one, for review by a teammate.</summary>
public enum FixReviewStatus
{
    Suggested = 0,
    MarkedForReview = 1,
    Dismissed = 2
}
