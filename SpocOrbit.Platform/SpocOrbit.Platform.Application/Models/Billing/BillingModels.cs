namespace SpocOrbit.Platform.Application.Models.Billing;

// ---- API outputs ----
public sealed record PlanFeatureDto(string FeatureCode, long? NumericLimit, bool IsEnabled);

public sealed record PlanSummary(
    Guid Id,
    string Code,
    string Name,
    decimal MonthlyPrice,
    string Currency,
    bool IsActive,
    IReadOnlyList<PlanFeatureDto> Features);

/// <summary>The effective plan. BILL-XXX added the cancellation fields (additive): <c>CancelAt</c> is set only while a
/// cancellation is scheduled; <c>AccessUntil</c> is the paid-through date of a paid plan that is still effective.</summary>
public sealed record CurrentPlanResponse(
    Guid OrganizationId,
    PlanSummary Plan,
    string Status,
    DateTimeOffset? CurrentPeriodEnd,
    bool CancelAtPeriodEnd = false,
    DateTimeOffset? CancelAt = null,
    DateTimeOffset? AccessUntil = null,
    DateTimeOffset? CancelRequestedAt = null,
    bool CanCancel = false,
    bool CanResume = false);

/// <summary>BILL-XXX: result of a cancel or resume request. <c>Status</c> is <c>cancellation_scheduled</c> or <c>active</c>.</summary>
public sealed record SubscriptionCancellationResponse(
    string Status,
    string Plan,
    DateTimeOffset? CancelAt,
    DateTimeOffset AccessUntil);

// ---- Dapper read rows (snake_case maps via MatchNamesWithUnderscores) ----
public sealed class PlanRow
{
    public Guid Id { get; set; }
    public int Code { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal MonthlyPrice { get; set; }
    public string Currency { get; set; } = "USD";
    public bool IsActive { get; set; }
}

public sealed class PlanFeatureRow
{
    public Guid PlanId { get; set; }
    public string FeatureCode { get; set; } = string.Empty;
    public long? NumericLimit { get; set; }
    public bool IsEnabled { get; set; }
}

public sealed class SubscriptionRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid PlanId { get; set; }
    public int Status { get; set; }
    public DateTimeOffset CurrentPeriodEnd { get; set; }

    // BILL-XXX (V082). Lookups that do not select these columns leave the defaults.
    public bool CancelAtPeriodEnd { get; set; }
    public DateTimeOffset? CancelRequestedAt { get; set; }
}
