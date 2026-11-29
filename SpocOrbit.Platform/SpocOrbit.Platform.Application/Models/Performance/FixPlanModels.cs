namespace SpocOrbit.Platform.Application.Models.Performance;

// ---------------------------------------------------------------------------------------------------------------------------------------------------------
// DG-ON-012 Flow 2: page-wise fix plans, checklist items, history and before/after comparisons. Rows are Dapper models (also used as insert shapes); DTOs are the API contract
// (camelCase JSON, string enums). Progress is always derived from the checklist items, never stored or accepted from the client.
// ---------------------------------------------------------------------------------------------------------------------------------------------------------

/// <summary>Plan lifecycle. Archived plans are read-only history.</summary>
public static class PerformanceFixPlanStatuses
{
    public const string Active = "Active";
    public const string OnHold = "OnHold";
    public const string Completed = "Completed";
    public const string Archived = "Archived";

    public static readonly IReadOnlyList<string> All = new[] { Active, OnHold, Completed, Archived };
}

/// <summary>Checklist item states.</summary>
public static class PerformanceFixItemStatuses
{
    public const string Pending = "Pending";
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
    public const string Blocked = "Blocked";
    public const string Deferred = "Deferred";

    public static readonly IReadOnlyList<string> All = new[] { Pending, InProgress, Completed, Blocked, Deferred };
}

/// <summary>History event types stored in <c>seo_performance_fix_history.event_type</c>.</summary>
public static class PerformanceFixEvents
{
    public const string PlanCreated = "PlanCreated";
    public const string PlanUpdated = "PlanUpdated";
    public const string PlanStatusChanged = "PlanStatusChanged";
    public const string ItemAdded = "ItemAdded";
    public const string ItemUpdated = "ItemUpdated";
    public const string ItemStatusChanged = "ItemStatusChanged";
    public const string ReauditRequested = "ReauditRequested";
    public const string ComparisonCreated = "ComparisonCreated";
}

/// <summary>Result of comparing one metric of a baseline and a re-audit measurement.</summary>
public static class PerformanceComparisonOutcomes
{
    public const string Improved = "Improved";
    public const string Regressed = "Regressed";
    public const string Unchanged = "Unchanged";
    public const string Unavailable = "Unavailable";
}

public class FixPlanRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid CrawlPageId { get; set; }
    public string PageUrl { get; set; } = string.Empty;
    public Guid BaselineAuditId { get; set; }
    public decimal? TargetScore { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Status { get; set; } = PerformanceFixPlanStatuses.Active;
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>A plan with its item counters for the plan list (one aggregate query).</summary>
public sealed class FixPlanListRow : FixPlanRow
{
    public int ItemsTotal { get; set; }
    public int ItemsCompleted { get; set; }
}

public sealed class FixPlanItemRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid PlanId { get; set; }
    public Guid? RecommendationId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? MetricCode { get; set; }
    public string Priority { get; set; } = "Medium";
    public string? Effort { get; set; }
    public string? Instructions { get; set; }
    public Guid? AssignedUserId { get; set; }
    public string Status { get; set; } = PerformanceFixItemStatuses.Pending;
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class FixHistoryRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid CrawlPageId { get; set; }
    public Guid? PlanId { get; set; }
    public Guid? ItemId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string? PreviousStatus { get; set; }
    public string? NewStatus { get; set; }
    public Guid? RecommendationId { get; set; }
    /// <summary>The audit the event refers to (the re-audit for <c>ReauditRequested</c> and <c>ComparisonCreated</c>).</summary>
    public Guid? AuditId { get; set; }
    public Guid? BaselineAuditId { get; set; }
    /// <summary>Reserved reference to a Fix Center audit event; not written by this feature.</summary>
    public Guid? AuditEventId { get; set; }
    public string? Notes { get; set; }
    public Guid? ChangedBy { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
    public string? DedupeKey { get; set; }
}

public sealed class FixComparisonRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid CrawlPageId { get; set; }
    public Guid? PlanId { get; set; }
    public Guid BaselineAuditId { get; set; }
    public Guid ReauditId { get; set; }
    public string MetricCode { get; set; } = string.Empty;
    public string Device { get; set; } = string.Empty;
    /// <summary>The Lab/Field type the pair was matched on. Lab and Field are never compared with each other.</summary>
    public string MeasurementType { get; set; } = string.Empty;
    public decimal? BaselineValue { get; set; }
    public decimal? UpdatedValue { get; set; }
    public decimal? Difference { get; set; }
    public decimal? ImprovementPercent { get; set; }
    public string Outcome { get; set; } = PerformanceComparisonOutcomes.Unavailable;
    public string? UnavailableReason { get; set; }
    public string? BaselineMeasurementType { get; set; }
    public string? UpdatedMeasurementType { get; set; }
    public string? BaselineProvider { get; set; }
    public string? UpdatedProvider { get; set; }
    public DateTimeOffset? BaselineMeasuredAt { get; set; }
    public DateTimeOffset? UpdatedMeasuredAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset ComparedAt { get; set; }
}

// ---- inputs ----

public sealed record FixPlanCreateInput(string Title, string? Description, decimal? TargetScore, Guid? BaselineAuditId, IReadOnlyList<Guid>? RecommendationIds);

public sealed record FixPlanUpdateInput(string Title, string? Description, decimal? TargetScore, string? Status);

public sealed record FixPlanItemInput(Guid? RecommendationId, string? Title, string? Description, string? MetricCode, string? Priority, string? Effort, string? Instructions, Guid? AssignedUserId, string? Notes);

public sealed record FixPlanItemUpdateInput(string Title, string? Description, string? Priority, string? Effort, string? Instructions, Guid? AssignedUserId, string? Notes);

public sealed record FixPlanStatusInput(string Status, string? Notes);

public sealed record PerformanceReauditInput(Guid? FixPlanId);

public sealed record PerformanceComparisonInput(Guid ReauditId, Guid? BaselineAuditId, Guid? FixPlanId);

// ---- DTOs ----

public sealed record FixPlanItemDto(Guid Id, Guid PlanId, Guid? RecommendationId, string Title, string? Description, string? Metric, string Priority, string? Effort, string? Instructions,
    Guid? AssignedUserId, string Status, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt, string? Notes, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

/// <summary>Checklist counters and the completion percentage, always derived from the items (Completed / total; a deferred item still counts in the total).</summary>
public sealed record FixPlanCountsDto(int Total, int Pending, int InProgress, int Completed, int Blocked, int Deferred, int CompletionPercent);

public sealed record FixPlanListItemDto(Guid Id, Guid WebsiteId, Guid PageId, string PageUrl, Guid BaselineAuditId, decimal? TargetScore, string Title, string Status, int ItemsTotal,
    int ItemsCompleted, int CompletionPercent, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record FixPlanDto(Guid Id, Guid OrganizationId, Guid WebsiteId, Guid PageId, string PageUrl, Guid BaselineAuditId, decimal? TargetScore, string Title, string? Description,
    string Status, Guid? CreatedBy, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, FixPlanCountsDto Progress, IReadOnlyList<FixPlanItemDto> Items);

public sealed record FixPlanScoreDto(string Device, decimal Value, string? Rating, DateTimeOffset MeasuredAt, Guid AuditId);

public sealed record FixPlanProgressDto(Guid PlanId, Guid PageId, FixPlanCountsDto Counts, IReadOnlyList<FixPlanScoreDto> BaselineScores, IReadOnlyList<FixPlanScoreDto> LatestScores,
    IReadOnlyList<PerformanceComparisonItemDto> MetricImprovements, string? ImpactUnavailableReason, int RemainingIssues);

public sealed record FixPlanHistoryDto(Guid Id, Guid? PlanId, Guid? ItemId, string EventType, string? PreviousStatus, string? NewStatus, Guid? RecommendationId, Guid? AuditId, Guid? BaselineAuditId,
    Guid? AuditEventId, string? Notes, Guid? ChangedBy, DateTimeOffset ChangedAt);

/// <summary>Technical guide for one checklist item. Built from the recommendation catalog and any stored AI explanation; nothing is applied to the website.</summary>
public sealed record FixItemGuideDto(Guid ItemId, Guid? RecommendationId, string WhatToFix, string WhyItAffectsPerformance, string? AffectedMetric, IReadOnlyList<string> Steps, string? SampleCode,
    string BeforeAfterGuidance, IReadOnlyList<PerformanceResourceDto> Resources, IReadOnlyList<string> ValidationInstructions, bool IsAiSuggestion, bool AiExplanationAvailable, string Notice);

public sealed record PerformanceComparisonItemDto(Guid Id, string MetricCode, string MetricName, string MeasurementType, string Device, decimal? BaselineValue, decimal? UpdatedValue, string? Unit,
    decimal? Difference, decimal? ImprovementPercent, string Outcome, string? UnavailableReason, string? BaselineMeasurementType, string? UpdatedMeasurementType, string? BaselineProvider,
    string? UpdatedProvider, DateTimeOffset? BaselineMeasuredAt, DateTimeOffset? UpdatedMeasuredAt);

public sealed record PerformanceComparisonDto(Guid PageId, string PageUrl, Guid BaselineAuditId, Guid ReauditId, Guid? FixPlanId, DateTimeOffset? ComparedAt, int Improved, int Regressed, int Unchanged,
    int Unavailable, string? UnavailableReason, IReadOnlyList<PerformanceComparisonItemDto> Items);

public sealed record PerformanceTimelineEventDto(Guid? Id, string Type, DateTimeOffset At, string Title, string? Detail, Guid? AuditId, Guid? PlanId, Guid? ItemId, string? Outcome);
