using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>DG-ON-013 read side. Every query filters organization_id (manual, no global filter); filters and sort columns are allow-listed, never concatenated from input.</summary>
public sealed class AuditHistoryRepository : IAuditHistoryRepository
{
    private readonly DapperDataAccess _db;
    public AuditHistoryRepository(DapperDataAccess db) => _db = db;

    // New/Resolved/Regressed come from the transitions recorded by the audit itself.
    private const string SnapshotSelect =
        """
        s.id AS Id, s.organization_id AS OrganizationId, s.website_id AS WebsiteId, s.crawl_job_id AS CrawlJobId,
        s.snapshot_name AS SnapshotName, s.snapshot_type AS SnapshotType, s.audit_status AS AuditStatus,
        s.total_pages AS TotalPages, s.pages_crawled AS PagesCrawled, s.total_issues AS TotalIssues,
        s.critical_issues AS CriticalIssues, s.high_issues AS HighIssues, s.medium_issues AS MediumIssues, s.low_issues AS LowIssues,
        s.overall_score AS OverallScore, s.technical_score AS TechnicalScore, s.content_score AS ContentScore,
        s.accessibility_score AS AccessibilityScore, s.performance_score AS PerformanceScore,
        s.summary_json AS SummaryJson, s.metrics_json AS MetricsJson, s.category_summary_json AS CategorySummaryJson,
        s.rule_set_version AS RuleSetVersion, s.audit_started_at AS AuditStartedAt, s.audit_completed_at AS AuditCompletedAt,
        s.snapshot_created_at AS SnapshotCreatedAt, s.created_by AS CreatedBy,
        (SELECT COUNT(*) FROM seo_issue_lifecycle_events e WHERE e.organization_id = s.organization_id AND e.crawl_job_id = s.crawl_job_id AND e.new_classification = N'New') AS NewIssues,
        (SELECT COUNT(*) FROM seo_issue_lifecycle_events e WHERE e.organization_id = s.organization_id AND e.crawl_job_id = s.crawl_job_id AND e.new_classification = N'Resolved') AS ResolvedIssues,
        (SELECT COUNT(*) FROM seo_issue_lifecycle_events e WHERE e.organization_id = s.organization_id AND e.crawl_job_id = s.crawl_job_id AND e.new_classification = N'Regressed') AS RegressedIssues
        """;

    private const string EventColumns =
        """
        e.id AS Id, e.website_id AS WebsiteId, e.fingerprint AS Fingerprint, e.finding_id AS FindingId, e.rule_code AS RuleCode, e.page_url AS PageUrl,
        e.previous_classification AS PreviousClassification, e.new_classification AS NewClassification,
        e.previous_review_status AS PreviousReviewStatus, e.new_review_status AS NewReviewStatus,
        e.first_detected_at AS FirstDetectedAt, e.last_detected_at AS LastDetectedAt, e.resolved_at AS ResolvedAt, e.reappeared_at AS ReappearedAt,
        e.crawl_job_id AS CrawlJobId, e.changed_by AS ChangedBy, e.created_at AS CreatedAt
        """;

    private const string ComparisonColumns =
        """
        c.id AS Id, c.website_id AS WebsiteId, c.from_snapshot_id AS FromSnapshotId, c.to_snapshot_id AS ToSnapshotId,
        c.rule_set_versions_differ AS RuleSetVersionsDiffer, c.new_count AS NewCount, c.resolved_count AS ResolvedCount,
        c.persistent_count AS PersistentCount, c.regressed_count AS RegressedCount, c.score_delta AS ScoreDelta, c.created_at AS CreatedAt
        """;

    private static (int Page, int Size, int Offset) Paging(int page, int pageSize)
    {
        var p = Math.Max(1, page);
        var size = Math.Clamp(pageSize, 1, 100);
        return (p, size, (p - 1) * size);
    }

    private static string? Norm(string? v) => string.IsNullOrWhiteSpace(v) || v.Equals("All", StringComparison.OrdinalIgnoreCase) ? null : v.Trim();

    private static string? Like(string? v)
    {
        if (string.IsNullOrWhiteSpace(v)) return null;
        var escaped = v.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");
        return $"%{escaped}%";
    }

    // ---------------- snapshots ----------------

    public async Task<RowPage<SnapshotRow>> ListSnapshotsAsync(Guid organizationId, Guid websiteId, AuditHistoryFilter f, CancellationToken ct = default)
    {
        var (_, size, offset) = Paging(f.Page, f.PageSize);
        var sortColumn = f.SortBy switch
        {
            "completed" => "s.audit_completed_at",
            "status" => "s.audit_status",
            "type" => "s.snapshot_type",
            "totalIssues" => "s.total_issues",
            "pages" => "s.pages_crawled",
            "score" => "s.overall_score",
            _ => "s.snapshot_created_at"
        };
        var direction = string.Equals(f.SortDirection, "asc", StringComparison.OrdinalIgnoreCase) ? "ASC" : "DESC";

        const string where =
            """
            s.organization_id = @organizationId AND s.website_id = @websiteId
              AND NOT EXISTS (SELECT 1 FROM seo_audit_snapshot_archives ar WHERE ar.snapshot_id = s.id)
              AND (@status IS NULL OR s.audit_status = @status) AND (@type IS NULL OR s.snapshot_type = @type)
              AND (@from IS NULL OR s.snapshot_created_at >= @from) AND (@to IS NULL OR s.snapshot_created_at < @to)
              AND (@search IS NULL OR s.snapshot_name LIKE @search ESCAPE '\'
                   OR CONVERT(NVARCHAR(36), s.crawl_job_id) LIKE @search ESCAPE '\' OR CONVERT(NVARCHAR(36), s.id) LIKE @search ESCAPE '\')
            """;
        var args = new
        {
            organizationId, websiteId, status = Norm(f.Status), type = Norm(f.Type), from = f.From, to = f.To, search = Like(f.Search), offset, size
        };

        var items = await _db.QueryAsync<SnapshotRow>(
            $"""
             SELECT {SnapshotSelect} FROM seo_audit_snapshots s WHERE {where}
             ORDER BY {sortColumn} {direction}, s.id
             OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY
             """, args, ct);
        var total = await _db.QuerySingleOrDefaultAsync<long>($"SELECT COUNT(*) FROM seo_audit_snapshots s WHERE {where}", args, ct);
        return new RowPage<SnapshotRow>(items, total);
    }

    public async Task<SnapshotRow?> GetSnapshotAsync(Guid organizationId, Guid snapshotId, CancellationToken ct = default) =>
        (await _db.QueryAsync<SnapshotRow>(
            $"SELECT {SnapshotSelect} FROM seo_audit_snapshots s WHERE s.id = @snapshotId AND s.organization_id = @organizationId",
            new { organizationId, snapshotId }, ct)).FirstOrDefault();

    public async Task<SnapshotRow?> GetLatestSnapshotAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        (await _db.QueryAsync<SnapshotRow>(
            $"""
             SELECT TOP (1) {SnapshotSelect} FROM seo_audit_snapshots s
             WHERE s.organization_id = @organizationId AND s.website_id = @websiteId
               AND NOT EXISTS (SELECT 1 FROM seo_audit_snapshot_archives ar WHERE ar.snapshot_id = s.id)
             ORDER BY s.snapshot_created_at DESC
             """, new { organizationId, websiteId }, ct)).FirstOrDefault();

    // ---------------- snapshot content ----------------

    private const string IssueColumns =
        "i.finding_id AS FindingId, i.fingerprint AS Fingerprint, i.rule_code AS RuleCode, i.rule_version AS RuleVersion, " +
        "i.category AS Category, i.severity AS Severity, i.page_url AS PageUrl, i.description AS Description";

    public async Task<RowPage<SnapshotIssueRow>> ListSnapshotIssuesAsync(Guid organizationId, Guid snapshotId, SnapshotIssueFilter f, CancellationToken ct = default)
    {
        var (_, size, offset) = Paging(f.Page, f.PageSize);
        // Severity labels map onto the persisted 0..2 scale (see AuditHistoryRules.SeverityLabel); Critical matches nothing yet.
        (int? Min, int? Max) range = Norm(f.Severity) switch
        {
            "Critical" => (int.MaxValue, int.MaxValue),
            "High" => (2, int.MaxValue),
            "Medium" => (1, 1),
            "Low" => (int.MinValue, 0),
            _ => (null, null)
        };
        const string where =
            """
            i.organization_id = @organizationId AND i.snapshot_id = @snapshotId
              AND (@min IS NULL OR i.severity BETWEEN @min AND @max) AND (@category IS NULL OR i.category = @category)
              AND (@search IS NULL OR i.rule_code LIKE @search ESCAPE '\' OR i.page_url LIKE @search ESCAPE '\')
            """;
        var args = new { organizationId, snapshotId, min = range.Min, max = range.Max, category = Norm(f.Category), search = Like(f.Search), offset, size };

        var items = await _db.QueryAsync<SnapshotIssueRow>(
            $"""
             SELECT {IssueColumns} FROM seo_audit_snapshot_issues i WHERE {where}
             ORDER BY i.severity DESC, i.rule_code, i.page_url, i.id
             OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY
             """, args, ct);
        var total = await _db.QuerySingleOrDefaultAsync<long>($"SELECT COUNT(*) FROM seo_audit_snapshot_issues i WHERE {where}", args, ct);
        return new RowPage<SnapshotIssueRow>(items, total);
    }

    public Task<IReadOnlyList<SnapshotIssueRow>> GetAllSnapshotIssuesAsync(Guid organizationId, Guid snapshotId, CancellationToken ct = default) =>
        _db.QueryAsync<SnapshotIssueRow>(
            $"SELECT {IssueColumns} FROM seo_audit_snapshot_issues i WHERE i.organization_id = @organizationId AND i.snapshot_id = @snapshotId",
            new { organizationId, snapshotId }, ct);

    private const string PageColumns =
        "p.url AS Url, p.status AS Status, p.status_code AS StatusCode, p.title AS Title, p.content_hash AS ContentHash, p.depth AS Depth, " +
        "p.fetched_at AS FetchedAt, p.final_url AS FinalUrl, p.skipped_reason AS SkippedReason";

    public async Task<RowPage<SnapshotPageRow>> ListSnapshotPagesAsync(Guid organizationId, Guid snapshotId, int page, int pageSize, string? search, CancellationToken ct = default)
    {
        var (_, size, offset) = Paging(page, pageSize);
        const string source =
            """
            FROM crawl_pages p
            JOIN seo_audit_snapshots s ON s.crawl_job_id = p.crawl_job_id
            WHERE s.id = @snapshotId AND s.organization_id = @organizationId
              AND (@search IS NULL OR p.url LIKE @search ESCAPE '\')
            """;
        var args = new { organizationId, snapshotId, search = Like(search), offset, size };
        var items = await _db.QueryAsync<SnapshotPageRow>(
            $"SELECT {PageColumns} {source} ORDER BY p.url, p.id OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY", args, ct);
        var total = await _db.QuerySingleOrDefaultAsync<long>($"SELECT COUNT(*) {source}", args, ct);
        return new RowPage<SnapshotPageRow>(items, total);
    }

    public Task<IReadOnlyList<SnapshotPageRow>> GetAllSnapshotPagesAsync(Guid organizationId, Guid snapshotId, CancellationToken ct = default) =>
        _db.QueryAsync<SnapshotPageRow>(
            $"""
             SELECT TOP (20000) {PageColumns}
             FROM crawl_pages p
             JOIN seo_audit_snapshots s ON s.crawl_job_id = p.crawl_job_id
             WHERE s.id = @snapshotId AND s.organization_id = @organizationId
             ORDER BY p.url, p.id
             """, new { organizationId, snapshotId }, ct);

    public async Task<RowPage<SnapshotRecommendationRow>> ListSnapshotRecommendationsAsync(Guid organizationId, Guid snapshotId, int page, int pageSize, CancellationToken ct = default)
    {
        var (_, size, offset) = Paging(page, pageSize);
        // Recommendations are keyed by fingerprint, so the snapshot's own issue copy decides which ones belong to the audit.
        const string source =
            """
            FROM fix_recommendations fr
            JOIN seo_audit_snapshots s ON s.id = @snapshotId AND s.organization_id = @organizationId
            WHERE fr.organization_id = @organizationId AND fr.website_id = s.website_id
              AND EXISTS (SELECT 1 FROM seo_audit_snapshot_issues i WHERE i.snapshot_id = s.id AND i.fingerprint = fr.fingerprint)
            """;
        var args = new { organizationId, snapshotId, offset, size };
        var items = await _db.QueryAsync<SnapshotRecommendationRow>(
            $"""
             SELECT fr.id AS Id, fr.rule_code AS RuleCode, fr.fix_type AS FixType, fr.confidence_band AS ConfidenceBand,
                    fr.status AS Status, fr.generated_at AS GeneratedAt
             {source} ORDER BY fr.generated_at DESC, fr.id OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY
             """, args, ct);
        var total = await _db.QuerySingleOrDefaultAsync<long>($"SELECT COUNT(*) {source}", args, ct);
        return new RowPage<SnapshotRecommendationRow>(items, total);
    }

    public Task<IReadOnlyList<LifecycleEventRow>> ListEventsForJobAsync(Guid organizationId, Guid crawlJobId, int limit, CancellationToken ct = default) =>
        _db.QueryAsync<LifecycleEventRow>(
            $"""
             SELECT TOP (@limit) {EventColumns} FROM seo_issue_lifecycle_events e
             WHERE e.organization_id = @organizationId AND e.crawl_job_id = @crawlJobId
             ORDER BY e.created_at DESC, e.id
             """, new { organizationId, crawlJobId, limit }, ct);

    // ---------------- comparison ----------------

    public async Task<IReadOnlyList<string>> GetPreviouslySeenFingerprintsAsync(Guid organizationId, Guid websiteId, Guid fromSnapshotId,
        Guid toSnapshotId, DateTimeOffset fromCreatedAt, CancellationToken ct = default) =>
        (await _db.QueryAsync<string>(
            """
            SELECT b.fingerprint
            FROM seo_audit_snapshot_issues b
            WHERE b.organization_id = @organizationId AND b.snapshot_id = @toSnapshotId
              AND NOT EXISTS (SELECT 1 FROM seo_audit_snapshot_issues a WHERE a.snapshot_id = @fromSnapshotId AND a.fingerprint = b.fingerprint)
              AND EXISTS (SELECT 1 FROM seo_audit_snapshot_issues e
                          JOIN seo_audit_snapshots es ON es.id = e.snapshot_id
                          WHERE es.organization_id = @organizationId AND es.website_id = @websiteId
                            AND es.snapshot_created_at < @fromCreatedAt AND e.fingerprint = b.fingerprint)
            """,
            new { organizationId, websiteId, fromSnapshotId, toSnapshotId, fromCreatedAt }, ct)).ToList();

    public async Task<ComparisonRow?> GetComparisonByPairAsync(Guid organizationId, Guid fromSnapshotId, Guid toSnapshotId, CancellationToken ct = default) =>
        (await _db.QueryAsync<ComparisonRow>(
            $"""
             SELECT {ComparisonColumns}, c.result_json AS ResultJson FROM seo_audit_snapshot_comparisons c
             WHERE c.organization_id = @organizationId AND c.from_snapshot_id = @fromSnapshotId AND c.to_snapshot_id = @toSnapshotId
             """, new { organizationId, fromSnapshotId, toSnapshotId }, ct)).FirstOrDefault();

    public async Task<ComparisonRow> SaveComparisonAsync(Guid organizationId, Guid? userId, AuditComparisonResult r, decimal? scoreDelta, string resultJson, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<ComparisonRow>(
            $"""
             IF NOT EXISTS (SELECT 1 FROM seo_audit_snapshot_comparisons
                            WHERE organization_id = @organizationId AND from_snapshot_id = @fromSnapshotId AND to_snapshot_id = @toSnapshotId)
                 INSERT INTO seo_audit_snapshot_comparisons
                     (organization_id, website_id, from_snapshot_id, to_snapshot_id, rule_set_versions_differ, new_count, resolved_count,
                      persistent_count, regressed_count, score_delta, result_json, created_by)
                 VALUES
                     (@organizationId, @websiteId, @fromSnapshotId, @toSnapshotId, @differ, @newCount, @resolvedCount,
                      @persistentCount, @regressedCount, @scoreDelta, @resultJson, @userId);

             SELECT {ComparisonColumns}, c.result_json AS ResultJson FROM seo_audit_snapshot_comparisons c
             WHERE c.organization_id = @organizationId AND c.from_snapshot_id = @fromSnapshotId AND c.to_snapshot_id = @toSnapshotId;
             """,
            new
            {
                organizationId, websiteId = r.WebsiteId, fromSnapshotId = r.FromSnapshotId, toSnapshotId = r.ToSnapshotId,
                differ = r.RuleSetVersionsDiffer, newCount = r.Totals.New, resolvedCount = r.Totals.Resolved,
                persistentCount = r.Totals.Persistent, regressedCount = r.Totals.Regressed, scoreDelta, resultJson, userId
            }, ct);
        return rows.First();
    }

    public async Task<RowPage<ComparisonRow>> ListComparisonsAsync(Guid organizationId, Guid websiteId, int page, int pageSize, CancellationToken ct = default)
    {
        var (_, size, offset) = Paging(page, pageSize);
        var args = new { organizationId, websiteId, offset, size };
        var items = await _db.QueryAsync<ComparisonRow>(
            $"""
             SELECT {ComparisonColumns} FROM seo_audit_snapshot_comparisons c
             WHERE c.organization_id = @organizationId AND c.website_id = @websiteId
             ORDER BY c.created_at DESC, c.id OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY
             """, args, ct);
        var total = await _db.QuerySingleOrDefaultAsync<long>(
            "SELECT COUNT(*) FROM seo_audit_snapshot_comparisons WHERE organization_id = @organizationId AND website_id = @websiteId", args, ct);
        return new RowPage<ComparisonRow>(items, total);
    }

    public async Task<ComparisonRow?> GetComparisonAsync(Guid organizationId, Guid comparisonId, CancellationToken ct = default) =>
        (await _db.QueryAsync<ComparisonRow>(
            $"SELECT {ComparisonColumns}, c.result_json AS ResultJson FROM seo_audit_snapshot_comparisons c WHERE c.id = @comparisonId AND c.organization_id = @organizationId",
            new { organizationId, comparisonId }, ct)).FirstOrDefault();

    // ---------------- lifecycle ----------------

    public async Task<RowPage<LifecycleStateRow>> ListLifecycleAsync(Guid organizationId, Guid websiteId, LifecycleFilter f, CancellationToken ct = default)
    {
        var (_, size, offset) = Paging(f.Page, f.PageSize);
        // Design gap 6: severity and category come from the issue's current finding (same organization); labels map onto the persisted
        // 0..2 scale exactly as the snapshot issue filter does. The date range applies to last_detected_at, [from, to).
        (int? Min, int? Max) range = Norm(f.Severity) switch
        {
            "Critical" => (int.MaxValue, int.MaxValue),
            "High" => (2, int.MaxValue),
            "Medium" => (1, 1),
            "Low" => (int.MinValue, 0),
            _ => (null, null)
        };
        int? category = Norm(f.Category) is { } c && Enum.TryParse<SeoCategory>(c, true, out var parsed) ? (int)parsed : null;
        const string from =
            """
            FROM seo_issue_lifecycle_state s
            LEFT JOIN seo_findings fd ON fd.id = s.finding_id AND fd.organization_id = s.organization_id
            """;
        const string where =
            """
            s.organization_id = @organizationId AND s.website_id = @websiteId
              AND (@classification IS NULL OR s.classification = @classification) AND (@review IS NULL OR s.review_status = @review OR (@review = N'Open' AND s.review_status = N'None'))
              AND (@search IS NULL OR s.rule_code LIKE @search ESCAPE '\' OR s.page_url LIKE @search ESCAPE '\')
              AND (@min IS NULL OR fd.severity BETWEEN @min AND @max) AND (@category IS NULL OR fd.category = @category)
              AND (@from IS NULL OR s.last_detected_at >= @from) AND (@to IS NULL OR s.last_detected_at < @to)
            """;
        var args = new
        {
            organizationId, websiteId, classification = Norm(f.Classification), review = Norm(f.ReviewStatus), search = Like(f.Search),
            min = range.Min, max = range.Max, category, from = f.From, to = f.To, offset, size
        };
        var items = await _db.QueryAsync<LifecycleStateRow>(
            $"""
             SELECT {AuditSnapshotRepository.StateColumns}, fd.severity AS Severity, fd.category AS Category {from} WHERE {where}
             ORDER BY {LifecycleOrder(f.SortBy, f.SortDirection)}, s.fingerprint OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY
             """, args, ct);
        var total = await _db.QuerySingleOrDefaultAsync<long>($"SELECT COUNT(*) {from} WHERE {where}", args, ct);
        return new RowPage<LifecycleStateRow>(items, total);
    }

    /// <summary>Design gap 6: whitelisted ORDER BY for the lifecycle list (never built from user text). Default: last detected, newest first.</summary>
    private static string LifecycleOrder(string? sortBy, string? direction)
    {
        var dir = string.Equals(direction, "asc", StringComparison.OrdinalIgnoreCase) ? "ASC" : "DESC";
        var column = sortBy?.Trim().ToLowerInvariant() switch
        {
            "firstdetected" => "s.first_detected_at",
            "rulecode" => "s.rule_code",
            "classification" => "s.classification",
            "severity" => "fd.severity",
            _ => "s.last_detected_at"
        };
        return $"{column} {dir}";
    }

    public async Task<LifecycleStateRow?> GetStateByFindingAsync(Guid organizationId, Guid findingId, CancellationToken ct = default) =>
        (await _db.QueryAsync<LifecycleStateRow>(
            $"SELECT TOP (1) {AuditSnapshotRepository.StateColumns} FROM seo_issue_lifecycle_state s WHERE s.organization_id = @organizationId AND s.finding_id = @findingId",
            new { organizationId, findingId }, ct)).FirstOrDefault();

    public Task<IReadOnlyList<LifecycleEventRow>> ListEventsForIssueAsync(Guid organizationId, Guid websiteId, string fingerprint, CancellationToken ct = default) =>
        _db.QueryAsync<LifecycleEventRow>(
            $"""
             SELECT {EventColumns} FROM seo_issue_lifecycle_events e
             WHERE e.organization_id = @organizationId AND e.website_id = @websiteId AND e.fingerprint = @fingerprint
             ORDER BY e.created_at DESC, e.id
             """, new { organizationId, websiteId, fingerprint }, ct);

    // ---------------- overview ----------------

    public async Task<AuditRunStatsRow> GetAuditRunStatsAsync(Guid organizationId, Guid websiteId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<AuditRunStatsRow>(
            """
            SELECT COUNT(*) AS Total,
                   ISNULL(SUM(CASE WHEN status = 2 THEN 1 ELSE 0 END), 0) AS Completed,
                   ISNULL(SUM(CASE WHEN status = 3 THEN 1 ELSE 0 END), 0) AS Failed,
                   ISNULL(SUM(CASE WHEN status = 4 THEN 1 ELSE 0 END), 0) AS Cancelled
            FROM crawl_jobs
            WHERE organization_id = @organizationId AND website_id = @websiteId AND requested_at >= @from AND requested_at < @to
            """, new { organizationId, websiteId, from, to }, ct) ?? new AuditRunStatsRow();

    public async Task<LifecycleCountsRow> GetLifecycleCountsAsync(Guid organizationId, Guid websiteId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<LifecycleCountsRow>(
            """
            SELECT ISNULL(SUM(CASE WHEN new_classification = N'New' THEN 1 ELSE 0 END), 0) AS NewIssues,
                   ISNULL(SUM(CASE WHEN new_classification = N'Resolved' THEN 1 ELSE 0 END), 0) AS ResolvedIssues,
                   ISNULL(SUM(CASE WHEN new_classification = N'Regressed' THEN 1 ELSE 0 END), 0) AS RegressedIssues
            FROM seo_issue_lifecycle_events
            WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id IS NOT NULL
              AND created_at >= @from AND created_at < @to
            """, new { organizationId, websiteId, from, to }, ct) ?? new LifecycleCountsRow();

    public Task<IReadOnlyList<TrendRow>> GetTrendAsync(Guid organizationId, Guid websiteId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) =>
        _db.QueryAsync<TrendRow>(
            """
            SELECT TOP (500) s.id AS SnapshotId, s.snapshot_created_at AS SnapshotCreatedAt, s.total_issues AS TotalIssues, s.overall_score AS OverallScore,
                   (SELECT COUNT(*) FROM seo_issue_lifecycle_events e WHERE e.organization_id = s.organization_id AND e.crawl_job_id = s.crawl_job_id AND e.new_classification = N'New') AS NewIssues,
                   (SELECT COUNT(*) FROM seo_issue_lifecycle_events e WHERE e.organization_id = s.organization_id AND e.crawl_job_id = s.crawl_job_id AND e.new_classification = N'Resolved') AS ResolvedIssues,
                   (SELECT COUNT(*) FROM seo_issue_lifecycle_events e WHERE e.organization_id = s.organization_id AND e.crawl_job_id = s.crawl_job_id AND e.new_classification = N'Regressed') AS RegressedIssues
            FROM seo_audit_snapshots s
            WHERE s.organization_id = @organizationId AND s.website_id = @websiteId AND s.snapshot_created_at >= @from AND s.snapshot_created_at < @to
              AND NOT EXISTS (SELECT 1 FROM seo_audit_snapshot_archives ar WHERE ar.snapshot_id = s.id)
            ORDER BY s.snapshot_created_at, s.id
            """, new { organizationId, websiteId, from, to }, ct);

    public Task<IReadOnlyList<DistributionRow>> GetLifecycleDistributionAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QueryAsync<DistributionRow>(
            """
            SELECT classification AS [Key], COUNT(*) AS [Count]
            FROM seo_issue_lifecycle_state
            WHERE organization_id = @organizationId AND website_id = @websiteId
            GROUP BY classification
            ORDER BY classification
            """, new { organizationId, websiteId }, ct);
}
