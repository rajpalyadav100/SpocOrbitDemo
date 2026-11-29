namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>
/// DG-ON-013: the user's review decision for an issue, kept independently of <see cref="IssueLifecycleState"/>
/// (persisted as its name). It is never changed by the lifecycle engine, including when an issue reappears.
/// GAP-18: this is the unified issue status (Open, InReview, Accepted, Ignored, Fixed) set from every tab; <see cref="None"/> is the legacy name of Open.
/// </summary>
public enum IssueReviewStatus
{
    /// <summary>Legacy (pre-GAP-18) name of <see cref="Open"/>; still read and accepted.</summary>
    None = 0,
    InReview = 1,
    Accepted = 2,
    Ignored = 3,

    /// <summary>GAP-18: no user decision yet (replaces <see cref="None"/>).</summary>
    Open = 4,

    /// <summary>GAP-18: marked fixed by a user, not yet verified (Resolved only follows a passed verification).</summary>
    Fixed = 5
}
