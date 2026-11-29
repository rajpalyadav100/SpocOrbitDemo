using System.Text.Json;
using Microsoft.Data.SqlClient;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// DG-ON-012: Dapper access for page performance audits, metrics, issues and recommendations. Crawl pages have no tenant column of their own, so page reads are joined to
/// <c>crawl_jobs</c> and filtered by organization and website; every other table filters <c>organization_id</c> directly. All user input is a parameter; SQL text is constant
/// (sort fields come from allow-lists). Nothing is deleted: results are inserted once per audit, page, device and metric/rule (unique indexes), so re-processing never duplicates.
/// </summary>
public sealed class PerformanceRepository : IPerformanceRepository
{
    private readonly DapperDataAccess _db;
    public PerformanceRepository(DapperDataAccess db) => _db = db;

    // ---- eligibility ----

    public Task<Guid?> GetLatestCompletedCrawlJobIdAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<Guid?>(
            """
            SELECT TOP (1) id FROM crawl_jobs
            WHERE organization_id = @organizationId AND website_id = @websiteId AND status = 2
            ORDER BY completed_at DESC, id
            """, new { organizationId, websiteId }, ct);

    // Eligible = fetched, 2xx pages with extracted page facts (HTML pages), joined to the job so the tenant is proven by the query.
    public Task<IReadOnlyList<PerformancePageRow>> ListEligiblePagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<Guid>? pageIds, int take, CancellationToken ct = default) =>
        _db.QueryAsync<PerformancePageRow>(
            """
            SELECT TOP (@take) p.id AS CrawlPageId, p.crawl_job_id AS CrawlJobId, p.url AS Url
            FROM crawl_pages p
            JOIN crawl_jobs j ON j.id = p.crawl_job_id
            JOIN SEO_PageFacts pf ON pf.crawl_page_id = p.id AND pf.extraction_status = 1
            WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId
              AND p.status = 1 AND p.status_code BETWEEN 200 AND 299
              AND (@pageIdsJson IS NULL OR p.id IN (SELECT CAST(value AS UNIQUEIDENTIFIER) FROM OPENJSON(@pageIdsJson)))
            ORDER BY p.depth, p.url, p.id
            """, new { organizationId, websiteId, crawlJobId, take, pageIdsJson = pageIds is null ? null : JsonSerializer.Serialize(pageIds) }, ct);

    public Task<PerformancePageRow?> GetPageAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<PerformancePageRow>(
            """
            SELECT p.id AS CrawlPageId, p.crawl_job_id AS CrawlJobId, p.url AS Url
            FROM crawl_pages p
            JOIN crawl_jobs j ON j.id = p.crawl_job_id
            WHERE p.id = @crawlPageId AND j.organization_id = @organizationId AND j.website_id = @websiteId
            """, new { organizationId, websiteId, crawlPageId }, ct);

    // ---- run queue ----

    private sealed class EnqueueRow
    {
        public Guid Id { get; set; }
        public bool Created { get; set; }
    }

    public async Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string scope, string devices, string provider,
        IReadOnlyList<PerformanceTargetInsert> targets, Guid? requestedBy, DateTimeOffset now, CancellationToken ct = default)
    {
        var targetsJson = JsonSerializer.Serialize(targets.Select(t => new { crawlPageId = t.CrawlPageId, pageUrl = t.PageUrl, device = t.Device }));
        try
        {
            // One batch, one transaction: the audit and all its targets are created together or not at all. XACT_ABORT rolls back on any error.
            var row = await _db.QuerySingleOrDefaultAsync<EnqueueRow>(
                """
                SET XACT_ABORT ON;
                DECLARE @existing UNIQUEIDENTIFIER = (
                    SELECT TOP (1) id FROM seo_performance_audits
                    WHERE organization_id = @organizationId AND website_id = @websiteId AND status IN (N'Pending', N'Running'));
                IF @existing IS NOT NULL
                    SELECT @existing AS Id, CAST(0 AS BIT) AS Created;
                ELSE
                BEGIN
                    BEGIN TRANSACTION;
                    INSERT INTO seo_performance_audits (id, organization_id, website_id, crawl_job_id, scope, devices, provider, status, targets_total, requested_by, requested_at)
                    VALUES (@id, @organizationId, @websiteId, @crawlJobId, @scope, @devices, @provider, N'Pending', @targetCount, @requestedBy, @now);
                    INSERT INTO seo_performance_audit_targets (id, organization_id, audit_id, website_id, crawl_page_id, page_url, device)
                    SELECT NEWID(), @organizationId, @id, @websiteId, t.crawlPageId, t.pageUrl, t.device
                    FROM OPENJSON(@targetsJson) WITH (crawlPageId UNIQUEIDENTIFIER '$.crawlPageId', pageUrl NVARCHAR(2048) '$.pageUrl', device NVARCHAR(20) '$.device') t;
                    COMMIT TRANSACTION;
                    SELECT @id AS Id, CAST(1 AS BIT) AS Created;
                END
                """, new { id = Guid.NewGuid(), organizationId, websiteId, crawlJobId, scope, devices, provider, targetCount = targets.Count, requestedBy, now, targetsJson }, ct);
            return (row!.Id, row.Created);
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            // Lost the race against a concurrent request: return the audit that won.
            var existing = await GetLatestAuditAsync(organizationId, websiteId, ct);
            if (existing is null) throw;
            return (existing.Id, false);
        }
    }

    public Task<PerformanceWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<PerformanceWorkItem>(
            """
            WITH next AS (
                SELECT TOP (1) id FROM seo_performance_audits WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE status = N'Pending' OR (status = N'Running' AND claimed_at <= @leaseCutoff)
                ORDER BY requested_at)
            UPDATE a SET status = N'Running', claimed_at = @now, started_at = COALESCE(a.started_at, @now), attempt_count = a.attempt_count + 1
            OUTPUT inserted.id AS Id, inserted.organization_id AS OrganizationId, inserted.website_id AS WebsiteId, inserted.crawl_job_id AS CrawlJobId,
                   inserted.attempt_count AS AttemptCount
            FROM seo_performance_audits a JOIN next n ON n.id = a.id
            """, new { now, leaseCutoff }, ct);

    public Task<IReadOnlyList<PerformanceTargetRow>> ListPendingTargetsAsync(Guid organizationId, Guid auditId, int take, CancellationToken ct = default) =>
        _db.QueryAsync<PerformanceTargetRow>(
            """
            SELECT TOP (@take) id AS Id, audit_id AS AuditId, crawl_page_id AS CrawlPageId, page_url AS PageUrl, device AS Device, status AS Status, attempt_count AS AttemptCount
            FROM seo_performance_audit_targets
            WHERE organization_id = @organizationId AND audit_id = @auditId AND status = N'Pending'
            ORDER BY created_at, id
            """, new { organizationId, auditId, take }, ct);

    public Task CompleteTargetAsync(Guid organizationId, Guid targetId, string status, string? errorCode, string? providerVersion, DateTimeOffset? measuredAt, string? diagnosticsJson, int attempts, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_performance_audit_targets
            SET status = @status, error_code = @errorCode, provider_version = @providerVersion, measured_at = @measuredAt, diagnostics_json = @diagnosticsJson,
                attempt_count = @attempts, updated_at = SYSDATETIMEOFFSET()
            WHERE id = @targetId AND organization_id = @organizationId
            """, new { organizationId, targetId, status, errorCode, providerVersion, measuredAt, diagnosticsJson, attempts }, ct);

    public async Task<PerformanceTargetCounts> CountTargetsAsync(Guid organizationId, Guid auditId, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<PerformanceTargetCounts>(
            """
            SELECT COUNT(*) AS Total, COALESCE(SUM(CASE WHEN status = N'Pending' THEN 1 ELSE 0 END), 0) AS Pending,
                   COALESCE(SUM(CASE WHEN status = N'Failed' THEN 1 ELSE 0 END), 0) AS Failed
            FROM seo_performance_audit_targets
            WHERE organization_id = @organizationId AND audit_id = @auditId
            """, new { organizationId, auditId }, ct).ConfigureAwait(false) ?? new PerformanceTargetCounts();

    public Task UpdateProgressAsync(Guid auditId, int done, int failed, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_performance_audits SET targets_done = @done, targets_failed = @failed, claimed_at = @now
            WHERE id = @auditId AND status = N'Running'
            """, new { auditId, done, failed, now }, ct);

    public Task CompleteAsync(Guid auditId, string status, int done, int failed, DateTimeOffset completedAt, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_performance_audits
            SET status = @status, targets_done = @done, targets_failed = @failed, error_code = NULL, completed_at = @completedAt
            WHERE id = @auditId AND status = N'Running'
            """, new { auditId, status, done, failed, completedAt }, ct);

    public Task RequeueAsync(Guid auditId, string errorCode, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_performance_audits SET status = N'Pending', error_code = @errorCode, claimed_at = NULL
            WHERE id = @auditId AND status = N'Running'
            """, new { auditId, errorCode }, ct);

    public Task FailAsync(Guid auditId, string errorCode, DateTimeOffset completedAt, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_performance_audits SET status = N'Failed', error_code = @errorCode, completed_at = @completedAt
            WHERE id = @auditId AND status IN (N'Pending', N'Running')
            """, new { auditId, errorCode, completedAt }, ct);

    // ---- writes of results ----

    public Task SaveMetricsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<PerformanceMetricInsert> metrics, CancellationToken ct = default)
    {
        if (metrics.Count == 0) return Task.CompletedTask;
        var json = JsonSerializer.Serialize(metrics.Select(m => new
        {
            auditId = m.AuditId, crawlPageId = m.CrawlPageId, pageUrl = m.PageUrl, measurementType = m.MeasurementType, provider = m.Provider, providerVersion = m.ProviderVersion, device = m.Device,
            metricCode = m.MetricCode, metricName = m.MetricName, metricValue = m.MetricValue, metricUnit = m.MetricUnit, rating = m.Rating, measuredAt = m.MeasuredAt, testConditions = m.TestConditions
        }));
        // Insert-if-absent per (audit, page, device, measurement type, metric): re-processing a target never duplicates a metric.
        return _db.ExecuteAsync(
            """
            INSERT INTO seo_page_performance_metrics (id, organization_id, website_id, crawl_job_id, audit_id, crawl_page_id, page_url, measurement_type, source, source_version, device_type,
                                                      metric_code, metric_name, metric_value, metric_unit, metric_rating, measured_at, test_conditions)
            SELECT NEWID(), @organizationId, @websiteId, @crawlJobId, m.auditId, m.crawlPageId, m.pageUrl, m.measurementType, m.provider, m.providerVersion, m.device,
                   m.metricCode, m.metricName, m.metricValue, COALESCE(m.metricUnit, N''), COALESCE(REPLACE(m.rating, N'NeedsImprovement', N'Needs Improvement'), N'Unavailable'), m.measuredAt, m.testConditions
            FROM OPENJSON(@json) WITH (
                auditId UNIQUEIDENTIFIER '$.auditId', crawlPageId UNIQUEIDENTIFIER '$.crawlPageId', pageUrl NVARCHAR(2048) '$.pageUrl', measurementType NVARCHAR(10) '$.measurementType',
                provider NVARCHAR(50) '$.provider', providerVersion NVARCHAR(100) '$.providerVersion', device NVARCHAR(20) '$.device', metricCode NVARCHAR(10) '$.metricCode',
                metricName NVARCHAR(100) '$.metricName', metricValue DECIMAL(18, 4) '$.metricValue', metricUnit NVARCHAR(20) '$.metricUnit', rating NVARCHAR(20) '$.rating',
                measuredAt DATETIMEOFFSET(7) '$.measuredAt', testConditions NVARCHAR(1000) '$.testConditions') m
            WHERE NOT EXISTS (
                SELECT 1 FROM seo_page_performance_metrics x
                WHERE x.audit_id = m.auditId AND x.crawl_page_id = m.crawlPageId AND x.device_type = m.device AND x.measurement_type = m.measurementType AND x.metric_code = m.metricCode)
            """, new { organizationId, websiteId, crawlJobId, json }, ct);
    }

    public Task SaveIssuesAsync(Guid organizationId, Guid websiteId, IReadOnlyList<PerformanceIssueInsert> issues, CancellationToken ct = default)
    {
        if (issues.Count == 0) return Task.CompletedTask;
        var json = JsonSerializer.Serialize(issues.Select(i => new
        {
            auditId = i.AuditId, crawlPageId = i.CrawlPageId, pageUrl = i.PageUrl, device = i.Device, ruleCode = i.RuleCode, ruleVersion = i.RuleVersion, title = i.Title, kind = i.Kind,
            metricCode = i.MetricCode, severity = i.Severity, evidence = i.EvidenceJson, source = i.Source, savingsMs = i.SavingsMs, savingsBytes = i.SavingsBytes, detectedAt = i.DetectedAt
        }));
        return _db.ExecuteAsync(
            """
            INSERT INTO seo_performance_issues (id, organization_id, website_id, audit_id, crawl_page_id, page_url, device, rule_code, rule_version, title, kind, metric_code, severity,
                                                evidence_json, source, savings_ms, savings_bytes, detected_at)
            SELECT NEWID(), @organizationId, @websiteId, i.auditId, i.crawlPageId, i.pageUrl, i.device, i.ruleCode, i.ruleVersion, i.title, i.kind, i.metricCode, i.severity,
                   i.evidence, i.source, i.savingsMs, i.savingsBytes, i.detectedAt
            FROM OPENJSON(@json) WITH (
                auditId UNIQUEIDENTIFIER '$.auditId', crawlPageId UNIQUEIDENTIFIER '$.crawlPageId', pageUrl NVARCHAR(2048) '$.pageUrl', device NVARCHAR(20) '$.device',
                ruleCode NVARCHAR(30) '$.ruleCode', ruleVersion NVARCHAR(20) '$.ruleVersion', title NVARCHAR(300) '$.title', kind NVARCHAR(20) '$.kind', metricCode NVARCHAR(10) '$.metricCode',
                severity NVARCHAR(10) '$.severity', evidence NVARCHAR(MAX) '$.evidence', source NVARCHAR(50) '$.source', savingsMs DECIMAL(18, 2) '$.savingsMs',
                savingsBytes DECIMAL(18, 2) '$.savingsBytes', detectedAt DATETIMEOFFSET(7) '$.detectedAt') i
            WHERE NOT EXISTS (
                SELECT 1 FROM seo_performance_issues x WHERE x.audit_id = i.auditId AND x.crawl_page_id = i.crawlPageId AND x.device = i.device AND x.rule_code = i.ruleCode)
            """, new { organizationId, websiteId, json }, ct);
    }

    public async Task<bool> TryAddRecommendationAsync(Guid organizationId, PerformanceRecommendationInsert r, DateTimeOffset now, CancellationToken ct = default)
    {
        var rows = await _db.ExecuteAsync(
            """
            INSERT INTO seo_performance_recommendations (id, organization_id, website_id, audit_id, crawl_page_id, page_url, issue_id, metric_code, category, rule_code, title, description,
                                                         suggested_action, priority, effort, est_savings_ms, est_savings_bytes, source, status, fingerprint, created_at, updated_at)
            SELECT @id, @organizationId, @websiteId, @auditId, @crawlPageId, @pageUrl, @issueId, @metricCode, @category, @ruleCode, @title, @description, @suggestedAction, @priority, @effort,
                   @savingsMs, @savingsBytes, N'Rule', N'Pending', @fingerprint, @now, @now
            WHERE NOT EXISTS (SELECT 1 FROM seo_performance_recommendations WHERE website_id = @websiteId AND fingerprint = @fingerprint)
            """,
            new
            {
                id = Guid.NewGuid(), organizationId, websiteId = r.WebsiteId, auditId = r.AuditId, crawlPageId = r.CrawlPageId, pageUrl = r.PageUrl, issueId = r.IssueId, metricCode = r.MetricCode,
                category = r.Category, ruleCode = r.RuleCode, title = r.Title, description = r.Description, suggestedAction = r.SuggestedAction, priority = r.Priority, effort = r.Effort,
                savingsMs = r.EstimatedSavingsMs, savingsBytes = r.EstimatedSavingsBytes, fingerprint = r.Fingerprint, now
            }, ct);
        return rows > 0;
    }

    public async Task<bool> TrySetAiExplanationAsync(Guid organizationId, Guid recommendationId, string explanationJson, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE seo_performance_recommendations SET ai_explanation_json = @explanationJson, updated_at = @now
            WHERE id = @recommendationId AND organization_id = @organizationId AND ai_explanation_json IS NULL
            """, new { organizationId, recommendationId, explanationJson, now }, ct) > 0;

    // ---- reads ----

    private const string AuditColumns =
        """
        id AS Id, website_id AS WebsiteId, crawl_job_id AS CrawlJobId, scope AS Scope, devices AS Devices, provider AS Provider, status AS Status, targets_total AS TargetsTotal,
        targets_done AS TargetsDone, targets_failed AS TargetsFailed, error_code AS ErrorCode, requested_at AS RequestedAt, started_at AS StartedAt, completed_at AS CompletedAt
        """;

    public Task<PerformanceAuditRow?> GetAuditAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<PerformanceAuditRow>(
            $"SELECT {AuditColumns} FROM seo_performance_audits WHERE id = @auditId AND organization_id = @organizationId AND website_id = @websiteId",
            new { organizationId, websiteId, auditId }, ct);

    public Task<IReadOnlyList<PerformanceAuditRow>> ListAuditsAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default) =>
        _db.QueryAsync<PerformanceAuditRow>(
            $"SELECT TOP (@take) {AuditColumns} FROM seo_performance_audits WHERE organization_id = @organizationId AND website_id = @websiteId ORDER BY requested_at DESC, id",
            new { organizationId, websiteId, take }, ct);

    public Task<PerformanceAuditRow?> GetLatestAuditAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<PerformanceAuditRow>(
            $"SELECT TOP (1) {AuditColumns} FROM seo_performance_audits WHERE organization_id = @organizationId AND website_id = @websiteId ORDER BY requested_at DESC, id",
            new { organizationId, websiteId }, ct);

    public Task<IReadOnlyList<PerformanceTargetStatusRow>> ListTargetStatusesAsync(Guid organizationId, Guid auditId, int take, CancellationToken ct = default) =>
        _db.QueryAsync<PerformanceTargetStatusRow>(
            """
            SELECT TOP (@take) crawl_page_id AS CrawlPageId, page_url AS PageUrl, device AS Device, status AS Status, error_code AS ErrorCode, measured_at AS MeasuredAt
            FROM seo_performance_audit_targets
            WHERE organization_id = @organizationId AND audit_id = @auditId
            ORDER BY page_url, device, id
            """, new { organizationId, auditId, take }, ct);

    public Task<string?> GetTargetDiagnosticsAsync(Guid organizationId, Guid auditId, Guid crawlPageId, string device, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<string?>(
            """
            SELECT diagnostics_json FROM seo_performance_audit_targets
            WHERE organization_id = @organizationId AND audit_id = @auditId AND crawl_page_id = @crawlPageId AND device = @device
            """, new { organizationId, auditId, crawlPageId, device }, ct);

    private const string MetricColumns =
        """
        id AS Id, audit_id AS AuditId, crawl_page_id AS CrawlPageId, page_url AS PageUrl, measurement_type AS MeasurementType, source AS Provider, source_version AS ProviderVersion,
        device_type AS Device, metric_code AS MetricCode, metric_name AS MetricName, metric_value AS MetricValue, metric_unit AS MetricUnit, NULLIF(REPLACE(metric_rating, N'Needs Improvement', N'NeedsImprovement'), N'Unavailable') AS Rating, measured_at AS MeasuredAt,
        test_conditions AS TestConditions
        """;

    // Page list: one row per page, device and Lab/Field measurement. Without an audit filter it is the latest audit that measured that combination.
    private const string PageListCte =
        """
        WITH scoped AS (
            SELECT m.crawl_page_id, m.page_url, m.audit_id, m.device_type AS device, m.measurement_type, m.source AS provider, m.metric_code, m.metric_value,
                   NULLIF(REPLACE(m.metric_rating, N'Needs Improvement', N'NeedsImprovement'), N'Unavailable') AS rating, m.measured_at,
                   DENSE_RANK() OVER (PARTITION BY m.crawl_page_id, m.device_type, m.measurement_type ORDER BY m.measured_at DESC, m.audit_id) AS rnk
            FROM seo_page_performance_metrics m
            WHERE m.organization_id = @organizationId AND m.website_id = @websiteId AND m.audit_id IS NOT NULL AND m.crawl_page_id IS NOT NULL
              AND (@auditId IS NULL OR m.audit_id = @auditId)
              AND (@device IS NULL OR m.device_type = @device)
              AND (@measurementType IS NULL OR m.measurement_type = @measurementType)
              AND (@source IS NULL OR m.source = @source)
              AND (@search IS NULL OR m.page_url LIKE N'%' + @search + N'%' ESCAPE N'\')
              AND (@dateFrom IS NULL OR m.measured_at >= @dateFrom) AND (@dateTo IS NULL OR m.measured_at <= @dateTo)
        ),
        pivoted AS (
            SELECT crawl_page_id AS CrawlPageId, MAX(page_url) AS PageUrl, audit_id AS AuditId, device AS Device, measurement_type AS MeasurementType, MAX(provider) AS Provider,
                   MAX(measured_at) AS MeasuredAt,
                   MAX(CASE WHEN metric_code = N'SCORE' THEN metric_value END) AS Score,
                   MAX(CASE WHEN metric_code = N'LCP' THEN metric_value END) AS Lcp,
                   MAX(CASE WHEN metric_code = N'INP' THEN metric_value END) AS Inp,
                   MAX(CASE WHEN metric_code = N'CLS' THEN metric_value END) AS Cls,
                   MAX(CASE WHEN metric_code IN (N'LCP', N'INP', N'CLS') THEN CASE rating WHEN N'Poor' THEN 3 WHEN N'NeedsImprovement' THEN 2 WHEN N'Good' THEN 1 END END) AS RatingRank,
                   MAX(CASE WHEN metric_code = @metric THEN 1 ELSE 0 END) AS HasMetric
            FROM scoped
            WHERE (@auditId IS NOT NULL OR rnk = 1)
            GROUP BY crawl_page_id, audit_id, device, measurement_type
        )
        """;

    public async Task<(IReadOnlyList<PerformancePageListRow> Items, long Total)> ListPagesAsync(Guid organizationId, Guid websiteId, PerformancePageFilter f, int offset, int take, CancellationToken ct = default)
    {
        // Sort field and direction come from allow-lists (never from user text).
        var sortColumn = string.Equals(f.SortBy, "score", StringComparison.OrdinalIgnoreCase) ? "Score" : "MeasuredAt";
        var direction = f.Descending || f.SortBy is null ? "DESC" : "ASC";
        var where = "WHERE (@metric IS NULL OR HasMetric = 1) AND (@ratingRank IS NULL OR RatingRank = @ratingRank)";
        var p = new
        {
            organizationId, websiteId, auditId = f.AuditId, device = f.Device, measurementType = f.MeasurementType, source = f.Source, search = Escape(f.Search), dateFrom = f.From, dateTo = f.To,
            metric = f.Metric, ratingRank = f.Rating switch { "Good" => (int?)1, "NeedsImprovement" => 2, "Poor" => 3, _ => null }, offset, take
        };

        var total = await _db.QuerySingleOrDefaultAsync<long>($"{PageListCte} SELECT COUNT(*) FROM pivoted {where}", p, ct, "perf_pages_count", 30);
        var items = await _db.QueryAsync<PerformancePageListRow>(
            $"""
             {PageListCte}
             SELECT CrawlPageId, PageUrl, AuditId, Device, MeasurementType, Provider, MeasuredAt, Score, Lcp, Inp, Cls, RatingRank
             FROM pivoted {where}
             ORDER BY {sortColumn} {direction}, PageUrl, CrawlPageId, Device, MeasurementType
             OFFSET @offset ROWS FETCH NEXT @take ROWS ONLY
             """, p, ct, "perf_pages_list", 30);
        return (items, total);
    }

    // Latest value per device, Lab/Field and metric (or the values of one audit).
    public Task<IReadOnlyList<PerformanceMetricRow>> ListLatestMetricsForPageAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, Guid? auditId, CancellationToken ct = default) =>
        _db.QueryAsync<PerformanceMetricRow>(
            $"""
             SELECT {MetricColumns} FROM (
                 SELECT *, ROW_NUMBER() OVER (PARTITION BY device_type, measurement_type, metric_code ORDER BY measured_at DESC, id) AS rn
                 FROM seo_page_performance_metrics
                 WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_page_id = @crawlPageId AND audit_id IS NOT NULL AND metric_value IS NOT NULL
                   AND (@auditId IS NULL OR audit_id = @auditId)) x
             WHERE rn = 1
             ORDER BY device_type, measurement_type, metric_code
             """, new { organizationId, websiteId, crawlPageId, auditId }, ct);

    public async Task<(IReadOnlyList<PerformanceMetricRow> Items, long Total)> ListMetricHistoryAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, PerformanceMetricFilter f, int offset, int take, CancellationToken ct = default)
    {
        const string where =
            """
            WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_page_id = @crawlPageId AND audit_id IS NOT NULL AND metric_value IS NOT NULL
              AND (@auditId IS NULL OR audit_id = @auditId) AND (@device IS NULL OR device_type = @device) AND (@measurementType IS NULL OR measurement_type = @measurementType)
              AND (@metric IS NULL OR metric_code = @metric) AND (@dateFrom IS NULL OR measured_at >= @dateFrom) AND (@dateTo IS NULL OR measured_at <= @dateTo)
            """;
        var p = new { organizationId, websiteId, crawlPageId, auditId = f.AuditId, device = f.Device, measurementType = f.MeasurementType, metric = f.Metric, dateFrom = f.From, dateTo = f.To, offset, take };
        var total = await _db.QuerySingleOrDefaultAsync<long>($"SELECT COUNT(*) FROM seo_page_performance_metrics {where}", p, ct);
        var items = await _db.QueryAsync<PerformanceMetricRow>(
            $"SELECT {MetricColumns} FROM seo_page_performance_metrics {where} ORDER BY measured_at DESC, metric_code, device_type, measurement_type, id OFFSET @offset ROWS FETCH NEXT @take ROWS ONLY", p, ct);
        return (items, total);
    }

    // Overview: latest measurement per page/device/type (or one audit) aggregated per Lab/Field, device and metric.
    public Task<IReadOnlyList<PerformanceMetricSummaryRow>> ListMetricSummaryAsync(Guid organizationId, Guid websiteId, Guid? auditId, CancellationToken ct = default) =>
        _db.QueryAsync<PerformanceMetricSummaryRow>(
            """
            WITH latest AS (
                SELECT m.*, DENSE_RANK() OVER (PARTITION BY m.crawl_page_id, m.device_type, m.measurement_type ORDER BY m.measured_at DESC, m.audit_id) AS rnk
                FROM seo_page_performance_metrics m
                WHERE m.organization_id = @organizationId AND m.website_id = @websiteId AND m.audit_id IS NOT NULL AND m.crawl_page_id IS NOT NULL
                  AND (@auditId IS NULL OR m.audit_id = @auditId))
            SELECT measurement_type AS MeasurementType, device_type AS Device, metric_code AS MetricCode, MAX(metric_unit) AS MetricUnit, AVG(metric_value) AS Average, COUNT(*) AS Samples,
                   SUM(CASE WHEN metric_rating = N'Good' THEN 1 ELSE 0 END) AS Good, SUM(CASE WHEN metric_rating = N'Needs Improvement' THEN 1 ELSE 0 END) AS NeedsImprovement,
                   SUM(CASE WHEN metric_rating = N'Poor' THEN 1 ELSE 0 END) AS Poor
            FROM latest
            WHERE @auditId IS NOT NULL OR rnk = 1
            GROUP BY measurement_type, device_type, metric_code
            ORDER BY measurement_type, device_type, metric_code
            """, new { organizationId, websiteId, auditId }, ct, "perf_overview", 30);

    public Task<IReadOnlyList<PerformanceTrendRow>> ListScoreTrendAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default) =>
        _db.QueryAsync<PerformanceTrendRow>(
            """
            SELECT TOP (@take) audit_id AS AuditId, MAX(measured_at) AS MeasuredAt, device_type AS Device, AVG(metric_value) AS AverageScore
            FROM seo_page_performance_metrics
            WHERE organization_id = @organizationId AND website_id = @websiteId AND metric_code = N'SCORE' AND measurement_type = N'Lab' AND audit_id IS NOT NULL
            GROUP BY audit_id, device_type
            ORDER BY MAX(measured_at) DESC, device_type
            """, new { organizationId, websiteId, take }, ct);

    // DG-ON-012 Core Web Vitals cards: latest measurement per page/device/type (or one audit; the date range then does not apply), LCP/INP/CLS only, averaged per Lab/Field, device and provider.
    public Task<IReadOnlyList<PerformanceCwvCardRow>> ListCwvCardsAsync(Guid organizationId, Guid websiteId, PerformanceCwvFilter f, CancellationToken ct = default) =>
        _db.QueryAsync<PerformanceCwvCardRow>(
            """
            WITH latest AS (
                SELECT m.*, DENSE_RANK() OVER (PARTITION BY m.crawl_page_id, m.device_type, m.measurement_type ORDER BY m.measured_at DESC, m.audit_id) AS rnk
                FROM seo_page_performance_metrics m
                WHERE m.organization_id = @organizationId AND m.website_id = @websiteId AND m.audit_id IS NOT NULL AND m.crawl_page_id IS NOT NULL
                  AND (@auditId IS NULL OR m.audit_id = @auditId)
                  AND (@crawlPageId IS NULL OR m.crawl_page_id = @crawlPageId)
                  AND (@device IS NULL OR m.device_type = @device)
                  AND (@measurementType IS NULL OR m.measurement_type = @measurementType)
                  AND (@auditId IS NOT NULL OR ((@dateFrom IS NULL OR m.measured_at >= @dateFrom) AND (@dateTo IS NULL OR m.measured_at <= @dateTo))))
            SELECT metric_code AS MetricCode, measurement_type AS MeasurementType, device_type AS Device, source AS Provider, MAX(metric_unit) AS MetricUnit,
                   AVG(metric_value) AS Average, COUNT(*) AS Samples, MAX(measured_at) AS MeasuredAt
            FROM latest
            WHERE (@auditId IS NOT NULL OR rnk = 1) AND metric_code IN (N'LCP', N'INP', N'CLS') AND metric_value IS NOT NULL
            GROUP BY metric_code, measurement_type, device_type, source
            ORDER BY metric_code, device_type, measurement_type, source
            """, new { organizationId, websiteId, auditId = f.AuditId, crawlPageId = f.PageId, device = f.Device, measurementType = f.MeasurementType, dateFrom = f.From, dateTo = f.To }, ct, "perf_cwv_cards", 30);

    // DG-ON-012 Core Web Vitals trend: one point per audit, metric, device, Lab/Field and provider within the date range (the audit filter is the cards' scope, not the trend's).
    public Task<IReadOnlyList<PerformanceCwvTrendRow>> ListCwvTrendAsync(Guid organizationId, Guid websiteId, PerformanceCwvFilter f, int take, CancellationToken ct = default) =>
        _db.QueryAsync<PerformanceCwvTrendRow>(
            """
            SELECT TOP (@take) metric_code AS MetricCode, measurement_type AS MeasurementType, device_type AS Device, source AS Provider, MAX(metric_unit) AS MetricUnit,
                   audit_id AS AuditId, MAX(measured_at) AS MeasuredAt, AVG(metric_value) AS Average
            FROM seo_page_performance_metrics
            WHERE organization_id = @organizationId AND website_id = @websiteId AND audit_id IS NOT NULL AND crawl_page_id IS NOT NULL
              AND metric_code IN (N'LCP', N'INP', N'CLS') AND metric_value IS NOT NULL
              AND (@crawlPageId IS NULL OR crawl_page_id = @crawlPageId)
              AND (@device IS NULL OR device_type = @device)
              AND (@measurementType IS NULL OR measurement_type = @measurementType)
              AND (@dateFrom IS NULL OR measured_at >= @dateFrom) AND (@dateTo IS NULL OR measured_at <= @dateTo)
            GROUP BY metric_code, measurement_type, device_type, source, audit_id
            ORDER BY MAX(measured_at) DESC, metric_code, device_type, measurement_type, source
            """, new { organizationId, websiteId, crawlPageId = f.PageId, device = f.Device, measurementType = f.MeasurementType, dateFrom = f.From, dateTo = f.To, take }, ct, "perf_cwv_trend", 30);

    public Task<int> CountPagesMeasuredAsync(Guid organizationId, Guid websiteId, Guid? auditId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT COUNT(DISTINCT crawl_page_id) FROM seo_page_performance_metrics
            WHERE organization_id = @organizationId AND website_id = @websiteId AND (@auditId IS NULL OR audit_id = @auditId)
            """, new { organizationId, websiteId, auditId }, ct);

    public Task<DateTimeOffset?> GetLastMeasuredAtAsync(Guid organizationId, Guid websiteId, Guid? crawlPageId, Guid? auditId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<DateTimeOffset?>(
            """
            SELECT MAX(measured_at) FROM seo_page_performance_metrics
            WHERE organization_id = @organizationId AND website_id = @websiteId AND (@crawlPageId IS NULL OR crawl_page_id = @crawlPageId) AND (@auditId IS NULL OR audit_id = @auditId)
            """, new { organizationId, websiteId, crawlPageId, auditId }, ct);

    private const string IssueColumns =
        """
        id AS Id, audit_id AS AuditId, crawl_page_id AS CrawlPageId, page_url AS PageUrl, device AS Device, rule_code AS RuleCode, rule_version AS RuleVersion, title AS Title, kind AS Kind,
        metric_code AS MetricCode, severity AS Severity, evidence_json AS EvidenceJson, source AS Source, savings_ms AS SavingsMs, savings_bytes AS SavingsBytes, detected_at AS DetectedAt
        """;

    public async Task<(IReadOnlyList<PerformanceIssueRow> Items, long Total)> ListIssuesAsync(Guid organizationId, Guid websiteId, Guid? crawlPageId, Guid? auditId, int offset, int take, CancellationToken ct = default)
    {
        // Without an audit filter: the issues of the latest audit that has issues for the page.
        const string where =
            """
            WHERE organization_id = @organizationId AND website_id = @websiteId AND (@crawlPageId IS NULL OR crawl_page_id = @crawlPageId)
              AND audit_id = COALESCE(@auditId, (SELECT TOP (1) audit_id FROM seo_performance_issues
                                                  WHERE organization_id = @organizationId AND website_id = @websiteId AND (@crawlPageId IS NULL OR crawl_page_id = @crawlPageId)
                                                  ORDER BY detected_at DESC, id))
            """;
        var p = new { organizationId, websiteId, crawlPageId, auditId, offset, take };
        var total = await _db.QuerySingleOrDefaultAsync<long>($"SELECT COUNT(*) FROM seo_performance_issues {where}", p, ct);
        var items = await _db.QueryAsync<PerformanceIssueRow>(
            $"""
             SELECT {IssueColumns} FROM seo_performance_issues {where}
             ORDER BY CASE severity WHEN N'Error' THEN 0 WHEN N'Warning' THEN 1 ELSE 2 END, savings_ms DESC, rule_code, device, id
             OFFSET @offset ROWS FETCH NEXT @take ROWS ONLY
             """, p, ct);
        return (items, total);
    }

    public Task<IReadOnlyList<PerformanceIssueRow>> ListAuditIssuesAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid? crawlPageId, CancellationToken ct = default) =>
        _db.QueryAsync<PerformanceIssueRow>(
            $"""
             SELECT {IssueColumns} FROM seo_performance_issues
             WHERE organization_id = @organizationId AND website_id = @websiteId AND audit_id = @auditId AND (@crawlPageId IS NULL OR crawl_page_id = @crawlPageId)
             ORDER BY COALESCE(savings_ms, 0) DESC, COALESCE(savings_bytes, 0) DESC, rule_code, device, id
             """, new { organizationId, websiteId, auditId, crawlPageId }, ct);

    public Task<int> CountIssuesAsync(Guid organizationId, Guid websiteId, Guid? crawlPageId, Guid? auditId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT COUNT(*) FROM seo_performance_issues
            WHERE organization_id = @organizationId AND website_id = @websiteId AND (@crawlPageId IS NULL OR crawl_page_id = @crawlPageId) AND (@auditId IS NULL OR audit_id = @auditId)
            """, new { organizationId, websiteId, crawlPageId, auditId }, ct);

    private const string RecommendationColumns =
        """
        id AS Id, website_id AS WebsiteId, audit_id AS AuditId, crawl_page_id AS CrawlPageId, page_url AS PageUrl, issue_id AS IssueId, metric_code AS MetricCode, category AS Category,
        rule_code AS RuleCode, title AS Title, description AS Description, suggested_action AS SuggestedAction, priority AS Priority, effort AS Effort, est_savings_ms AS EstimatedSavingsMs,
        est_savings_bytes AS EstimatedSavingsBytes, source AS Source, status AS Status, ai_explanation_json AS AiExplanationJson, created_at AS CreatedAt, updated_at AS UpdatedAt
        """;

    public async Task<(IReadOnlyList<PerformanceRecommendationRow> Items, long Total)> ListRecommendationsAsync(Guid organizationId, Guid websiteId, PerformanceRecommendationFilter f, int offset, int take, CancellationToken ct = default)
    {
        const string where =
            """
            WHERE organization_id = @organizationId AND website_id = @websiteId
              AND (@auditId IS NULL OR audit_id = @auditId) AND (@pageId IS NULL OR crawl_page_id = @pageId) AND (@category IS NULL OR category = @category)
              AND (@priority IS NULL OR priority = @priority) AND (@status IS NULL OR status = @status) AND (@metric IS NULL OR metric_code = @metric) AND (@source IS NULL OR source = @source)
              AND (@search IS NULL OR title LIKE N'%' + @search + N'%' ESCAPE N'\' OR page_url LIKE N'%' + @search + N'%' ESCAPE N'\')
            """;
        var p = new { organizationId, websiteId, auditId = f.AuditId, pageId = f.PageId, category = f.Category, priority = f.Priority, status = f.Status, metric = f.Metric, source = f.Source, search = Escape(f.Search), offset, take };
        var total = await _db.QuerySingleOrDefaultAsync<long>($"SELECT COUNT(*) FROM seo_performance_recommendations {where}", p, ct);
        var items = await _db.QueryAsync<PerformanceRecommendationRow>(
            $"""
             SELECT {RecommendationColumns} FROM seo_performance_recommendations {where}
             ORDER BY CASE priority WHEN N'High' THEN 0 WHEN N'Medium' THEN 1 ELSE 2 END, COALESCE(est_savings_ms, 0) DESC, created_at DESC, id
             OFFSET @offset ROWS FETCH NEXT @take ROWS ONLY
             """, p, ct);
        return (items, total);
    }

    public Task<PerformanceRecommendationRow?> GetRecommendationAsync(Guid organizationId, Guid websiteId, Guid recommendationId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<PerformanceRecommendationRow>(
            $"SELECT {RecommendationColumns} FROM seo_performance_recommendations WHERE id = @recommendationId AND organization_id = @organizationId AND website_id = @websiteId",
            new { organizationId, websiteId, recommendationId }, ct);

    public Task<int> CountRecommendationsAsync(Guid organizationId, Guid websiteId, Guid? crawlPageId, Guid? auditId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT COUNT(*) FROM seo_performance_recommendations
            WHERE organization_id = @organizationId AND website_id = @websiteId AND (@crawlPageId IS NULL OR crawl_page_id = @crawlPageId) AND (@auditId IS NULL OR audit_id = @auditId)
            """, new { organizationId, websiteId, crawlPageId, auditId }, ct);

    /// <summary>Escapes LIKE wildcards so user search text is matched literally.</summary>
    private static string? Escape(string? search) =>
        string.IsNullOrWhiteSpace(search) ? null : search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");
}
