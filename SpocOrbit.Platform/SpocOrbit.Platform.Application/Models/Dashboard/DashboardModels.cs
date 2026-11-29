namespace SpocOrbit.Platform.Application.Models.Dashboard;

// BE-DASH-001: response contracts of the main dashboard. Every figure that can be unknown is wrapped so the client
// can tell "0" from "not available" - nothing is fabricated.

/// <summary>A single figure with explicit availability. <c>Value</c> is null (never 0) when the figure is unavailable and <c>Reason</c> says why.</summary>
public sealed record DashboardMetric<T>(bool Available, T? Value, string? Reason) where T : struct
{
    public static DashboardMetric<T> Of(T value) => new(true, value, null);
    public static DashboardMetric<T> Unavailable(string reason) => new(false, null, reason);
}

/// <summary>The current plan card with explicit availability (the plan is read from subscription data, never defaulted).</summary>
public sealed record DashboardPlanMetric(bool Available, DashboardPlanDto? Plan, string? Reason);

/// <summary>The scope a response was computed for. The organization comes from the token, never from the request.</summary>
public sealed record DashboardScopeDto(
    Guid OrganizationId, Guid? WebsiteId, DateOnly From, DateOnly To, string TimeZone, DateTimeOffset GeneratedAt);

public sealed record DashboardPlanDto(string Code, string Name, string Status, DateTimeOffset? CurrentPeriodEnd);

public sealed record DashboardWeekDto(DateTimeOffset Start, DateTimeOffset EndExclusive, string TimeZone, string Boundary);

/// <summary>The four top cards.</summary>
public sealed record DashboardSummaryDto(
    DashboardScopeDto Scope,
    DashboardMetric<int> WebsitesMonitored,
    DashboardMetric<int> OpenProblems,
    DashboardMetric<int> WeeklyScans,
    DashboardWeekDto Week,
    DashboardPlanMetric CurrentPlan,
    bool Partial);

public sealed record SeoHealthDto(
    DashboardScopeDto Scope,
    bool Available,
    string? Reason,
    decimal? Score,
    int MaxScore,
    IReadOnlyDictionary<string, int> Categories,
    DateTimeOffset? CalculatedAt,
    int WebsitesScored);

public sealed record TrendSeriesDto(string Key, string Label);

public sealed record DashboardTrendPointDto(DateOnly Date, int New, int Resolved, int Regressed, int? Open);

public sealed record IssuesTrendDto(
    DashboardScopeDto Scope,
    bool Available,
    string? Reason,
    IReadOnlyList<TrendSeriesDto> Series,
    IReadOnlyList<DashboardTrendPointDto> Points);

public sealed record DashboardWebsiteDto(
    Guid Id, string Name, string Url, string Status, string VerificationStatus, bool ScheduleEnabled,
    DateTimeOffset? LastScanAt, decimal? HealthScore, int OpenIssues, string Route);

public sealed record DashboardWebsitesDto(
    DashboardScopeDto Scope, IReadOnlyList<DashboardWebsiteDto> Items, int Page, int PageSize, int TotalCount);

public sealed record ActivityItemDto(
    string Type, string Description, DateTimeOffset OccurredAt, Guid? WebsiteId, string Route);

public sealed record RecentActivityDto(DashboardScopeDto Scope, IReadOnlyList<ActivityItemDto> Items);

public sealed record CapabilityDto(string Action, bool Enabled, string? ReasonCode, string? Message);

public sealed record DashboardCapabilitiesDto(DashboardScopeDto Scope, IReadOnlyList<CapabilityDto> Actions);

// ---- Dapper read rows ----

public sealed class WebsiteOverviewRow
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public int Status { get; set; }
    public int VerificationStatus { get; set; }
    public bool ScheduleEnabled { get; set; }
    public DateTimeOffset? LastScanAt { get; set; }
    public decimal? HealthScore { get; set; }
    public int OpenIssues { get; set; }
    public int TotalCount { get; set; }
}

public sealed class HealthSnapshotRow
{
    public Guid WebsiteId { get; set; }
    public decimal OverallScore { get; set; }
    public DateTimeOffset CompletedAt { get; set; }
}

public sealed class TrendComparisonRow
{
    public DateTimeOffset At { get; set; }
    public int NewCount { get; set; }
    public int ResolvedCount { get; set; }
    public int RegressedCount { get; set; }
}

public sealed class TrendSnapshotRow
{
    public Guid WebsiteId { get; set; }
    public DateTimeOffset At { get; set; }
    public int TotalIssues { get; set; }
}

public sealed class ActivityRow
{
    public string Source { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string? Title { get; set; }
    public Guid WebsiteId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}
