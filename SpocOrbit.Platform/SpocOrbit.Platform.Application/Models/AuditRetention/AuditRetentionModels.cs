namespace SpocOrbit.Platform.Application.Models.AuditRetention;

// DG-ON-013 Flow 2: audit retention policy and cleanup.

public static class AuditRetentionRules
{
    // Server-side bounds (product values to confirm). The plan's audit_retention_days feature is the upper bound per organization.
    public const int MinSnapshotDays = 30;
    public const int MinComparisonDays = 30;
    public const int MinPageDataDays = 7;
    public const int AbsoluteMaxDays = 3650;
    public const int DefaultPageDataDays = 30;

    public const int CleanupBatchSize = 500;
    public const int MaxBatchesPerCategory = 20;
    public const int MaxRunAttempts = 3;
    public static readonly TimeSpan StaleRunAfter = TimeSpan.FromHours(1);
    public static readonly TimeSpan CleanupInterval = TimeSpan.FromDays(1);

    public const string RunRunning = "Running";
    public const string RunCompleted = "Completed";
    public const string RunFailed = "Failed";

    public const string SourceWebsite = "Website";
    public const string SourceOrganization = "Organization";
    public const string SourcePlanDefault = "PlanDefault";

    /// <summary>Field-level errors for a policy against the plan maximum (null = unlimited); empty when valid.</summary>
    public static IReadOnlyDictionary<string, string[]> Validate(RetentionPolicyValues v, long? planMaxDays)
    {
        var max = (int)Math.Min(planMaxDays ?? AbsoluteMaxDays, AbsoluteMaxDays);
        var errors = new Dictionary<string, string[]>();
        void Check(string field, int value, int min)
        {
            if (value < min || value > max)
            {
                errors[field] = new[] { $"Must be between {min} and {max} days for your plan." };
            }
        }
        Check("snapshotRetentionDays", v.SnapshotRetentionDays, MinSnapshotDays);
        Check("comparisonRetentionDays", v.ComparisonRetentionDays, MinComparisonDays);
        Check("pageDataRetentionDays", v.PageDataRetentionDays, MinPageDataDays);
        if (!errors.ContainsKey("pageDataRetentionDays") && !errors.ContainsKey("snapshotRetentionDays")
            && v.PageDataRetentionDays > v.SnapshotRetentionDays)
        {
            errors["pageDataRetentionDays"] = new[] { "Detailed page data cannot be kept longer than the audit snapshots." };
        }
        return errors;
    }

    /// <summary>Records older than the returned instants are eligible for cleanup.</summary>
    public static CleanupCutoffs Cutoffs(RetentionPolicyValues v, DateTimeOffset now) =>
        new(now.AddDays(-v.PageDataRetentionDays), now.AddDays(-v.ComparisonRetentionDays), now.AddDays(-v.SnapshotRetentionDays));

    public static string RunKey(Guid? policyWebsiteId, DateTimeOffset now) =>
        $"cleanup:{(policyWebsiteId?.ToString("N") ?? "org")}:{now.UtcDateTime:yyyyMMdd}";
}

public sealed record RetentionPolicyValues(int SnapshotRetentionDays, int PageDataRetentionDays, int ComparisonRetentionDays, bool AutoCleanupEnabled);

public sealed record CleanupCutoffs(DateTimeOffset PageData, DateTimeOffset Comparisons, DateTimeOffset Snapshots);

public sealed class RetentionPolicyRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid? WebsiteId { get; set; }
    public int SnapshotRetentionDays { get; set; }
    public int PageDataRetentionDays { get; set; }
    public int ComparisonRetentionDays { get; set; }
    public bool AutoCleanupEnabled { get; set; }
    public Guid? CreatedBy { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public RetentionPolicyValues ToValues() => new(SnapshotRetentionDays, PageDataRetentionDays, ComparisonRetentionDays, AutoCleanupEnabled);
}

public sealed class CleanupRunRow
{
    public Guid Id { get; set; }
    public Guid? WebsiteId { get; set; }
    public string Status { get; set; } = AuditRetentionRules.RunRunning;
    public int AttemptCount { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public int PagePurged { get; set; }
    public int ComparisonsDeleted { get; set; }
    public int SnapshotsArchived { get; set; }
    public string? Error { get; set; }
}

public sealed class EligibleCountsRow
{
    public int Pages { get; set; }
    public int Comparisons { get; set; }
    public int Snapshots { get; set; }
}

public sealed record AuditRetentionPolicyDto(
    Guid? Id, Guid? WebsiteId, string Source, int SnapshotRetentionDays, int PageDataRetentionDays, int ComparisonRetentionDays,
    bool AutoCleanupEnabled, long? PlanMaxDays, int MinSnapshotDays, int MinPageDataDays, int MinComparisonDays,
    DateTimeOffset? UpdatedAt, Guid? UpdatedBy);

public sealed record AuditRetentionInput(int SnapshotRetentionDays, int PageDataRetentionDays, int ComparisonRetentionDays, bool AutoCleanupEnabled);

public sealed record CleanupRunDto(
    Guid Id, Guid? WebsiteId, string Status, int Attempts, DateTimeOffset StartedAt, DateTimeOffset? CompletedAt,
    int PagesPurged, int ComparisonsDeleted, int SnapshotsArchived, string? Error);

public sealed record AuditCleanupStatusDto(
    bool AutoCleanupEnabled, CleanupRunDto? LastRun, DateTimeOffset? NextRunAt, int EligiblePages, int EligibleComparisons, int EligibleSnapshots);
