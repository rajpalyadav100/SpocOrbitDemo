using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

public sealed class PlanRepository : IPlanRepository
{
    private readonly DapperDataAccess _db;
    public PlanRepository(DapperDataAccess db) => _db = db;

    public Task<IReadOnlyList<PlanRow>> ListActivePlansAsync(CancellationToken ct = default) =>
        _db.QueryAsync<PlanRow>(
            """
            SELECT id AS Id, code AS Code, name AS Name, monthly_price AS MonthlyPrice,
                   currency AS Currency, is_active AS IsActive
            FROM plans
            WHERE is_active = 1
            ORDER BY code
            """, new { }, ct);

    public Task<IReadOnlyList<PlanFeatureRow>> ListFeaturesAsync(IReadOnlyList<Guid> planIds, CancellationToken ct = default)
    {
        if (planIds.Count == 0)
        {
            return Task.FromResult<IReadOnlyList<PlanFeatureRow>>(Array.Empty<PlanFeatureRow>());
        }

        return _db.QueryAsync<PlanFeatureRow>(
            """
            SELECT plan_id AS PlanId, feature_code AS FeatureCode, numeric_limit AS NumericLimit, is_enabled AS IsEnabled
            FROM plan_features
            WHERE plan_id IN @planIds
            """, new { planIds = planIds.ToArray() }, ct);
    }

    public Task<PlanRow?> GetByIdAsync(Guid planId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<PlanRow>(
            """
            SELECT id AS Id, code AS Code, name AS Name, monthly_price AS MonthlyPrice,
                   currency AS Currency, is_active AS IsActive
            FROM plans WHERE id = @planId
            """, new { planId }, ct);

    public Task<PlanRow?> GetByCodeAsync(int code, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<PlanRow>(
            """
            SELECT id AS Id, code AS Code, name AS Name, monthly_price AS MonthlyPrice,
                   currency AS Currency, is_active AS IsActive
            FROM plans WHERE code = @code
            """, new { code }, ct);

    public Task<IReadOnlyList<PlanFeatureRow>> GetFeaturesForPlanAsync(Guid planId, CancellationToken ct = default) =>
        _db.QueryAsync<PlanFeatureRow>(
            """
            SELECT plan_id AS PlanId, feature_code AS FeatureCode, numeric_limit AS NumericLimit, is_enabled AS IsEnabled
            FROM plan_features WHERE plan_id = @planId
            """, new { planId }, ct);

    public Task<SubscriptionRow?> GetActiveSubscriptionAsync(Guid organizationId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<SubscriptionRow>(
            """
            SELECT TOP (1) id AS Id, organization_id AS OrganizationId, plan_id AS PlanId,
                   status AS Status, current_period_end AS CurrentPeriodEnd,
                   cancel_at_period_end AS CancelAtPeriodEnd, cancel_requested_at AS CancelRequestedAt -- BILL-XXX (V082)
            FROM subscriptions
            WHERE organization_id = @organizationId
            ORDER BY created_at DESC
            """, new { organizationId }, ct);
}
