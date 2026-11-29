namespace SpocOrbit.Platform.Application.Models.Billing;

/// <summary>GAP-14: On-Page usage period kinds.</summary>
public static class OnPageUsagePeriods
{
    /// <summary>Consumption that resets at the start of each UTC month.</summary>
    public const string Month = "month";
    /// <summary>A live count of existing rows that never resets (e.g. active keyword mappings).</summary>
    public const string Stock = "stock";
}

/// <summary>GAP-14: usage vs plan limit for one On-Page metered feature.</summary>
public sealed record OnPageUsageItem(
    string FeatureCode,
    long? Limit,
    long Used,
    long? Remaining,
    bool Enabled,
    bool LimitReached,
    bool OverLimit,
    string Period,
    DateTimeOffset? ResetsAt);

/// <summary>GAP-14: On-Page usage for the caller's organization (<c>GET /api/v1/onpage/usage</c>).</summary>
public sealed record OnPageUsageSnapshot(Guid OrganizationId, IReadOnlyList<OnPageUsageItem> Items);
