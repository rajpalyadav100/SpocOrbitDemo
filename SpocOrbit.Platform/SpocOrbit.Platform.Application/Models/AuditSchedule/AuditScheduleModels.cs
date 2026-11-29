namespace SpocOrbit.Platform.Application.Models.AuditSchedule;

// DG-ON-013 Flow 2: recurring audit schedules (reuses crawl_schedules; one schedule per website).

public static class AuditScheduleRules
{
    public const string Active = "Active";
    public const string Disabled = "Disabled";
    public const string Archived = "Archived";
    public const string ScopeAll = "All";
    public const string ScopeSelected = "Selected";

    public const int MaxNameLength = 150;
    public const int MaxSelectedPages = 50;
    /// <summary>Consecutive failed scheduled runs before the schedule disables itself (and notifies via last-run status).</summary>
    public const int MaxConsecutiveFailures = 5;

    public const string RunSuccess = "Success";
    public const string RunSkipped = "Skipped";
    public const string RunFailed = "Failed";

    /// <summary>GAP-30: Monthly added (day of month 1-28).</summary>
    public static readonly string[] Frequencies = { "Daily", "Weekly", "Monthly" };
    public static readonly string[] PageScopes = { ScopeAll, ScopeSelected };
    public static readonly string[] SettableStatuses = { Active, Disabled };
}

// ---- Dapper rows ----

public sealed class AuditScheduleRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public string? WebsiteName { get; set; }
    public string? Name { get; set; }
    public int Frequency { get; set; }
    public bool Enabled { get; set; }
    public string Status { get; set; } = AuditScheduleRules.Active;
    public string Timezone { get; set; } = "UTC";
    public int? DayOfWeek { get; set; }
    /// <summary>GAP-30: 1-28 for Monthly schedules, otherwise null.</summary>
    public int? DayOfMonth { get; set; }
    public TimeSpan? TimeOfDay { get; set; }
    public string PageScope { get; set; } = AuditScheduleRules.ScopeAll;
    public string? SelectedPagesJson { get; set; }
    public DateTimeOffset? NextRunAt { get; set; }
    public DateTimeOffset? LastRunAt { get; set; }
    public string? LastRunStatus { get; set; }
    public string? LastError { get; set; }
    public Guid? LastJobId { get; set; }
    public int ConsecutiveFailures { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class AuditScheduleExecutionRow
{
    public Guid JobId { get; set; }
    public int Status { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public int PagesCrawled { get; set; }
    public string? Error { get; set; }
    public Guid? SnapshotId { get; set; }
}

/// <summary>Everything the repository needs to create or update the website's schedule.</summary>
public sealed record AuditScheduleSave(
    Guid Id, Guid OrganizationId, Guid WebsiteId, string? Name, int Frequency, string Timezone, int? DayOfWeek,
    TimeSpan? TimeOfDay, string PageScope, string? SelectedPagesJson, DateTimeOffset? NextRunAt, Guid? CreatedBy, int? DayOfMonth = null);

// ---- inputs / DTOs ----

public sealed record AuditScheduleInput(
    string? Name, string Frequency, string? Timezone, int? DayOfWeek, string? TimeOfDay, string? PageScope, IReadOnlyList<string>? SelectedPages,
    int? DayOfMonth = null);

public sealed record AuditScheduleDto(
    Guid Id, Guid WebsiteId, string? WebsiteName, string Name, string Frequency, bool Enabled, string Status, string Timezone,
    int? DayOfWeek, string? TimeOfDay, string PageScope, IReadOnlyList<string> SelectedPages, DateTimeOffset? NextRunAt,
    DateTimeOffset? LastRunAt, string? LastRunStatus, string? LastError, Guid? LastJobId, int ConsecutiveFailures,
    long? PlanPageLimit, int? EstimatedPages, Guid? CreatedBy, DateTimeOffset CreatedAt, int? DayOfMonth = null);

public sealed record AuditScheduleExecutionDto(
    Guid JobId, string Status, DateTimeOffset RequestedAt, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt,
    int PagesCrawled, string? Error, Guid? SnapshotId);
