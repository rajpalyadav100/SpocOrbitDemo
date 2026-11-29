using System.Text.Json;
using Dapper;
using Microsoft.Data.SqlClient;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// DG-ON-012 Flow 2: Dapper access for page-wise fix plans, checklist items, history and comparisons. Every query filters <c>organization_id</c>; all user input is a parameter and the SQL text is
/// constant. Multi-row writes are one batch in one transaction (XACT_ABORT rolls back on any error), using OPENJSON for the row sets. History and comparison rows are only ever inserted: there is
/// no update or delete statement for them, and comparisons are inserted once per audit pair, page, device, type and metric (unique index).
/// </summary>
public sealed class PerformanceFixPlanRepository : IPerformanceFixPlanRepository
{
    private const string PlanColumns =
        "p.id AS Id, p.organization_id AS OrganizationId, p.website_id AS WebsiteId, p.crawl_page_id AS CrawlPageId, p.page_url AS PageUrl, p.baseline_audit_id AS BaselineAuditId, p.target_score AS TargetScore, " +
        "p.title AS Title, p.description AS Description, p.status AS Status, p.created_by AS CreatedBy, p.created_at AS CreatedAt, p.updated_at AS UpdatedAt";

    private const string ItemColumns =
        "id AS Id, organization_id AS OrganizationId, plan_id AS PlanId, recommendation_id AS RecommendationId, title AS Title, description AS Description, metric_code AS MetricCode, priority AS Priority, " +
        "effort AS Effort, instructions AS Instructions, assigned_user_id AS AssignedUserId, status AS Status, started_at AS StartedAt, completed_at AS CompletedAt, notes AS Notes, created_at AS CreatedAt, updated_at AS UpdatedAt";

    private const string HistoryColumns =
        "id AS Id, organization_id AS OrganizationId, website_id AS WebsiteId, crawl_page_id AS CrawlPageId, plan_id AS PlanId, item_id AS ItemId, event_type AS EventType, previous_status AS PreviousStatus, " +
        "new_status AS NewStatus, recommendation_id AS RecommendationId, audit_id AS AuditId, baseline_audit_id AS BaselineAuditId, audit_event_id AS AuditEventId, notes AS Notes, changed_by AS ChangedBy, " +
        "changed_at AS ChangedAt, dedupe_key AS DedupeKey";

    private const string ComparisonColumns =
        "id AS Id, organization_id AS OrganizationId, website_id AS WebsiteId, crawl_page_id AS CrawlPageId, plan_id AS PlanId, baseline_audit_id AS BaselineAuditId, reaudit_id AS ReauditId, metric_code AS MetricCode, " +
        "device AS Device, measurement_type AS MeasurementType, baseline_value AS BaselineValue, updated_value AS UpdatedValue, difference AS Difference, improvement_percent AS ImprovementPercent, outcome AS Outcome, " +
        "unavailable_reason AS UnavailableReason, baseline_measurement_type AS BaselineMeasurementType, updated_measurement_type AS UpdatedMeasurementType, baseline_provider AS BaselineProvider, " +
        "updated_provider AS UpdatedProvider, baseline_measured_at AS BaselineMeasuredAt, updated_measured_at AS UpdatedMeasuredAt, created_by AS CreatedBy, compared_at AS ComparedAt";

    private const string InsertPlan =
        """
        INSERT INTO seo_performance_fix_plans (id, organization_id, website_id, crawl_page_id, page_url, baseline_audit_id, target_score, title, description, status, created_by, created_at, updated_at)
        VALUES (@Id, @OrganizationId, @WebsiteId, @CrawlPageId, @PageUrl, @BaselineAuditId, @TargetScore, @Title, @Description, @Status, @CreatedBy, @CreatedAt, @UpdatedAt);
        """;

    private const string InsertItemsFromJson =
        """
        INSERT INTO seo_performance_fix_plan_items (id, organization_id, plan_id, recommendation_id, title, description, metric_code, priority, effort, instructions, assigned_user_id, status, started_at, completed_at, notes, created_at, updated_at)
        SELECT id, organization_id, plan_id, recommendation_id, title, description, metric_code, priority, effort, instructions, assigned_user_id, status, started_at, completed_at, notes, created_at, updated_at
        FROM OPENJSON(@itemsJson) WITH (
            id UNIQUEIDENTIFIER '$.Id', organization_id UNIQUEIDENTIFIER '$.OrganizationId', plan_id UNIQUEIDENTIFIER '$.PlanId', recommendation_id UNIQUEIDENTIFIER '$.RecommendationId',
            title NVARCHAR(300) '$.Title', description NVARCHAR(2000) '$.Description', metric_code NVARCHAR(10) '$.MetricCode', priority NVARCHAR(10) '$.Priority', effort NVARCHAR(10) '$.Effort',
            instructions NVARCHAR(2000) '$.Instructions', assigned_user_id UNIQUEIDENTIFIER '$.AssignedUserId', status NVARCHAR(20) '$.Status', started_at DATETIMEOFFSET(7) '$.StartedAt',
            completed_at DATETIMEOFFSET(7) '$.CompletedAt', notes NVARCHAR(2000) '$.Notes', created_at DATETIMEOFFSET(7) '$.CreatedAt', updated_at DATETIMEOFFSET(7) '$.UpdatedAt');
        """;

    private const string InsertHistoryFromJson =
        """
        INSERT INTO seo_performance_fix_history (id, organization_id, website_id, crawl_page_id, plan_id, item_id, event_type, previous_status, new_status, recommendation_id, audit_id, baseline_audit_id, audit_event_id, notes, changed_by, changed_at, dedupe_key)
        SELECT id, organization_id, website_id, crawl_page_id, plan_id, item_id, event_type, previous_status, new_status, recommendation_id, audit_id, baseline_audit_id, audit_event_id, notes, changed_by, changed_at, dedupe_key
        FROM OPENJSON(@historyJson) WITH (
            id UNIQUEIDENTIFIER '$.Id', organization_id UNIQUEIDENTIFIER '$.OrganizationId', website_id UNIQUEIDENTIFIER '$.WebsiteId', crawl_page_id UNIQUEIDENTIFIER '$.CrawlPageId',
            plan_id UNIQUEIDENTIFIER '$.PlanId', item_id UNIQUEIDENTIFIER '$.ItemId', event_type NVARCHAR(30) '$.EventType', previous_status NVARCHAR(20) '$.PreviousStatus', new_status NVARCHAR(20) '$.NewStatus',
            recommendation_id UNIQUEIDENTIFIER '$.RecommendationId', audit_id UNIQUEIDENTIFIER '$.AuditId', baseline_audit_id UNIQUEIDENTIFIER '$.BaselineAuditId', audit_event_id UNIQUEIDENTIFIER '$.AuditEventId',
            notes NVARCHAR(2000) '$.Notes', changed_by UNIQUEIDENTIFIER '$.ChangedBy', changed_at DATETIMEOFFSET(7) '$.ChangedAt', dedupe_key NVARCHAR(100) '$.DedupeKey');
        """;

    private const string InsertComparisonsFromJson =
        """
        INSERT INTO seo_performance_comparisons (id, organization_id, website_id, crawl_page_id, plan_id, baseline_audit_id, reaudit_id, metric_code, device, measurement_type, baseline_value, updated_value, difference,
            improvement_percent, outcome, unavailable_reason, baseline_measurement_type, updated_measurement_type, baseline_provider, updated_provider, baseline_measured_at, updated_measured_at, created_by, compared_at)
        SELECT j.id, j.organization_id, j.website_id, j.crawl_page_id, j.plan_id, j.baseline_audit_id, j.reaudit_id, j.metric_code, j.device, j.measurement_type, j.baseline_value, j.updated_value, j.difference,
            j.improvement_percent, j.outcome, j.unavailable_reason, j.baseline_measurement_type, j.updated_measurement_type, j.baseline_provider, j.updated_provider, j.baseline_measured_at, j.updated_measured_at, j.created_by, j.compared_at
        FROM OPENJSON(@rowsJson) WITH (
            id UNIQUEIDENTIFIER '$.Id', organization_id UNIQUEIDENTIFIER '$.OrganizationId', website_id UNIQUEIDENTIFIER '$.WebsiteId', crawl_page_id UNIQUEIDENTIFIER '$.CrawlPageId', plan_id UNIQUEIDENTIFIER '$.PlanId',
            baseline_audit_id UNIQUEIDENTIFIER '$.BaselineAuditId', reaudit_id UNIQUEIDENTIFIER '$.ReauditId', metric_code NVARCHAR(10) '$.MetricCode', device NVARCHAR(20) '$.Device',
            measurement_type NVARCHAR(10) '$.MeasurementType', baseline_value DECIMAL(18, 4) '$.BaselineValue', updated_value DECIMAL(18, 4) '$.UpdatedValue', difference DECIMAL(18, 4) '$.Difference',
            improvement_percent DECIMAL(18, 2) '$.ImprovementPercent', outcome NVARCHAR(20) '$.Outcome', unavailable_reason NVARCHAR(300) '$.UnavailableReason',
            baseline_measurement_type NVARCHAR(10) '$.BaselineMeasurementType', updated_measurement_type NVARCHAR(10) '$.UpdatedMeasurementType', baseline_provider NVARCHAR(50) '$.BaselineProvider',
            updated_provider NVARCHAR(50) '$.UpdatedProvider', baseline_measured_at DATETIMEOFFSET(7) '$.BaselineMeasuredAt', updated_measured_at DATETIMEOFFSET(7) '$.UpdatedMeasuredAt',
            created_by UNIQUEIDENTIFIER '$.CreatedBy', compared_at DATETIMEOFFSET(7) '$.ComparedAt') AS j
        WHERE NOT EXISTS (
            SELECT 1 FROM seo_performance_comparisons c
            WHERE c.baseline_audit_id = j.baseline_audit_id AND c.reaudit_id = j.reaudit_id AND c.crawl_page_id = j.crawl_page_id
              AND c.device = j.device AND c.measurement_type = j.measurement_type AND c.metric_code = j.metric_code);
        """;

    private readonly DapperDataAccess _db;
    public PerformanceFixPlanRepository(DapperDataAccess db) => _db = db;

    private static string Serialize<T>(IEnumerable<T> rows) => JsonSerializer.Serialize(rows);

    // ---- plans ----

    public Task CreatePlanAsync(FixPlanRow plan, IReadOnlyList<FixPlanItemRow> items, IReadOnlyList<FixHistoryRow> history, CancellationToken ct = default)
    {
        var p = new DynamicParameters(plan);
        p.Add("itemsJson", Serialize(items));
        p.Add("historyJson", Serialize(history));
        // One batch, one transaction: the plan, its items and its history are created together or not at all.
        return _db.ExecuteAsync($"SET XACT_ABORT ON; BEGIN TRANSACTION; {InsertPlan} {InsertItemsFromJson} {InsertHistoryFromJson} COMMIT TRANSACTION;", p, ct);
    }

    public Task<FixPlanRow?> GetPlanAsync(Guid organizationId, Guid websiteId, Guid planId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<FixPlanRow>(
            $"SELECT {PlanColumns} FROM seo_performance_fix_plans p WHERE p.id = @planId AND p.organization_id = @organizationId AND p.website_id = @websiteId",
            new { organizationId, websiteId, planId }, ct);

    public async Task<(IReadOnlyList<FixPlanListRow> Items, long Total)> ListPlansAsync(Guid organizationId, Guid websiteId, Guid? crawlPageId, string? status, int offset, int take, CancellationToken ct = default)
    {
        const string where =
            """
            WHERE p.organization_id = @organizationId AND p.website_id = @websiteId
              AND (@crawlPageId IS NULL OR p.crawl_page_id = @crawlPageId) AND (@status IS NULL OR p.status = @status)
            """;
        var args = new { organizationId, websiteId, crawlPageId, status, offset, take };
        var total = await _db.QuerySingleOrDefaultAsync<long>($"SELECT COUNT(*) FROM seo_performance_fix_plans p {where}", args, ct);
        var items = await _db.QueryAsync<FixPlanListRow>(
            $"""
             SELECT {PlanColumns},
                    (SELECT COUNT(*) FROM seo_performance_fix_plan_items i WHERE i.plan_id = p.id AND i.organization_id = p.organization_id) AS ItemsTotal,
                    (SELECT COUNT(*) FROM seo_performance_fix_plan_items i WHERE i.plan_id = p.id AND i.organization_id = p.organization_id AND i.status = N'Completed') AS ItemsCompleted
             FROM seo_performance_fix_plans p {where}
             ORDER BY p.created_at DESC, p.id OFFSET @offset ROWS FETCH NEXT @take ROWS ONLY
             """, args, ct);
        return (items, total);
    }

    public Task UpdatePlanAsync(FixPlanRow plan, IReadOnlyList<FixHistoryRow> history, CancellationToken ct = default)
    {
        var p = new DynamicParameters(plan);
        p.Add("historyJson", Serialize(history));
        return _db.ExecuteAsync(
            $"""
             SET XACT_ABORT ON; BEGIN TRANSACTION;
             UPDATE seo_performance_fix_plans SET title = @Title, description = @Description, target_score = @TargetScore, status = @Status, updated_at = @UpdatedAt
             WHERE id = @Id AND organization_id = @OrganizationId;
             {InsertHistoryFromJson}
             COMMIT TRANSACTION;
             """, p, ct);
    }

    // ---- items ----

    public Task<IReadOnlyList<FixPlanItemRow>> ListItemsAsync(Guid organizationId, Guid planId, CancellationToken ct = default) =>
        _db.QueryAsync<FixPlanItemRow>(
            $"SELECT {ItemColumns} FROM seo_performance_fix_plan_items WHERE organization_id = @organizationId AND plan_id = @planId ORDER BY created_at, id",
            new { organizationId, planId }, ct);

    public Task<FixPlanItemRow?> GetItemAsync(Guid organizationId, Guid planId, Guid itemId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<FixPlanItemRow>(
            $"SELECT {ItemColumns} FROM seo_performance_fix_plan_items WHERE id = @itemId AND organization_id = @organizationId AND plan_id = @planId",
            new { organizationId, planId, itemId }, ct);

    public async Task<bool> TryAddItemAsync(FixPlanItemRow item, FixHistoryRow history, CancellationToken ct = default)
    {
        var p = new DynamicParameters();
        p.Add("itemsJson", Serialize(new[] { item }));
        p.Add("historyJson", Serialize(new[] { history }));
        try
        {
            await _db.ExecuteAsync($"SET XACT_ABORT ON; BEGIN TRANSACTION; {InsertItemsFromJson} {InsertHistoryFromJson} COMMIT TRANSACTION;", p, ct);
            return true;
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return false; // the recommendation is already on the plan (concurrent or repeated request)
        }
    }

    public Task UpdateItemAsync(FixPlanItemRow item, FixHistoryRow history, CancellationToken ct = default)
    {
        var p = new DynamicParameters(item);
        p.Add("historyJson", Serialize(new[] { history }));
        return _db.ExecuteAsync(
            $"""
             SET XACT_ABORT ON; BEGIN TRANSACTION;
             UPDATE seo_performance_fix_plan_items
             SET title = @Title, description = @Description, priority = @Priority, effort = @Effort, instructions = @Instructions, assigned_user_id = @AssignedUserId, notes = @Notes, updated_at = @UpdatedAt
             WHERE id = @Id AND organization_id = @OrganizationId AND plan_id = @PlanId;
             {InsertHistoryFromJson}
             COMMIT TRANSACTION;
             """, p, ct);
    }

    public async Task<bool> TryChangeItemStatusAsync(FixPlanItemRow item, string expectedStatus, FixHistoryRow history, CancellationToken ct = default)
    {
        var p = new DynamicParameters(item);
        p.Add("expectedStatus", expectedStatus);
        p.Add("historyJson", Serialize(new[] { history }));
        // The status only moves while it still has the value the caller read, so two concurrent changes cannot both be recorded from the same starting state.
        return await _db.QuerySingleOrDefaultAsync<bool>(
            $"""
             SET XACT_ABORT ON; BEGIN TRANSACTION;
             UPDATE seo_performance_fix_plan_items
             SET status = @Status, started_at = @StartedAt, completed_at = @CompletedAt, notes = @Notes, updated_at = @UpdatedAt
             WHERE id = @Id AND organization_id = @OrganizationId AND plan_id = @PlanId AND status = @expectedStatus;
             IF @@ROWCOUNT = 1
             BEGIN
                 {InsertHistoryFromJson}
                 COMMIT TRANSACTION;
                 SELECT CAST(1 AS BIT);
             END
             ELSE
             BEGIN
                 ROLLBACK TRANSACTION;
                 SELECT CAST(0 AS BIT);
             END
             """, p, ct);
    }

    // ---- history ----

    public async Task<(IReadOnlyList<FixHistoryRow> Items, long Total)> ListPlanHistoryAsync(Guid organizationId, Guid planId, int offset, int take, CancellationToken ct = default)
    {
        var args = new { organizationId, planId, offset, take };
        var total = await _db.QuerySingleOrDefaultAsync<long>("SELECT COUNT(*) FROM seo_performance_fix_history WHERE organization_id = @organizationId AND plan_id = @planId", args, ct);
        var items = await _db.QueryAsync<FixHistoryRow>(
            $"SELECT {HistoryColumns} FROM seo_performance_fix_history WHERE organization_id = @organizationId AND plan_id = @planId ORDER BY changed_at DESC, id OFFSET @offset ROWS FETCH NEXT @take ROWS ONLY", args, ct);
        return (items, total);
    }

    public Task<IReadOnlyList<FixHistoryRow>> ListPageHistoryAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, int take, CancellationToken ct = default) =>
        _db.QueryAsync<FixHistoryRow>(
            $"SELECT TOP (@take) {HistoryColumns} FROM seo_performance_fix_history WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_page_id = @crawlPageId ORDER BY changed_at DESC, id",
            new { organizationId, websiteId, crawlPageId, take }, ct);

    public async Task<bool> TryAddHistoryAsync(FixHistoryRow row, CancellationToken ct = default)
    {
        try
        {
            var written = await _db.ExecuteAsync(
                $"""
                 IF @dedupeKey IS NOT NULL AND EXISTS (SELECT 1 FROM seo_performance_fix_history WHERE dedupe_key = @dedupeKey) RETURN;
                 {InsertHistoryFromJson}
                 """, new { dedupeKey = row.DedupeKey, historyJson = Serialize(new[] { row }) }, ct);
            return written > 0;
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return false; // a concurrent request recorded the same event first
        }
    }

    // ---- comparisons ----

    public async Task<int> AddComparisonsAsync(IReadOnlyList<FixComparisonRow> rows, CancellationToken ct = default)
    {
        if (rows.Count == 0) return 0;
        try
        {
            return await _db.ExecuteAsync(InsertComparisonsFromJson, new { rowsJson = Serialize(rows) }, ct);
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return 0; // a concurrent request stored the same comparison first; stored rows are never changed
        }
    }

    public Task<IReadOnlyList<FixComparisonRow>> ListComparisonsAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, Guid? baselineAuditId, Guid? reauditId, int take, CancellationToken ct = default) =>
        _db.QueryAsync<FixComparisonRow>(
            $"""
             SELECT TOP (@take) {ComparisonColumns} FROM seo_performance_comparisons
             WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_page_id = @crawlPageId
               AND (@baselineAuditId IS NULL OR baseline_audit_id = @baselineAuditId) AND (@reauditId IS NULL OR reaudit_id = @reauditId)
             ORDER BY compared_at DESC, device, measurement_type, metric_code, id
             """, new { organizationId, websiteId, crawlPageId, baselineAuditId, reauditId, take }, ct);

    // ---- membership ----

    public async Task<bool> IsOrganizationMemberAsync(Guid organizationId, Guid userId, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<int>(
            "SELECT CASE WHEN EXISTS (SELECT 1 FROM organization_users WHERE organization_id = @organizationId AND user_id = @userId) THEN 1 ELSE 0 END",
            new { organizationId, userId }, ct) > 0;
}
