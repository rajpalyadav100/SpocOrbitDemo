namespace SpocOrbit.Platform.Application.Models.Notifications;

// ---- Persistence rows ----

public sealed class NotificationPreferenceRow
{
    public Guid UserId { get; set; }
    public bool WeeklyReportEnabled { get; set; }
    public bool CriticalAlertsEnabled { get; set; }
}

public sealed class WeeklyReportRow
{
    public Guid Id { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid? ComparisonId { get; set; }
    public DateTimeOffset PeriodStart { get; set; }
    public DateTimeOffset PeriodEnd { get; set; }
    public int NewCount { get; set; }
    public int ResolvedCount { get; set; }
    public int RegressedCount { get; set; }
    public int UnchangedCount { get; set; }
    public bool HasCriticalIssues { get; set; }
    public string Summary { get; set; } = string.Empty;
    public DateTimeOffset GeneratedAt { get; set; }
}

// ---- API DTOs ----

public sealed record NotificationPreferenceDto(bool WeeklyReportEnabled, bool CriticalAlertsEnabled);

public sealed record WeeklyReportDto(
    Guid Id, Guid WebsiteId, Guid? ComparisonId, DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd,
    int NewCount, int ResolvedCount, int RegressedCount, int UnchangedCount, bool HasCriticalIssues,
    string Summary, DateTimeOffset GeneratedAt);

/// <summary>What a delivery attempt looked like — surfaced for the "email preview/status" frontend task.</summary>
public sealed record DeliveryStatusDto(Guid UserId, string Email, string ReportType, string Status, string? Error, DateTimeOffset? SentAt);
