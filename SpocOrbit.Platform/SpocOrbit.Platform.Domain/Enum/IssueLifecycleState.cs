namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>DG-ON-013: automatic, deterministic lifecycle classification of an SEO issue (persisted as its name).</summary>
public enum IssueLifecycleState
{
    /// <summary>Detected for the first time.</summary>
    New = 0,
    /// <summary>Still present without a qualifying regression.</summary>
    Persistent = 1,
    /// <summary>Previously detected, no longer present.</summary>
    Resolved = 2,
    /// <summary>Previously resolved issue that has reappeared.</summary>
    Regressed = 3
}
