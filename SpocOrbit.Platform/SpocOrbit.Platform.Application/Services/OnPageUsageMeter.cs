using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Seo;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// GAP-14: thin On-Page facade over <see cref="IEntitlementService"/>. Enforcement (including the D2 "missing row = blocked" rule for
/// On-Page codes) lives in the entitlement service, so existing callers and this meter apply the same rules.
/// </summary>
public sealed class OnPageUsageMeter : IOnPageUsageMeter
{
    private readonly IEntitlementService _entitlements;
    private readonly IClock _clock;

    public OnPageUsageMeter(IEntitlementService entitlements, IClock clock)
    {
        _entitlements = entitlements;
        _clock = clock;
    }

    /// <inheritdoc />
    public Task EnsureAsync(Guid organizationId, string featureCode, long increment = 1, CancellationToken ct = default) =>
        _entitlements.EnsureWithinLimitAsync(organizationId, featureCode, increment, ct);

    /// <inheritdoc />
    public Task RecordAsync(Guid organizationId, string featureCode, long delta, Guid? actorUserId = null, string? note = null, CancellationToken ct = default) =>
        _entitlements.RecordUsageAsync(organizationId, featureCode, delta, actorUserId, note, ct);

    /// <inheritdoc />
    public async Task<OnPageUsageSnapshot> GetSnapshotAsync(Guid organizationId, CancellationToken ct = default)
    {
        var snapshot = await _entitlements.GetSnapshotAsync(organizationId, ct).ConfigureAwait(false);
        var now = _clock.UtcNow;
        var nextMonth = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero).AddMonths(1);

        var items = snapshot.Items
            .Where(i => OnPageFeatureCodes.IsMetered(i.FeatureCode))
            .OrderBy(i => i.FeatureCode, StringComparer.Ordinal)
            .Select(i =>
            {
                var monthly = OnPageFeatureCodes.IsMonthly(i.FeatureCode);
                return new OnPageUsageItem(i.FeatureCode, i.Limit, i.Used, i.Remaining, i.Enabled, i.LimitReached, i.OverLimit,
                    monthly ? OnPageUsagePeriods.Month : OnPageUsagePeriods.Stock, monthly ? nextMonth : null);
            })
            .ToList();

        return new OnPageUsageSnapshot(organizationId, items);
    }
}
