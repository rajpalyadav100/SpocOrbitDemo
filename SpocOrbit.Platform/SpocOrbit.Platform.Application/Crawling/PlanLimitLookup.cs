using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Crawling;

/// <summary>DG-ON-002: reads the organization's plan limit for pages per website (limits live in the plan seed data, not in code).</summary>
public static class PlanLimitLookup
{
    /// <summary>
    /// The plan's <see cref="FeatureCodes.MaxPagesPerWebsite"/> limit for read models (settings, schedules, configuration views) and
    /// the crawl runner. Null only when the plan row exists and is enabled without a limit.
    /// GAP-03: fail-closed; a missing or disabled plan row returns 0 (not included) instead of null (unlimited).
    /// Starting a crawl uses <see cref="RequireMaxPagesPerWebsiteAsync"/>, which turns that case into a 402.
    /// </summary>
    public static async Task<long?> MaxPagesPerWebsiteAsync(IEntitlementService entitlements, Guid organizationId, CancellationToken ct)
    {
        var snapshot = await entitlements.GetSnapshotAsync(organizationId, ct);
        var item = snapshot.Items.FirstOrDefault(i =>
            string.Equals(i.FeatureCode, FeatureCodes.MaxPagesPerWebsite, StringComparison.OrdinalIgnoreCase));
        if (item is not { Enabled: true })
        {
            return 0;
        }
        return item.Limit;
    }

    /// <summary>
    /// GAP-14 (D2): the pages-per-website limit for a new crawl. A missing or disabled plan row no longer falls back to unlimited;
    /// it throws <see cref="EntitlementException"/> (402). Null only when the plan row exists and is enabled without a limit.
    /// </summary>
    public static async Task<long?> RequireMaxPagesPerWebsiteAsync(IEntitlementService entitlements, Guid organizationId, CancellationToken ct)
    {
        if (!await entitlements.IsFeatureEnabledAsync(organizationId, FeatureCodes.MaxPagesPerWebsite, ct))
        {
            throw new EntitlementException(FeatureCodes.MaxPagesPerWebsite, null, 0,
                "Your plan does not include website crawling. Upgrade to enable it.");
        }
        return await MaxPagesPerWebsiteAsync(entitlements, organizationId, ct);
    }

    /// <summary>GAP-14: pages left this UTC month under <see cref="FeatureCodes.OnPagePagesPerMonth"/>, or null when unlimited.</summary>
    public static async Task<long?> MonthlyPagesRemainingAsync(IEntitlementService entitlements, Guid organizationId, CancellationToken ct)
    {
        var snapshot = await entitlements.GetSnapshotAsync(organizationId, ct);
        var item = snapshot.Items.FirstOrDefault(i =>
            string.Equals(i.FeatureCode, FeatureCodes.OnPagePagesPerMonth, StringComparison.OrdinalIgnoreCase));
        return item is { Enabled: true, Remaining: { } remaining } ? remaining : null;
    }
}
