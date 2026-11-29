using Microsoft.Data.SqlClient;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>BE-ON-011.10: Dapper access for the organization-level recommendation settings (one row per organization, no secrets).</summary>
public sealed class RecommendationSettingsRepository : IRecommendationSettingsRepository
{
    private readonly DapperDataAccess _db;
    public RecommendationSettingsRepository(DapperDataAccess db) => _db = db;

    public Task<RecommendationSettingsRow?> GetAsync(Guid organizationId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<RecommendationSettingsRow>(
            """
            SELECT rule_based_enabled AS RuleBasedEnabled, ai_enabled AS AiEnabled, default_status AS DefaultStatus, default_priority AS DefaultPriority,
                   default_assignee_id AS DefaultAssigneeId, create_fix_task_default AS CreateFixTaskDefault, show_ai_usage AS ShowAiUsage,
                   max_ai_credits_per_day AS MaxAiCreditsPerDay, allowed_models_json AS AllowedModelsJson, temperature AS Temperature, include_page_facts AS IncludePageFacts,
                   updated_at AS UpdatedAt
            FROM seo_recommendation_settings WHERE organization_id = @organizationId
            """, new { organizationId }, ct);

    public Task UpsertAsync(Guid organizationId, RecommendationSettingsRow r, Guid? userId, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            MERGE seo_recommendation_settings WITH (HOLDLOCK) AS t
            USING (SELECT @organizationId AS organization_id) AS s ON t.organization_id = s.organization_id
            WHEN MATCHED THEN UPDATE SET rule_based_enabled = @RuleBasedEnabled, ai_enabled = @AiEnabled, default_status = @DefaultStatus, default_priority = @DefaultPriority,
                default_assignee_id = @DefaultAssigneeId, create_fix_task_default = @CreateFixTaskDefault, show_ai_usage = @ShowAiUsage,
                max_ai_credits_per_day = @MaxAiCreditsPerDay, allowed_models_json = @AllowedModelsJson, temperature = @Temperature, include_page_facts = @IncludePageFacts,
                updated_by = @userId, updated_at = @UpdatedAt
            WHEN NOT MATCHED THEN INSERT (organization_id, rule_based_enabled, ai_enabled, default_status, default_priority, default_assignee_id, create_fix_task_default,
                show_ai_usage, max_ai_credits_per_day, allowed_models_json, temperature, include_page_facts, updated_by, updated_at)
                VALUES (@organizationId, @RuleBasedEnabled, @AiEnabled, @DefaultStatus, @DefaultPriority, @DefaultAssigneeId, @CreateFixTaskDefault, @ShowAiUsage,
                @MaxAiCreditsPerDay, @AllowedModelsJson, @Temperature, @IncludePageFacts, @userId, @UpdatedAt);
            """,
            new
            {
                organizationId, userId, r.RuleBasedEnabled, r.AiEnabled, r.DefaultStatus, r.DefaultPriority, r.DefaultAssigneeId, r.CreateFixTaskDefault, r.ShowAiUsage,
                r.MaxAiCreditsPerDay, r.AllowedModelsJson, r.Temperature, r.IncludePageFacts, r.UpdatedAt
            }, ct);
}

/// <summary>
/// GAP-31: Dapper access for recommendation write idempotency claims. The unique (organization_id, operation, idempotency_key) index decides which of
/// two concurrent requests with one key runs; every statement filters <c>organization_id</c>.
/// </summary>
public sealed class RecommendationRequestRepository : IRecommendationRequestRepository
{
    private const string Columns =
        "id, organization_id, website_id, operation, idempotency_key, request_hash, recommendation_id, response_json, created_by, created_at, completed_at";

    private readonly DapperDataAccess _db;
    public RecommendationRequestRepository(DapperDataAccess db) => _db = db;

    public async Task<bool> TryClaimAsync(RecommendationRequestRow r, CancellationToken ct = default)
    {
        try
        {
            await _db.ExecuteAsync(
                $"INSERT INTO seo_recommendation_requests ({Columns}) VALUES (@Id, @OrganizationId, @WebsiteId, @Operation, @IdempotencyKey, @RequestHash, @RecommendationId, " +
                "@ResponseJson, @CreatedBy, @CreatedAt, @CompletedAt)", r, ct);
            return true;
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return false;
        }
    }

    public Task<RecommendationRequestRow?> FindAsync(Guid organizationId, string operation, string idempotencyKey, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<RecommendationRequestRow>(
            $"SELECT {Columns} FROM seo_recommendation_requests WHERE organization_id = @organizationId AND operation = @operation AND idempotency_key = @idempotencyKey",
            new { organizationId, operation, idempotencyKey }, ct);

    public async Task<bool> TakeOverStaleAsync(Guid organizationId, Guid id, DateTimeOffset staleBefore, DateTimeOffset now, Guid? userId, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE seo_recommendation_requests SET created_at = @now, created_by = @userId
            WHERE id = @id AND organization_id = @organizationId AND completed_at IS NULL AND created_at < @staleBefore
            """, new { organizationId, id, staleBefore, now, userId }, ct) == 1;

    public Task CompleteAsync(Guid organizationId, Guid id, Guid? recommendationId, string responseJson, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_recommendation_requests SET recommendation_id = @recommendationId, response_json = @responseJson, completed_at = @now
            WHERE id = @id AND organization_id = @organizationId AND completed_at IS NULL
            """, new { organizationId, id, recommendationId, responseJson, now }, ct);

    public Task ReleaseAsync(Guid organizationId, Guid id, CancellationToken ct = default) =>
        _db.ExecuteAsync("DELETE FROM seo_recommendation_requests WHERE id = @id AND organization_id = @organizationId AND completed_at IS NULL", new { organizationId, id }, ct);
}

/// <summary>BE-ON-011.9: Dapper access for the tenant-scoped AI usage log. The unique (organization_id, idempotency_key) index makes a retry never charge twice.</summary>
public sealed class AiUsageRepository : IAiUsageRepository
{
    private const string Columns =
        "id, organization_id, website_id, recommendation_id, crawl_page_id, page_url, generation_type, credits, idempotency_key, model, response_json, created_by, created_at";

    private readonly DapperDataAccess _db;
    public AiUsageRepository(DapperDataAccess db) => _db = db;

    public Task<AiUsageLogRow?> FindByKeyAsync(Guid organizationId, string idempotencyKey, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<AiUsageLogRow>(
            $"SELECT {Columns} FROM seo_ai_usage_logs WHERE organization_id = @organizationId AND idempotency_key = @idempotencyKey", new { organizationId, idempotencyKey }, ct);

    public Task<AiUsageLogRow?> GetAsync(Guid organizationId, Guid id, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<AiUsageLogRow>(
            $"SELECT {Columns} FROM seo_ai_usage_logs WHERE organization_id = @organizationId AND id = @id", new { organizationId, id }, ct);

    public async Task<bool> TryAddAsync(AiUsageLogRow r, CancellationToken ct = default)
    {
        try
        {
            await _db.ExecuteAsync(
                $"INSERT INTO seo_ai_usage_logs ({Columns}) VALUES (@Id, @OrganizationId, @WebsiteId, @RecommendationId, @CrawlPageId, @PageUrl, @GenerationType, @Credits, " +
                "@IdempotencyKey, @Model, @ResponseJson, @CreatedBy, @CreatedAt)", r, ct);
            return true;
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return false;
        }
    }

    public async Task<long> SumCreditsSinceAsync(Guid organizationId, DateTimeOffset since, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<long>(
            "SELECT COALESCE(SUM(CAST(credits AS BIGINT)), 0) FROM seo_ai_usage_logs WHERE organization_id = @organizationId AND created_at >= @since", new { organizationId, since }, ct);

    public Task<IReadOnlyList<AiUsageByTypeRow>> SummarizeByTypeAsync(Guid organizationId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) =>
        _db.QueryAsync<AiUsageByTypeRow>(
            """
            SELECT generation_type AS GenerationType, SUM(CAST(credits AS BIGINT)) AS Credits, COUNT_BIG(*) AS [Count]
            FROM seo_ai_usage_logs
            WHERE organization_id = @organizationId AND created_at >= @from AND created_at < @to
            GROUP BY generation_type ORDER BY SUM(CAST(credits AS BIGINT)) DESC
            """, new { organizationId, from, to }, ct);

    public async Task<(IReadOnlyList<AiUsageLogRow> Items, long TotalCount)> ListAsync(Guid organizationId, DateTimeOffset? from, DateTimeOffset? to, int offset, int pageSize,
        CancellationToken ct = default)
    {
        // The stored response is not needed for the history list.
        var total = await _db.QuerySingleOrDefaultAsync<long>(
            "SELECT COUNT_BIG(*) FROM seo_ai_usage_logs WHERE organization_id = @organizationId AND (@from IS NULL OR created_at >= @from) AND (@to IS NULL OR created_at <= @to)",
            new { organizationId, from, to }, ct);
        var items = await _db.QueryAsync<AiUsageLogRow>(
            """
            SELECT id, organization_id, website_id, recommendation_id, crawl_page_id, page_url, generation_type, credits, idempotency_key, model, created_by, created_at
            FROM seo_ai_usage_logs WHERE organization_id = @organizationId AND (@from IS NULL OR created_at >= @from) AND (@to IS NULL OR created_at <= @to)
            ORDER BY created_at DESC, id OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
            """, new { organizationId, from, to, offset, pageSize }, ct);
        return (items, total);
    }
}
