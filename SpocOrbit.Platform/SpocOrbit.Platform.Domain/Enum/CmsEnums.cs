namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>BE-ON-015: CMS providers the platform can publish to. Persisted as the enum name (NVARCHAR). Only WordPress is implemented; others need explicit approval.</summary>
public enum CmsProvider
{
    WordPress
}

/// <summary>BE-ON-015: lifecycle of a CMS connection (persisted as the enum name).</summary>
public enum CmsConnectionStatus
{
    Pending,
    Connected,
    Failed,
    Disabled,
    Disconnected
}

/// <summary>BE-ON-015: the CMS fields a change may touch. Anything else is rejected before a CMS call (persisted as the enum name).</summary>
public enum CmsChangeType
{
    PageTitle,
    MetaDescription
}

/// <summary>BE-ON-015: status of one CMS change application (persisted as the enum name).</summary>
public enum CmsChangeStatus
{
    Draft,
    PendingApproval,
    Approved,
    Queued,
    Processing,
    Applied,
    PartiallyApplied,
    Failed,
    ConflictDetected,
    Cancelled,
    RollbackPending,
    RolledBack,
    RollbackFailed
}
