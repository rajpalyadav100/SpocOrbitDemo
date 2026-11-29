using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

public sealed class UsageRepository : IUsageRepository
{
    private readonly DapperDataAccess _db;
    public UsageRepository(DapperDataAccess db) => _db = db;

    public async Task<long> GetUsedAsync(Guid organizationId, string featureCode, DateTimeOffset periodStart, CancellationToken ct = default)
    {
        var value = await _db.QuerySingleOrDefaultAsync<long?>(
            """
            SELECT used_value FROM usage_counters
            WHERE organization_id = @organizationId AND feature_code = @featureCode AND period_start = @periodStart
            """,
            new { organizationId, featureCode, periodStart }, ct);
        return value ?? 0;
    }

    public Task IncrementAsync(Guid organizationId, string featureCode, DateTimeOffset periodStart, DateTimeOffset periodEnd, long delta, CancellationToken ct = default) =>
        // Atomic upsert: concurrent callers serialize on the unique (org, feature, period) row.
        _db.ExecuteAsync(
            """
            MERGE usage_counters WITH (HOLDLOCK) AS t
            USING (SELECT @organizationId AS organization_id, @featureCode AS feature_code, @periodStart AS period_start) AS s
                ON t.organization_id = s.organization_id AND t.feature_code = s.feature_code AND t.period_start = s.period_start
            WHEN MATCHED THEN
                UPDATE SET used_value = t.used_value + @delta,
                           updated_at = SYSDATETIMEOFFSET()
            WHEN NOT MATCHED THEN
                INSERT (id, organization_id, feature_code, period_start, period_end, used_value)
                VALUES (@id, @organizationId, @featureCode, @periodStart, @periodEnd, @delta);
            """,
            new { id = Guid.NewGuid(), organizationId, featureCode, periodStart, periodEnd, delta }, ct);

    public Task AddEventAsync(Guid organizationId, string featureCode, long delta, Guid? actorUserId, string? note, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            INSERT INTO usage_events (id, organization_id, feature_code, delta, actor_user_id, note)
            VALUES (@id, @organizationId, @featureCode, @delta, @actorUserId, @note)
            """,
            new { id = Guid.NewGuid(), organizationId, featureCode, delta, actorUserId, note }, ct);
}
