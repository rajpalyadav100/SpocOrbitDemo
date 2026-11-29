using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>
/// Unit tests for the DG-BILL-001 plan catalog service using an in-memory fake repository
/// (no database). Migration/seed and endpoint behaviour are covered by integration tests
/// (require SQL Server — see notes).
/// </summary>
public sealed class PlanServiceTests
{
    private static readonly Guid FreeId = Guid.NewGuid();
    private static readonly Guid ProId = Guid.NewGuid();

    private static readonly DateTimeOffset Now = new(2026, 11, 21, 12, 0, 0, TimeSpan.Zero);

    private static (PlanService svc, FakePlanRepo repo) Build(Action<SubscriptionLifecycleOptions>? lifecycle = null)
    {
        var repo = new FakePlanRepo();
        repo.Plans[FreeId] = new PlanRow { Id = FreeId, Code = (int)PlanCode.Free, Name = "Free", MonthlyPrice = 0m, Currency = "USD", IsActive = true };
        repo.Plans[ProId] = new PlanRow { Id = ProId, Code = (int)PlanCode.Pro, Name = "Pro", MonthlyPrice = 49m, Currency = "USD", IsActive = true };
        repo.Features.Add(new PlanFeatureRow { PlanId = FreeId, FeatureCode = "max_websites", NumericLimit = 1, IsEnabled = true });
        repo.Features.Add(new PlanFeatureRow { PlanId = FreeId, FeatureCode = "api_access", NumericLimit = null, IsEnabled = false });
        repo.Features.Add(new PlanFeatureRow { PlanId = ProId, FeatureCode = "max_websites", NumericLimit = 25, IsEnabled = true });
        var options = new BillingOptions();
        lifecycle?.Invoke(options.Subscription);
        return (new PlanService(repo, new FixedClock(), options), repo);
    }

    private static Guid SeedPro(FakePlanRepo repo, DateTimeOffset periodEnd, bool cancelScheduled = false, SubscriptionStatus status = SubscriptionStatus.Active)
    {
        var org = Guid.NewGuid();
        repo.Subscriptions[org] = new SubscriptionRow
        {
            Id = Guid.NewGuid(), OrganizationId = org, PlanId = ProId, Status = (int)status,
            CurrentPeriodEnd = periodEnd, CancelAtPeriodEnd = cancelScheduled
        };
        return org;
    }

    // ---- BILL-XXX: effective plan follows status, cancellation and period ----

    [Fact]
    public async Task GetCurrentPlan_CancellationScheduled_KeepsPaidPlanUntilPeriodEnd()
    {
        var (svc, repo) = Build();
        var end = Now.AddDays(10);
        var org = SeedPro(repo, end, cancelScheduled: true);

        var current = await svc.GetCurrentPlanAsync(org);

        current.Plan.Code.Should().Be("Pro");
        current.CancelAtPeriodEnd.Should().BeTrue();
        current.CancelAt.Should().Be(end);
        current.AccessUntil.Should().Be(end);
        current.CanResume.Should().BeTrue();
        current.CanCancel.Should().BeFalse();
    }

    [Fact]
    public async Task GetCurrentPlan_CancellationScheduled_AfterPeriodEnd_FallsBackToFree()
    {
        var (svc, repo) = Build();
        var org = SeedPro(repo, Now.AddMinutes(-1), cancelScheduled: true);

        var current = await svc.GetCurrentPlanAsync(org);

        current.Plan.Code.Should().Be("Free");
        current.Status.Should().Be(SubscriptionStatus.Expired.ToString());
        (await svc.GetFeatureLimitAsync(org, "max_websites")).Should().Be(1);
    }

    [Fact]
    public async Task GetCurrentPlan_CanceledStatus_FallsBackToFree()
    {
        var (svc, repo) = Build();
        var org = SeedPro(repo, Now.AddDays(10), status: SubscriptionStatus.Canceled);
        (await svc.GetCurrentPlanAsync(org)).Plan.Code.Should().Be("Free");
    }

    [Theory]
    [InlineData(false, "Pro")]  // lapsed expiry off (default): unchanged behaviour
    [InlineData(true, "Free")]  // enabled and not dry-run: lapsed paid plan ends after the grace time
    public async Task GetCurrentPlan_LapsedWithoutCancellation_EndsOnlyWhenEnforced(bool enforce, string expected)
    {
        var (svc, repo) = Build(o => { o.ExpireLapsedEnabled = enforce; o.ExpireLapsedDryRun = !enforce; o.LapsedGraceHours = 24; });
        var org = SeedPro(repo, Now.AddDays(-2));
        (await svc.GetCurrentPlanAsync(org)).Plan.Code.Should().Be(expected);
    }

    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow => Now;
    }

    [Fact]
    public async Task ListPlans_ReturnsActivePlansWithFeatures_OrderedByCode()
    {
        var (svc, _) = Build();
        var plans = await svc.ListPlansAsync();
        plans.Should().HaveCount(2);
        plans[0].Code.Should().Be("Free");
        plans[0].Features.Should().Contain(f => f.FeatureCode == "max_websites" && f.NumericLimit == 1);
        plans[1].Code.Should().Be("Pro");
    }

    [Fact]
    public async Task GetCurrentPlan_NoSubscription_FallsBackToFree()
    {
        var (svc, _) = Build();
        var current = await svc.GetCurrentPlanAsync(Guid.NewGuid());
        current.Plan.Code.Should().Be("Free");
        current.Status.Should().Be(SubscriptionStatus.Active.ToString());
    }

    [Fact]
    public async Task GetCurrentPlan_WithSubscription_ReturnsSubscribedPlan()
    {
        var (svc, repo) = Build();
        var org = Guid.NewGuid();
        repo.Subscriptions[org] = new SubscriptionRow { Id = Guid.NewGuid(), OrganizationId = org, PlanId = ProId, Status = (int)SubscriptionStatus.Active, CurrentPeriodEnd = DateTimeOffset.UtcNow.AddDays(30) };
        var current = await svc.GetCurrentPlanAsync(org);
        current.Plan.Code.Should().Be("Pro");
        current.CurrentPeriodEnd.Should().NotBeNull();
    }

    [Fact]
    public async Task GetFeatureLimit_ReturnsLimit_ForEnabledFeature()
    {
        var (svc, repo) = Build();
        var org = Guid.NewGuid();
        repo.Subscriptions[org] = new SubscriptionRow { Id = Guid.NewGuid(), OrganizationId = org, PlanId = ProId, Status = (int)SubscriptionStatus.Active };
        (await svc.GetFeatureLimitAsync(org, "max_websites")).Should().Be(25);
    }

    [Fact]
    public async Task GetFeatureLimit_DisabledFeature_ReturnsNull()
    {
        var (svc, _) = Build();
        // Free plan (fallback) has api_access disabled.
        (await svc.GetFeatureLimitAsync(Guid.NewGuid(), "api_access")).Should().BeNull();
    }

    private sealed class FakePlanRepo : IPlanRepository
    {
        public readonly Dictionary<Guid, PlanRow> Plans = new();
        public readonly List<PlanFeatureRow> Features = new();
        public readonly Dictionary<Guid, SubscriptionRow> Subscriptions = new();

        public Task<IReadOnlyList<PlanRow>> ListActivePlansAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<PlanRow>>(Plans.Values.Where(p => p.IsActive).OrderBy(p => p.Code).ToList());
        public Task<IReadOnlyList<PlanFeatureRow>> ListFeaturesAsync(IReadOnlyList<Guid> planIds, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<PlanFeatureRow>>(Features.Where(f => planIds.Contains(f.PlanId)).ToList());
        public Task<PlanRow?> GetByIdAsync(Guid planId, CancellationToken ct = default)
            => Task.FromResult(Plans.TryGetValue(planId, out var p) ? p : null);
        public Task<PlanRow?> GetByCodeAsync(int code, CancellationToken ct = default)
            => Task.FromResult(Plans.Values.FirstOrDefault(p => p.Code == code));
        public Task<IReadOnlyList<PlanFeatureRow>> GetFeaturesForPlanAsync(Guid planId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<PlanFeatureRow>>(Features.Where(f => f.PlanId == planId).ToList());
        public Task<SubscriptionRow?> GetActiveSubscriptionAsync(Guid organizationId, CancellationToken ct = default)
            => Task.FromResult(Subscriptions.TryGetValue(organizationId, out var s) ? s : null);
    }
}
