using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>GAP-14: the On-Page usage meter snapshot (On-Page codes only, with period and next reset). In-memory fakes, no database.</summary>
public sealed class OnPageUsageMeterTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetSnapshot_ReturnsOnlyOnPageCodes_WithMonthlyResetAndStockPeriod()
    {
        var org = Guid.NewGuid();
        var entitlements = new SnapshotEntitlements(
            new UsageItem(FeatureCodes.MonthlyScans, 4, 1, 3, true, false),
            new UsageItem(FeatureCodes.OnPagePagesPerMonth, 50, 50, 0, true, true),
            new UsageItem(FeatureCodes.OnPageKeywordMappings, 25, 3, 22, true, false));
        var meter = new OnPageUsageMeter(entitlements, new FixedClock());

        var snapshot = await meter.GetSnapshotAsync(org);

        snapshot.OrganizationId.Should().Be(org);
        snapshot.Items.Select(i => i.FeatureCode).Should().BeEquivalentTo(FeatureCodes.OnPagePagesPerMonth, FeatureCodes.OnPageKeywordMappings);
        var pages = snapshot.Items.Single(i => i.FeatureCode == FeatureCodes.OnPagePagesPerMonth);
        pages.Period.Should().Be(OnPageUsagePeriods.Month);
        pages.ResetsAt.Should().Be(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
        pages.LimitReached.Should().BeTrue();
        var mappings = snapshot.Items.Single(i => i.FeatureCode == FeatureCodes.OnPageKeywordMappings);
        mappings.Period.Should().Be(OnPageUsagePeriods.Stock);
        mappings.ResetsAt.Should().BeNull();
    }

    private sealed class FixedClock : IClock { public DateTimeOffset UtcNow => Now; }

    private sealed class SnapshotEntitlements : IEntitlementService
    {
        private readonly UsageItem[] _items;
        public SnapshotEntitlements(params UsageItem[] items) => _items = items;

        public Task<bool> IsFeatureEnabledAsync(Guid organizationId, string featureCode, CancellationToken ct = default) => Task.FromResult(true);
        public Task EnsureWithinLimitAsync(Guid organizationId, string featureCode, long increment = 1, CancellationToken ct = default) => Task.CompletedTask;
        public Task RecordUsageAsync(Guid organizationId, string featureCode, long delta, Guid? actorUserId = null, string? note = null, CancellationToken ct = default) =>
            Task.CompletedTask;
        public Task<UsageSnapshot> GetSnapshotAsync(Guid organizationId, CancellationToken ct = default) =>
            Task.FromResult(new UsageSnapshot(organizationId, _items));
    }
}
