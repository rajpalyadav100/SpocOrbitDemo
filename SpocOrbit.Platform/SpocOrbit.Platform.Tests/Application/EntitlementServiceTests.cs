using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Models.Organizations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Entities.Identity;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>
/// Unit tests for the DG-BILL-002 entitlement/usage engine using in-memory fakes (no database).
/// Real cross-process concurrency and true tenant isolation at the row level are covered by
/// integration tests (require SQL Server — see notes); here we assert the enforcement logic.
/// </summary>
public sealed class EntitlementServiceTests
{
    private static EntitlementService Build(FakePlans plans, FakeUsage usage, FakeOrgs orgs) =>
        new(plans, usage, orgs, new FixedClock(new DateTimeOffset(2026, 8, 21, 0, 0, 0, TimeSpan.Zero)));

    private static PlanFeatureDto F(string code, long? limit, bool enabled = true) => new(code, limit, enabled);

    [Fact]
    public async Task EnsureWithinLimit_MemberUnderLimit_Allows()
    {
        var org = Guid.NewGuid();
        var plans = new FakePlans(org, F("max_team_members", 3));
        var svc = Build(plans, new FakeUsage(), new FakeOrgs(members: 1));
        var act = () => svc.EnsureWithinLimitAsync(org, "max_team_members", 1);
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task EnsureWithinLimit_MemberAtLimit_Throws402()
    {
        var org = Guid.NewGuid();
        var plans = new FakePlans(org, F("max_team_members", 1));
        var svc = Build(plans, new FakeUsage(), new FakeOrgs(members: 1)); // already at limit
        var act = () => svc.EnsureWithinLimitAsync(org, "max_team_members", 1);
        (await act.Should().ThrowAsync<EntitlementException>()).Which.Limit.Should().Be(1);
    }

    [Fact]
    public async Task EnsureWithinLimit_DisabledFeature_Throws()
    {
        var org = Guid.NewGuid();
        var plans = new FakePlans(org, F("api_access", null, enabled: false));
        var svc = Build(plans, new FakeUsage(), new FakeOrgs());
        var act = () => svc.EnsureWithinLimitAsync(org, "api_access", 1);
        await act.Should().ThrowAsync<EntitlementException>();
    }

    [Fact]
    public async Task EnsureWithinLimit_UnlimitedFeature_Allows()
    {
        var org = Guid.NewGuid();
        var plans = new FakePlans(org, F("api_access", null, enabled: true));
        var svc = Build(plans, new FakeUsage(), new FakeOrgs());
        await svc.Invoking(s => s.EnsureWithinLimitAsync(org, "api_access", 1)).Should().NotThrowAsync();
    }

    [Fact]
    public async Task EnsureWithinLimit_UnmeteredFeature_Allows()
    {
        var org = Guid.NewGuid();
        var plans = new FakePlans(org); // no features
        var svc = Build(plans, new FakeUsage(), new FakeOrgs());
        await svc.Invoking(s => s.EnsureWithinLimitAsync(org, "anything", 1)).Should().NotThrowAsync();
    }

    [Fact]
    public async Task Consumption_RecordAndEnforce_MonthlyScans()
    {
        var org = Guid.NewGuid();
        var plans = new FakePlans(org, F("monthly_scans", 5));
        var usage = new FakeUsage();
        var svc = Build(plans, usage, new FakeOrgs());

        await svc.RecordUsageAsync(org, "monthly_scans", 5, null, "scans");
        // Now at the limit → one more must be blocked.
        var act = () => svc.EnsureWithinLimitAsync(org, "monthly_scans", 1);
        await act.Should().ThrowAsync<EntitlementException>();
    }

    [Fact]
    public async Task Concurrency_TwoIncrements_Sum()
    {
        var org = Guid.NewGuid();
        var plans = new FakePlans(org, F("monthly_scans", 100));
        var usage = new FakeUsage();
        var svc = Build(plans, usage, new FakeOrgs());

        await Task.WhenAll(
            svc.RecordUsageAsync(org, "monthly_scans", 3, null, null),
            svc.RecordUsageAsync(org, "monthly_scans", 4, null, null));

        var snap = await svc.GetSnapshotAsync(org);
        snap.Items.Single(i => i.FeatureCode == "monthly_scans").Used.Should().Be(7);
    }

    [Fact]
    public async Task TenantIsolation_UsageIsPerOrganization()
    {
        var orgA = Guid.NewGuid();
        var orgB = Guid.NewGuid();
        var plans = new FakePlans(null, F("monthly_scans", 10)); // same plan for any org
        var usage = new FakeUsage();
        var svc = Build(plans, usage, new FakeOrgs());

        await svc.RecordUsageAsync(orgA, "monthly_scans", 8, null, null);

        (await svc.GetSnapshotAsync(orgB)).Items.Single().Used.Should().Be(0);
        (await svc.GetSnapshotAsync(orgA)).Items.Single().Used.Should().Be(8);
    }

    [Fact]
    public async Task Snapshot_ComputesRemainingAndLimitReached()
    {
        var org = Guid.NewGuid();
        var plans = new FakePlans(org, F("max_team_members", 2));
        var svc = Build(plans, new FakeUsage(), new FakeOrgs(members: 2));
        var item = (await svc.GetSnapshotAsync(org)).Items.Single();
        item.Used.Should().Be(2);
        item.Remaining.Should().Be(0);
        item.LimitReached.Should().BeTrue();
    }

    // ---- GAP-14: On-Page metering ----

    [Fact]
    public async Task EnsureWithinLimit_OnPageCodeWithoutPlanRow_ThrowsNotIncluded()
    {
        var org = Guid.NewGuid();
        var svc = Build(new FakePlans(org), new FakeUsage(), new FakeOrgs()); // plan has no onpage_pages_per_month row

        var act = () => svc.EnsureWithinLimitAsync(org, FeatureCodes.OnPagePagesPerMonth, 1);

        (await act.Should().ThrowAsync<EntitlementException>()).Which.FeatureCode.Should().Be(FeatureCodes.OnPagePagesPerMonth);
    }

    [Fact]
    public async Task EnsureWithinLimit_KeywordMappingsAtLimit_Throws402_ArchivedNotCounted()
    {
        var org = Guid.NewGuid();
        var mappings = new FakeKeywordRepo();
        mappings.Mappings.Add(new KeywordMappingRow { Id = Guid.NewGuid(), OrganizationId = org, Status = "Active" });
        mappings.Mappings.Add(new KeywordMappingRow { Id = Guid.NewGuid(), OrganizationId = org, Status = "Active" });
        mappings.Mappings.Add(new KeywordMappingRow { Id = Guid.NewGuid(), OrganizationId = org, Status = "Archived" });
        var svc = new EntitlementService(new FakePlans(org, F(FeatureCodes.OnPageKeywordMappings, 2)), new FakeUsage(), new FakeOrgs(),
            new FixedClock(new DateTimeOffset(2026, 8, 21, 0, 0, 0, TimeSpan.Zero)), mappings);

        var act = () => svc.EnsureWithinLimitAsync(org, FeatureCodes.OnPageKeywordMappings, 1);

        var ex = (await act.Should().ThrowAsync<EntitlementException>()).Which;
        ex.Limit.Should().Be(2);
        ex.Used.Should().Be(2);
    }

    [Fact]
    public async Task EnsureWithinLimit_KeywordMappingsUnderLimit_ManyMembers_Allows()
    {
        // GAP-21: the keyword-mapping limit is measured on active mappings, not on team members.
        var org = Guid.NewGuid();
        var mappings = new FakeKeywordRepo();
        mappings.Mappings.Add(new KeywordMappingRow { Id = Guid.NewGuid(), OrganizationId = org, Status = "Active" });
        var svc = new EntitlementService(new FakePlans(org, F(FeatureCodes.OnPageKeywordMappings, 2)), new FakeUsage(), new FakeOrgs(members: 5),
            new FixedClock(new DateTimeOffset(2026, 8, 21, 0, 0, 0, TimeSpan.Zero)), mappings);

        var act = () => svc.EnsureWithinLimitAsync(org, FeatureCodes.OnPageKeywordMappings, 1);

        await act.Should().NotThrowAsync();
    }

    // ---- fakes ----

    private sealed class FixedClock : IClock
    {
        public FixedClock(DateTimeOffset now) => UtcNow = now;
        public DateTimeOffset UtcNow { get; }
    }

    private sealed class FakePlans : IPlanService
    {
        private readonly Guid? _org;
        private readonly PlanFeatureDto[] _features;
        public FakePlans(Guid? org, params PlanFeatureDto[] features) { _org = org; _features = features; }

        public Task<CurrentPlanResponse> GetCurrentPlanAsync(Guid organizationId, CancellationToken ct = default)
        {
            // _org == null → same plan for every org (tenant-isolation test).
            var features = (_org == null || _org == organizationId) ? _features : Array.Empty<PlanFeatureDto>();
            var plan = new PlanSummary(Guid.NewGuid(), "Free", "Free", 0m, "USD", true, features);
            return Task.FromResult(new CurrentPlanResponse(organizationId, plan, "Active", null));
        }
        public Task<IReadOnlyList<PlanSummary>> ListPlansAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<PlanSummary>>(Array.Empty<PlanSummary>());
        public Task<long?> GetFeatureLimitAsync(Guid organizationId, string featureCode, CancellationToken ct = default)
            => Task.FromResult<long?>(null);
    }

    private sealed class FakeUsage : IUsageRepository
    {
        private readonly Dictionary<(Guid, string, DateTimeOffset), long> _counters = new();
        public readonly List<(Guid Org, string Feature, long Delta)> Events = new();

        public Task<long> GetUsedAsync(Guid org, string feature, DateTimeOffset periodStart, CancellationToken ct = default)
            => Task.FromResult(_counters.TryGetValue((org, feature, periodStart), out var v) ? v : 0);
        public Task IncrementAsync(Guid org, string feature, DateTimeOffset ps, DateTimeOffset pe, long delta, CancellationToken ct = default)
        {
            _counters.TryGetValue((org, feature, ps), out var cur);
            _counters[(org, feature, ps)] = cur + delta;
            return Task.CompletedTask;
        }
        public Task AddEventAsync(Guid org, string feature, long delta, Guid? actor, string? note, CancellationToken ct = default)
        {
            Events.Add((org, feature, delta));
            return Task.CompletedTask;
        }
    }

    private sealed class FakeOrgs : IOrganizationRepository
    {
        private readonly int _members;
        public FakeOrgs(int members = 0) => _members = members;

        public Task<IReadOnlyList<MemberRow>> GetMembersAsync(Guid organizationId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<MemberRow>>(Enumerable.Range(0, _members)
                .Select(_ => new MemberRow { UserId = Guid.NewGuid(), Email = "x@y.z", Role = 0 }).ToList());

        // Unused by the entitlement engine:
        public Task AddAsync(Organization organization, CancellationToken ct = default) => Task.CompletedTask;
        public Task AddMemberAsync(OrganizationUser membership, CancellationToken ct = default) => Task.CompletedTask;
        public Task<Organization?> GetByIdAsync(Guid id, CancellationToken ct = default) => Task.FromResult<Organization?>(null);
        public Task<IReadOnlyList<OrganizationListRow>> ListForUserAsync(Guid userId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<OrganizationListRow>>(Array.Empty<OrganizationListRow>());
        public Task<int?> GetMemberRoleAsync(Guid organizationId, Guid userId, CancellationToken ct = default) => Task.FromResult<int?>(null);
        public Task UpdateMemberRoleAsync(Guid organizationId, Guid userId, int role, CancellationToken ct = default) => Task.CompletedTask;
        public Task RemoveMemberAsync(Guid organizationId, Guid userId, CancellationToken ct = default) => Task.CompletedTask;
        public Task<int> CountByRoleAsync(Guid organizationId, int role, CancellationToken ct = default) => Task.FromResult(0);
    }
}
