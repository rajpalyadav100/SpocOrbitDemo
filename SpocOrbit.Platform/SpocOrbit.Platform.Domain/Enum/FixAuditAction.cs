namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>Every fix-related action gets audit-logged (DG-FIX-001 cloud task: "audit all fix actions").</summary>
public enum FixAuditAction
{
    Generated = 0,
    Viewed = 1,
    Copied = 2,
    MarkedForReview = 3,
    Dismissed = 4
}
