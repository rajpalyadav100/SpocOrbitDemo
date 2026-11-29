namespace SpocOrbit.Platform.Application.Cms;

/// <summary>BE-ON-015: action names written to <c>cms_audit_events</c> (persisted strings; treat as a contract once shipped).</summary>
public static class CmsAuditActions
{
    public const string ConnectionCreated = "ConnectionCreated";
    public const string ConnectionUpdated = "ConnectionUpdated";
    public const string ConnectionTested = "ConnectionTested";
    public const string ConnectionDisabled = "ConnectionDisabled";
    public const string ConnectionEnabled = "ConnectionEnabled";
    public const string ConnectionDisconnected = "ConnectionDisconnected";
    public const string RecommendationSelected = "RecommendationSelected";
    public const string PreviewGenerated = "PreviewGenerated";
    public const string PreviewRefreshed = "PreviewRefreshed";
    public const string ApprovalGranted = "ApprovalGranted";
    public const string PublishingRequested = "PublishingRequested";
    public const string PublishingStarted = "PublishingStarted";
    public const string PublishingSucceeded = "PublishingSucceeded";
    public const string PublishingPartiallySucceeded = "PublishingPartiallySucceeded";
    public const string PublishingFailed = "PublishingFailed";
    public const string PublishingConflict = "PublishingConflict";
    public const string RollbackRequested = "RollbackRequested";
    public const string RollbackBlocked = "RollbackBlocked";
    public const string RollbackSucceeded = "RollbackSucceeded";
    public const string RollbackFailed = "RollbackFailed";

    public const string ResultSuccess = "Success";
    public const string ResultFailed = "Failed";
    public const string ResultBlocked = "Blocked";
}
