namespace SpocOrbit.Platform.Application.Models.Billing;

/// <summary>Usage vs entitlement for a single metered feature.</summary>
public sealed record UsageItem(
    string FeatureCode,
    long? Limit,       // null = unlimited
    long Used,
    long? Remaining,   // null = unlimited
    bool Enabled,
    bool LimitReached,
    bool OverLimit = false); // BILL-XXX: used > limit (e.g. after a downgrade); existing data is kept, new usage is blocked


public sealed record UsageSnapshot(Guid OrganizationId, IReadOnlyList<UsageItem> Items);

// Dapper read row
public sealed class UsageCounterRow
{
    public long UsedValue { get; set; }
}
