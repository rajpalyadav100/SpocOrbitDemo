using SpocOrbit.Platform.Application.Models.AuditRetention;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// DG-ON-013 F2: retention policies, cleanup runs and the cleanup operations. Every statement filters organization_id.
/// <c>@websiteId</c> NULL means the organization-wide policy: it covers websites that have no policy of their own.
/// Snapshots are never updated or deleted (they are archived through a side table); lifecycle history is never touched.
/// </summary>
public sealed class AuditRetentionRepository : IAuditRetentionRepository
{
    private readonly DapperDataAccess _db;
    public AuditRetentionRepository(DapperDataAccess db) => _db = db;

    private const string PolicyColumns =
        """
        id AS Id, organization_id AS OrganizationId, website_id AS WebsiteId, snapshot_retention_days AS SnapshotRetentionDays,
        page_data_retention_days AS PageDataRetentionDays, comparison_retention_days AS ComparisonRetentionDays,
        auto_cleanup_enabled AS AutoCleanupEnabled, created_by AS CreatedBy, updated_by AS UpdatedBy, created_at AS CreatedAt, updated_at AS UpdatedAt
        """;

    private const string RunColumns =
        """
        id AS Id, website_id AS WebsiteId, status AS Status, attempt_count AS AttemptCount, started_at AS StartedAt, completed_at AS CompletedAt,
        page_data_pages_purged AS PagePurged, comparisons_deleted AS ComparisonsDeleted, snapshots_archived AS SnapshotsArchived, error AS Error
        """;

    /// <summary>Which websites a policy scope covers (alias must expose organization_id and website_id).</summary>
    private static string Scope(string a) =>
        $"""
         ((@websiteId IS NOT NULL AND {a}.website_id = @websiteId)
           OR (@websiteId IS NULL AND NOT EXISTS (SELECT 1 FROM seo_audit_retention_policies sp
                                                  WHERE sp.organization_id = {a}.organization_id AND sp.website_id = {a}.website_id)))
         """;

    /// <summary>
    /// Pages eligible for purge: pages of finished (Completed/Failed/Cancelled) audits older than the cutoff, never the website's latest
    /// completed audit, and never pages that hold user work (performance fix plans/history/comparisons, page recommendations).
    /// </summary>
    private static readonly string PageEligibility =
        $"""
         FROM crawl_pages p
         JOIN crawl_jobs j ON j.id = p.crawl_job_id
         WHERE j.organization_id = @organizationId AND {Scope("j")}
           AND j.status IN (2, 3, 4) AND COALESCE(j.completed_at, j.requested_at) < @cutoff
           AND j.id <> ISNULL((SELECT TOP (1) l.id FROM crawl_jobs l WHERE l.website_id = j.website_id AND l.status = 2 ORDER BY l.completed_at DESC),
                              '00000000-0000-0000-0000-000000000000')
           AND NOT EXISTS (SELECT 1 FROM seo_performance_fix_plans x WHERE x.crawl_page_id = p.id)
           AND NOT EXISTS (SELECT 1 FROM seo_performance_fix_history x WHERE x.crawl_page_id = p.id)
           AND NOT EXISTS (SELECT 1 FROM seo_performance_comparisons x WHERE x.crawl_page_id = p.id)
           AND NOT EXISTS (SELECT 1 FROM seo_page_recommendations x WHERE x.crawl_page_id = p.id)
         """;

    private static readonly string SnapshotEligibility =
        $"""
         FROM seo_audit_snapshots s
         WHERE s.organization_id = @organizationId AND {Scope("s")} AND s.snapshot_created_at < @snapshotCutoff
           AND NOT EXISTS (SELECT 1 FROM seo_audit_snapshot_archives a WHERE a.snapshot_id = s.id)
           AND EXISTS (SELECT 1 FROM seo_audit_snapshots n WHERE n.website_id = s.website_id AND n.snapshot_created_at > s.snapshot_created_at)
           AND NOT EXISTS (SELECT 1 FROM seo_audit_snapshot_comparisons c
                           WHERE (c.from_snapshot_id = s.id OR c.to_snapshot_id = s.id) AND c.created_at >= @comparisonCutoff)
         """;

    // The newest crawl comparison of a website is the regression engine's baseline and is never deleted; reports keep their references.
    private static readonly string CrawlComparisonEligibility =
        $"""
         FROM crawl_comparisons c
         WHERE c.organization_id = @organizationId AND {Scope("c")} AND c.created_at < @cutoff
           AND EXISTS (SELECT 1 FROM crawl_comparisons n WHERE n.website_id = c.website_id AND n.created_at > c.created_at)
           AND NOT EXISTS (SELECT 1 FROM weekly_reports w WHERE w.comparison_id = c.id)
           AND NOT EXISTS (SELECT 1 FROM report_deliveries d WHERE d.comparison_id = c.id)
         """;

    private static readonly string SnapshotComparisonEligibility =
        $"""
         FROM seo_audit_snapshot_comparisons c
         WHERE c.organization_id = @organizationId AND {Scope("c")} AND c.created_at < @cutoff
         """;

    // ---------------- policies ----------------

    public async Task<RetentionPolicyRow?> GetPolicyAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default) =>
        (await _db.QueryAsync<RetentionPolicyRow>(
            $"""
             SELECT {PolicyColumns} FROM seo_audit_retention_policies
             WHERE organization_id = @organizationId AND ((@websiteId IS NULL AND website_id IS NULL) OR website_id = @websiteId)
             """, new { organizationId, websiteId }, ct)).FirstOrDefault();

    public async Task<RetentionPolicyRow> SavePolicyAsync(Guid organizationId, Guid? websiteId, RetentionPolicyValues v, Guid userId,
        DateTimeOffset now, string? previousJson, string newJson, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<RetentionPolicyRow>(
            $"""
             SET XACT_ABORT ON;
             BEGIN TRY
                 BEGIN TRAN;

                 DECLARE @id UNIQUEIDENTIFIER, @action NVARCHAR(20);
                 SELECT @id = id FROM seo_audit_retention_policies WITH (UPDLOCK, HOLDLOCK)
                 WHERE organization_id = @organizationId AND ((@websiteId IS NULL AND website_id IS NULL) OR website_id = @websiteId);

                 IF @id IS NULL
                 BEGIN
                     SET @id = NEWID();
                     SET @action = N'Created';
                     INSERT INTO seo_audit_retention_policies
                         (id, organization_id, website_id, snapshot_retention_days, page_data_retention_days, comparison_retention_days,
                          auto_cleanup_enabled, created_by, updated_by, created_at, updated_at)
                     VALUES (@id, @organizationId, @websiteId, @snapshotDays, @pageDays, @comparisonDays, @auto, @userId, @userId, @now, @now);
                 END
                 ELSE
                 BEGIN
                     SET @action = N'Updated';
                     UPDATE seo_audit_retention_policies
                     SET snapshot_retention_days = @snapshotDays, page_data_retention_days = @pageDays, comparison_retention_days = @comparisonDays,
                         auto_cleanup_enabled = @auto, updated_by = @userId, updated_at = @now
                     WHERE id = @id AND organization_id = @organizationId;
                 END

                 INSERT INTO seo_audit_retention_policy_events (organization_id, website_id, policy_id, action, previous_json, new_json, actor_user_id, created_at)
                 VALUES (@organizationId, @websiteId, @id, @action, @previousJson, @newJson, @userId, @now);

                 COMMIT;
                 SELECT {PolicyColumns} FROM seo_audit_retention_policies WHERE id = @id AND organization_id = @organizationId;
             END TRY
             BEGIN CATCH
                 IF @@TRANCOUNT > 0 ROLLBACK;
                 THROW;
             END CATCH
             """,
            new
            {
                organizationId, websiteId, snapshotDays = v.SnapshotRetentionDays, pageDays = v.PageDataRetentionDays,
                comparisonDays = v.ComparisonRetentionDays, auto = v.AutoCleanupEnabled, userId, now, previousJson, newJson
            }, ct);
        return rows.First();
    }

    public Task<IReadOnlyList<RetentionPolicyRow>> ListEnabledPoliciesAsync(int limit, CancellationToken ct = default) =>
        _db.QueryAsync<RetentionPolicyRow>(
            $"SELECT TOP (@limit) {PolicyColumns} FROM seo_audit_retention_policies WHERE auto_cleanup_enabled = 1 ORDER BY updated_at",
            new { limit }, ct);

    // ---------------- runs ----------------

    public async Task<Guid?> TryBeginRunAsync(Guid organizationId, Guid? websiteId, string idempotencyKey, DateTimeOffset now, int maxAttempts,
        DateTimeOffset staleBefore, CancellationToken ct = default)
    {
        var ids = await _db.QueryAsync<Guid>(
            """
            IF NOT EXISTS (SELECT 1 FROM seo_audit_cleanup_runs WITH (UPDLOCK, HOLDLOCK)
                           WHERE organization_id = @organizationId AND idempotency_key = @idempotencyKey)
            BEGIN
                INSERT INTO seo_audit_cleanup_runs (organization_id, website_id, idempotency_key, status, attempt_count, started_at)
                OUTPUT inserted.id
                VALUES (@organizationId, @websiteId, @idempotencyKey, N'Running', 1, @now);
            END
            ELSE
            BEGIN
                -- Re-open only a Failed run that has attempts left or a Running one that went stale; Completed runs are final.
                UPDATE seo_audit_cleanup_runs
                SET status = N'Running', attempt_count = attempt_count + 1, started_at = @now, completed_at = NULL, error = NULL
                OUTPUT inserted.id
                WHERE organization_id = @organizationId AND idempotency_key = @idempotencyKey
                  AND ((status = N'Failed' AND attempt_count < @maxAttempts) OR (status = N'Running' AND started_at < @staleBefore));
            END
            """,
            new { organizationId, websiteId, idempotencyKey, now, maxAttempts, staleBefore }, ct);
        return ids.Count == 0 ? null : ids[0];
    }

    public Task CompleteRunAsync(Guid runId, int pagesPurged, int comparisonsDeleted, int snapshotsArchived, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_audit_cleanup_runs
            SET status = N'Completed', completed_at = @now, page_data_pages_purged = @pagesPurged,
                comparisons_deleted = @comparisonsDeleted, snapshots_archived = @snapshotsArchived, error = NULL
            WHERE id = @runId
            """, new { runId, pagesPurged, comparisonsDeleted, snapshotsArchived, now }, ct);

    public Task FailRunAsync(Guid runId, string error, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "UPDATE seo_audit_cleanup_runs SET status = N'Failed', completed_at = @now, error = @error WHERE id = @runId",
            new { runId, error, now }, ct);

    // ---------------- cleanup operations ----------------

    public async Task<int> PurgePageDataAsync(Guid organizationId, Guid? websiteId, DateTimeOffset cutoff, int batchSize, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<int>(
            $"""
             SET XACT_ABORT ON;
             CREATE TABLE #pages (id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY);

             INSERT INTO #pages (id)
             SELECT TOP (@batch) p.id
             {PageEligibility};

             IF NOT EXISTS (SELECT 1 FROM #pages)
             BEGIN
                 SELECT 0;
                 RETURN;
             END

             -- Every table that depends on crawl_pages, directly or through other tables, is found from the live foreign keys
             -- (single-column keys), so a table added by a later migration is covered without touching this statement.
             DECLARE @plan TABLE (ord INT IDENTITY(1,1) PRIMARY KEY, stmt NVARCHAR(MAX) NOT NULL, depth INT NOT NULL);

             WITH fk AS (
                 SELECT f.parent_object_id AS child_id, f.referenced_object_id AS parent_id, cc.name AS child_col, pc.name AS parent_col
                 FROM sys.foreign_keys f
                 JOIN sys.foreign_key_columns k ON k.constraint_object_id = f.object_id
                 JOIN sys.columns cc ON cc.object_id = k.parent_object_id AND cc.column_id = k.parent_column_id
                 JOIN sys.columns pc ON pc.object_id = k.referenced_object_id AND pc.column_id = k.referenced_column_id
                 WHERE f.parent_object_id <> f.referenced_object_id
                   AND NOT EXISTS (SELECT 1 FROM sys.foreign_key_columns k2 WHERE k2.constraint_object_id = f.object_id AND k2.constraint_column_id > 1)
             ),
             walk AS (
                 SELECT fk.child_id, 1 AS depth,
                        CAST(QUOTENAME(fk.child_col) + N' IN (SELECT ' + QUOTENAME(fk.parent_col) + N' FROM #pages)' AS NVARCHAR(MAX)) AS predicate
                 FROM fk WHERE fk.parent_id = OBJECT_ID(N'dbo.crawl_pages')
                 UNION ALL
                 SELECT fk.child_id, w.depth + 1,
                        CAST(QUOTENAME(fk.child_col) + N' IN (SELECT ' + QUOTENAME(fk.parent_col) + N' FROM '
                             + QUOTENAME(OBJECT_SCHEMA_NAME(w.child_id)) + N'.' + QUOTENAME(OBJECT_NAME(w.child_id))
                             + N' WHERE ' + w.predicate + N')' AS NVARCHAR(MAX))
                 FROM walk w JOIN fk ON fk.parent_id = w.child_id
                 WHERE w.depth < 6
             )
             INSERT INTO @plan (stmt, depth)
             SELECT N'DELETE FROM ' + QUOTENAME(OBJECT_SCHEMA_NAME(w.child_id)) + N'.' + QUOTENAME(OBJECT_NAME(w.child_id)) + N' WHERE ' + w.predicate,
                    MAX(w.depth) OVER (PARTITION BY w.child_id)
             FROM walk w;

             -- Deepest dependents first: a table is deleted only after every table that references it.
             DECLARE @ordered TABLE (n INT IDENTITY(1,1) PRIMARY KEY, stmt NVARCHAR(MAX) NOT NULL);
             INSERT INTO @ordered (stmt) SELECT stmt FROM @plan GROUP BY stmt ORDER BY MAX(depth) DESC, stmt;

             BEGIN TRY
                 BEGIN TRAN;

                 DECLARE @n INT = 1, @count INT = (SELECT COUNT(*) FROM @ordered), @sql NVARCHAR(MAX);
                 WHILE @n <= @count
                 BEGIN
                     SELECT @sql = stmt FROM @ordered WHERE n = @n;
                     EXEC sp_executesql @sql;
                     SET @n = @n + 1;
                 END

                 DELETE FROM dbo.crawl_pages WHERE id IN (SELECT id FROM #pages);
                 DECLARE @purged INT = @@ROWCOUNT;

                 COMMIT;
                 SELECT @purged;
             END TRY
             BEGIN CATCH
                 IF @@TRANCOUNT > 0 ROLLBACK;
                 THROW;
             END CATCH
             """,
            new { organizationId, websiteId, cutoff, batch = batchSize }, ct, timeoutSeconds: 300);

    public async Task<int> DeleteExpiredComparisonsAsync(Guid organizationId, Guid? websiteId, DateTimeOffset cutoff, int batchSize, CancellationToken ct = default)
    {
        var args = new { organizationId, websiteId, cutoff, batch = batchSize };
        var pairs = await _db.ExecuteAsync($"DELETE TOP (@batch) c {SnapshotComparisonEligibility}", args, ct);
        var sequential = await _db.ExecuteAsync($"DELETE TOP (@batch) c {CrawlComparisonEligibility}", args, ct);
        return pairs + sequential;
    }

    public Task<int> ArchiveSnapshotsAsync(Guid organizationId, Guid? websiteId, DateTimeOffset snapshotCutoff, DateTimeOffset comparisonCutoff,
        Guid? runId, DateTimeOffset now, int batchSize, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            $"""
             INSERT INTO seo_audit_snapshot_archives (snapshot_id, organization_id, website_id, archived_at, cleanup_run_id)
             SELECT TOP (@batch) s.id, s.organization_id, s.website_id, @now, @runId
             {SnapshotEligibility}
             """,
            new { organizationId, websiteId, snapshotCutoff, comparisonCutoff, runId, now, batch = batchSize }, ct);

    public async Task<EligibleCountsRow> CountEligibleAsync(Guid organizationId, Guid? websiteId, CleanupCutoffs cutoffs, CancellationToken ct = default)
    {
        var args = new
        {
            organizationId, websiteId, cutoff = cutoffs.PageData, snapshotCutoff = cutoffs.Snapshots, comparisonCutoff = cutoffs.Comparisons
        };
        var pages = await _db.QuerySingleOrDefaultAsync<int>($"SELECT COUNT(*) {PageEligibility}", args, ct);
        var snapshots = await _db.QuerySingleOrDefaultAsync<int>($"SELECT COUNT(*) {SnapshotEligibility}", args, ct);

        // Comparisons use the comparison cutoff under the shared @cutoff name.
        var comparisonArgs = new { organizationId, websiteId, cutoff = cutoffs.Comparisons };
        var pairs = await _db.QuerySingleOrDefaultAsync<int>($"SELECT COUNT(*) {SnapshotComparisonEligibility}", comparisonArgs, ct);
        var sequential = await _db.QuerySingleOrDefaultAsync<int>($"SELECT COUNT(*) {CrawlComparisonEligibility}", comparisonArgs, ct);
        return new EligibleCountsRow { Pages = pages, Snapshots = snapshots, Comparisons = pairs + sequential };
    }

    public async Task<CleanupRunRow?> GetLastRunAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default) =>
        (await _db.QueryAsync<CleanupRunRow>(
            $"""
             SELECT TOP (1) {RunColumns} FROM seo_audit_cleanup_runs
             WHERE organization_id = @organizationId AND (@websiteId IS NULL OR website_id = @websiteId)
             ORDER BY started_at DESC
             """, new { organizationId, websiteId }, ct)).FirstOrDefault();

    public async Task<RowPage<CleanupRunRow>> ListRunsAsync(Guid organizationId, int page, int pageSize, CancellationToken ct = default)
    {
        var size = Math.Clamp(pageSize, 1, 100);
        var args = new { organizationId, offset = (Math.Max(1, page) - 1) * size, size };
        var items = await _db.QueryAsync<CleanupRunRow>(
            $"""
             SELECT {RunColumns} FROM seo_audit_cleanup_runs WHERE organization_id = @organizationId
             ORDER BY started_at DESC, id OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY
             """, args, ct);
        var total = await _db.QuerySingleOrDefaultAsync<long>("SELECT COUNT(*) FROM seo_audit_cleanup_runs WHERE organization_id = @organizationId", args, ct);
        return new RowPage<CleanupRunRow>(items, total);
    }
}
