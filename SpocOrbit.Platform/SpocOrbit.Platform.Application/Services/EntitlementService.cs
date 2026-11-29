using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

public sealed class EntitlementService : IEntitlementService
{
    // Feature codes whose usage is a live count of existing rows (not a periodic consumption).
    private const string MaxTeamMembers = "max_team_members";
    private static readonly HashSet<string> LiveCountFeatures = new(StringComparer.OrdinalIgnoreCase) { MaxTeamMembers, FeatureCodes.OnPageKeywordMappings }; // GAP-14: keyword mappings
    // Feature codes that accumulate per billing month and reset each period.
    private static readonly HashSet<string> MonthlyFeatures = new(StringComparer.OrdinalIgnoreCase) { FeatureCodes.MonthlyScans, FeatureCodes.OnPageAiCredits, FeatureCodes.OnPagePerformancePages, FeatureCodes.OnPageReportsPerMonth, FeatureCodes.OnPageReportExportsPerMonth, FeatureCodes.OnPageCmsChangesPerMonth, FeatureCodes.OnPagePagesPerMonth }; // BE-ON-011: AI credits reset monthly; GAP-14: CMS changes and crawled pages

    // Sentinel period for "stock" counters that never reset (e.g. max_websites).
    private static readonly DateTimeOffset StockPeriodStart = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset StockPeriodEnd = new(9999, 12, 31, 0, 0, 0, TimeSpan.Zero);

    private readonly IPlanService _plans;
    private readonly IUsageRepository _usage;
    private readonly IOrganizationRepository _orgs;
    private readonly IClock _clock;
    private readonly IKeywordMappingRepository? _keywordMappings;

    /// <param name="keywordMappings">GAP-14: live count source for <see cref="FeatureCodes.OnPageKeywordMappings"/> (always registered in DI).</param>
    public EntitlementService(IPlanService plans, IUsageRepository usage, IOrganizationRepository orgs, IClock clock,
        IKeywordMappingRepository? keywordMappings = null)
    {
        _plans = plans;
        _usage = usage;
        _orgs = orgs;
        _clock = clock;
        _keywordMappings = keywordMappings;
    }

    public async Task<bool> IsFeatureEnabledAsync(Guid organizationId, string featureCode, CancellationToken ct = default)
    {
        var feature = await FindFeatureAsync(organizationId, featureCode, ct);
        return feature is { IsEnabled: true };
    }

    public async Task EnsureWithinLimitAsync(Guid organizationId, string featureCode, long increment = 1, CancellationToken ct = default)
    {
        var feature = await FindFeatureAsync(organizationId, featureCode, ct);

        // Not metered by the plan → nothing to enforce.
        // GAP-14 (D2): On-Page metered codes are the exception; a missing plan row means the feature is not included (blocked).
        if (feature is null)
        {
            if (OnPageFeatureCodes.IsMetered(featureCode))
            {
                throw new EntitlementException(featureCode, null, 0,
                    $"Your plan does not include \"{Humanize(featureCode)}\". Upgrade to enable it.");
            }
            return;
        }

        if (!feature.IsEnabled)
        {
            throw new EntitlementException(featureCode, feature.NumericLimit, 0,
                $"Your plan does not include \"{Humanize(featureCode)}\". Upgrade to enable it.");
        }

        // Enabled but unlimited.
        if (feature.NumericLimit is not { } limit)
        {
            return;
        }

        var used = await ComputeUsageAsync(organizationId, featureCode, ct);
        if (used + increment > limit)
        {
            throw new EntitlementException(featureCode, limit, used,
                $"You've reached your plan limit for \"{Humanize(featureCode)}\" ({used}/{limit}). Upgrade to add more.");
        }
    }

    public async Task RecordUsageAsync(Guid organizationId, string featureCode, long delta, Guid? actorUserId = null, string? note = null, CancellationToken ct = default)
    {
        // Audit trail first (immutable record of what happened).
        await _usage.AddEventAsync(organizationId, featureCode, delta, actorUserId, note, ct);

        // Live-count features are measured from source rows; no counter to maintain.
        if (LiveCountFeatures.Contains(featureCode))
        {
            return;
        }

        var (start, end) = PeriodFor(featureCode);
        await _usage.IncrementAsync(organizationId, featureCode, start, end, delta, ct);
    }

    public async Task<UsageSnapshot> GetSnapshotAsync(Guid organizationId, CancellationToken ct = default)
    {
        var plan = await _plans.GetCurrentPlanAsync(organizationId, ct);
        var items = new List<UsageItem>();

        foreach (var f in plan.Plan.Features)
        {
            // Only metered (numeric-limit) features appear in the usage view.
            if (f.NumericLimit is not { } limit)
            {
                continue;
            }

            var used = f.IsEnabled ? await ComputeUsageAsync(organizationId, f.FeatureCode, ct) : 0;
            var remaining = Math.Max(0, limit - used);
            // BILL-XXX: OverLimit flags usage above a (downgraded) limit; nothing is deleted, new usage is blocked by EnsureWithinLimitAsync.
            items.Add(new UsageItem(f.FeatureCode, limit, used, remaining, f.IsEnabled, f.IsEnabled && used >= limit, f.IsEnabled && used > limit));
        }

        return new UsageSnapshot(organizationId, items);
    }

    private async Task<PlanFeatureDto?> FindFeatureAsync(Guid organizationId, string featureCode, CancellationToken ct)
    {
        var plan = await _plans.GetCurrentPlanAsync(organizationId, ct);
        return plan.Plan.Features.FirstOrDefault(f =>
            string.Equals(f.FeatureCode, featureCode, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<long> ComputeUsageAsync(Guid organizationId, string featureCode, CancellationToken ct)
    {
        // GAP-21: only max_team_members is a member count; other live-count features (keyword mappings) have their own source below.
        if (string.Equals(featureCode, MaxTeamMembers, StringComparison.OrdinalIgnoreCase))
        {
            // max_team_members → live count of the organization's members.
            var members = await _orgs.GetMembersAsync(organizationId, ct);
            return members.Count;
        }

        if (string.Equals(featureCode, FeatureCodes.OnPageKeywordMappings, StringComparison.OrdinalIgnoreCase))
        {
            // GAP-14: live count of the organization's active keyword mappings (archived mappings free a slot).
            return _keywordMappings is null ? 0 : await _keywordMappings.CountActiveByOrganizationAsync(organizationId, ct);
        }

        var (start, _) = PeriodFor(featureCode);
        return await _usage.GetUsedAsync(organizationId, featureCode, start, ct);
    }

    private (DateTimeOffset Start, DateTimeOffset End) PeriodFor(string featureCode)
    {
        if (MonthlyFeatures.Contains(featureCode))
        {
            var now = _clock.UtcNow;
            var start = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
            return (start, start.AddMonths(1));
        }
        return (StockPeriodStart, StockPeriodEnd);
    }

    private static string Humanize(string featureCode) => featureCode.Replace('_', ' ');
}
