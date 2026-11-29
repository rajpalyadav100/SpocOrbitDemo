using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Reports;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>DG-ON-013 write side. Snapshots are insert-only (also enforced by DB triggers); every statement filters organization_id.</summary>
public sealed class AuditSnapshotRepository : IAuditSnapshotRepository
{
    private readonly DapperDataAccess _db;
    public AuditSnapshotRepository(DapperDataAccess db) => _db = db;

    internal const string StateColumns =
        """
        s.website_id AS WebsiteId, s.fingerprint AS Fingerprint, s.finding_id AS FindingId, s.rule_code AS RuleCode, s.page_url AS PageUrl,
        s.classification AS Classification, s.review_status AS ReviewStatus, s.first_detected_at AS FirstDetectedAt,
        s.last_detected_at AS LastDetectedAt, s.resolved_at AS ResolvedAt, s.reappeared_at AS ReappearedAt, s.last_crawl_job_id AS LastCrawlJobId
        """;

    /// <summary>
    /// seo_findings.category is persisted as <see cref="SeoCategory"/> (int), while snapshot issues, the category summary and
    /// <see cref="OnPageScoring"/> work with the category name. Maps the int column to its enum name in SQL.
    /// </summary>
    private static readonly string CategoryNameSql =
        "CASE category " +
        string.Concat(Enum.GetValues<SeoCategory>().Select(c => $"WHEN {(int)c} THEN N'{c}' ")) +
        "ELSE CAST(category AS NVARCHAR(100)) END";

    /// <summary>The persisted int value of <see cref="OnPageScoring.CriticalCategory"/>.</summary>
    private static readonly int CriticalCategoryValue = (int)Enum.Parse<SeoCategory>(OnPageScoring.CriticalCategory, ignoreCase: true);

    // GAP-05: superseded (duplicate) rule codes never enter a snapshot, so totals and OnPageScoring count each check once.
    public Task<Guid?> CreateSnapshotAsync(NewSnapshot s, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<Guid?>(
            $"""
            SET XACT_ABORT ON;
            BEGIN TRY
                BEGIN TRAN;

                -- One snapshot per crawl job: a repeat is a no-op.
                IF EXISTS (SELECT 1 FROM dbo.seo_audit_snapshots WITH (UPDLOCK, HOLDLOCK) WHERE crawl_job_id = @crawlJobId)
                BEGIN
                    COMMIT;
                    SELECT CAST(NULL AS UNIQUEIDENTIFIER);
                    RETURN;
                END

                DECLARE @id UNIQUEIDENTIFIER = NEWID();
                DECLARE @total INT, @high INT, @medium INT, @low INT, @criticalHigh INT, @categories NVARCHAR(MAX), @summary NVARCHAR(MAX);

                -- Findings touched by this crawl carry crawl_job_id = this job (see RegressionEngineService).
                SELECT @total = COUNT(*),
                       @high = ISNULL(SUM(CASE WHEN severity >= 2 THEN 1 ELSE 0 END), 0),
                       @criticalHigh = ISNULL(SUM(CASE WHEN severity >= 2 AND category = {CriticalCategoryValue} THEN 1 ELSE 0 END), 0),
                       @medium = ISNULL(SUM(CASE WHEN severity = 1 THEN 1 ELSE 0 END), 0),
                       @low = ISNULL(SUM(CASE WHEN severity <= 0 THEN 1 ELSE 0 END), 0)
                FROM dbo.seo_findings
                WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId AND {SeoRuleOwnershipSql.NotSuperseded("rule_code")};

                SET @categories = (SELECT c.category, COUNT(*) AS [count]
                                   FROM dbo.seo_findings
                                   CROSS APPLY (SELECT ISNULL({CategoryNameSql}, N'Uncategorized') AS category) c
                                   WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId AND {SeoRuleOwnershipSql.NotSuperseded("rule_code")}
                                   GROUP BY c.category
                                   ORDER BY c.category
                                   FOR JSON PATH);
                SET @summary = (SELECT @total AS totalIssues, 0 AS critical, @high AS high, @medium AS medium, @low AS low
                                FOR JSON PATH, WITHOUT_ARRAY_WRAPPER);

                -- Dashboard SEO health fix: store the overall score so the dashboard and audit history can show it. Same formula as
                -- OnPageScoring.OverallScore (weighted-severity-density-v1, High in the Indexability category weighs as Critical); keep both in sync.
                DECLARE @rawScore DECIMAL(19,4) = 100.0 - 10.0 * (10.0 * @criticalHigh + 5.0 * (@high - @criticalHigh) + 2.0 * @medium + 0.5 * @low)
                                                  / IIF(@pagesCrawled > 1, @pagesCrawled, 1);
                DECLARE @overallScore DECIMAL(5,2) = ROUND(IIF(@rawScore < 0, 0, IIF(@rawScore > 100, 100, @rawScore)), 0);

                INSERT INTO dbo.seo_audit_snapshots
                    (id, organization_id, website_id, crawl_job_id, snapshot_name, snapshot_type, audit_status, total_pages, pages_crawled,
                     total_issues, critical_issues, high_issues, medium_issues, low_issues, overall_score, summary_json, metrics_json, category_summary_json,
                     rule_set_version, audit_started_at, audit_completed_at, snapshot_created_at)
                VALUES
                    (@id, @organizationId, @websiteId, @crawlJobId, @name, @snapshotType, N'Completed', @totalPages, @pagesCrawled,
                     @total, 0, @high, @medium, @low, @overallScore, @summary, @metricsJson, @categories,
                     @ruleSetVersion, @startedAt, @completedAt, @createdAt);

                INSERT INTO dbo.seo_audit_snapshot_issues
                    (snapshot_id, organization_id, website_id, finding_id, fingerprint, rule_code, rule_version, category, severity, page_url, description)
                SELECT @id, organization_id, website_id, id, fingerprint, LEFT(rule_code, 200), LEFT(rule_version, 40), LEFT({CategoryNameSql}, 100),
                       severity, LEFT(url, 2048), LEFT(description, 1000)
                FROM dbo.seo_findings
                WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId AND {SeoRuleOwnershipSql.NotSuperseded("rule_code")};

                COMMIT;
                SELECT @id;
            END TRY
            BEGIN CATCH
                IF @@TRANCOUNT > 0 ROLLBACK;
                THROW;
            END CATCH
            """,
            new
            {
                s.OrganizationId, s.WebsiteId, s.CrawlJobId, name = s.Name, snapshotType = s.SnapshotType, ruleSetVersion = s.RuleSetVersion,
                totalPages = s.TotalPages, pagesCrawled = s.PagesCrawled, startedAt = s.StartedAt, completedAt = s.CompletedAt,
                createdAt = s.CreatedAt, metricsJson = s.MetricsJson
            }, ct);

    public async Task<IReadOnlyList<LifecyclePresentIssue>> GetPresentIssuesAsync(Guid organizationId, Guid snapshotId, CancellationToken ct = default)
    {
        // GAP-18: the finding's persisted status seeds a new issue's unified status (ignored in a tab before the first snapshot = Ignored).
        var rows = await _db.QueryAsync<PresentIssueRow>(
            """
            SELECT i.finding_id AS FindingId, i.fingerprint AS Fingerprint, i.rule_code AS RuleCode, i.page_url AS PageUrl, ISNULL(f.status, 0) AS FindingStatus
            FROM seo_audit_snapshot_issues i
            LEFT JOIN seo_findings f ON f.id = i.finding_id AND f.organization_id = i.organization_id
            WHERE i.organization_id = @organizationId AND i.snapshot_id = @snapshotId
            """,
            new { organizationId, snapshotId }, ct);
        return rows.Select(r => new LifecyclePresentIssue(r.Fingerprint, r.FindingId, r.RuleCode, r.PageUrl, r.FindingStatus)).ToList();
    }

    /// <summary>GAP-18: a snapshot issue with its finding's persisted status.</summary>
    private sealed class PresentIssueRow
    {
        public Guid FindingId { get; set; }
        public string Fingerprint { get; set; } = "";
        public string RuleCode { get; set; } = "";
        public string? PageUrl { get; set; }
        public int FindingStatus { get; set; }
    }

    public Task<IReadOnlyList<LifecycleStateRow>> GetStatesForSnapshotAsync(Guid organizationId, Guid websiteId, Guid snapshotId, CancellationToken ct = default) =>
        _db.QueryAsync<LifecycleStateRow>(
            $"""
             SELECT {StateColumns}
             FROM seo_issue_lifecycle_state s
             WHERE s.organization_id = @organizationId AND s.website_id = @websiteId
               AND EXISTS (SELECT 1 FROM seo_audit_snapshot_issues i
                           WHERE i.snapshot_id = @snapshotId AND i.organization_id = @organizationId AND i.fingerprint = s.fingerprint)
             """,
            new { organizationId, websiteId, snapshotId }, ct);

    public Task<IReadOnlyList<LifecycleStateRow>> GetResolvableAbsentStatesAsync(Guid organizationId, Guid websiteId, Guid snapshotId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QueryAsync<LifecycleStateRow>(
            $"""
             SELECT {StateColumns}
             FROM seo_issue_lifecycle_state s
             WHERE s.organization_id = @organizationId AND s.website_id = @websiteId AND s.classification <> N'Resolved'
               AND NOT EXISTS (SELECT 1 FROM seo_audit_snapshot_issues i
                               WHERE i.snapshot_id = @snapshotId AND i.organization_id = @organizationId AND i.fingerprint = s.fingerprint)
               -- Absence only means "fixed" when the page was not skipped or failed in this crawl (status 1 = Fetched).
               AND NOT EXISTS (SELECT 1 FROM crawl_pages p WHERE p.crawl_job_id = @crawlJobId AND p.url = s.page_url AND p.status <> 1)
             """,
            new { organizationId, websiteId, snapshotId, crawlJobId }, ct);

    public async Task SaveTransitionsAsync(Guid organizationId, IReadOnlyList<LifecycleTransition> transitions, DateTimeOffset now, CancellationToken ct = default)
    {
        foreach (var t in transitions)
        {
            var s = t.State;
            await _db.ExecuteAsync(
                """
                SET XACT_ABORT ON;
                BEGIN TRY
                    BEGIN TRAN;

                    MERGE dbo.seo_issue_lifecycle_state WITH (HOLDLOCK) AS t
                    USING (SELECT @websiteId AS website_id, @fingerprint AS fingerprint) AS src
                        ON t.website_id = src.website_id AND t.fingerprint = src.fingerprint
                    WHEN MATCHED AND t.organization_id = @organizationId THEN
                        UPDATE SET finding_id = @findingId, rule_code = @ruleCode, page_url = @pageUrl, classification = @classification,
                                   review_status = @reviewStatus, last_detected_at = @lastDetectedAt, resolved_at = @resolvedAt,
                                   reappeared_at = @reappearedAt, last_crawl_job_id = @lastCrawlJobId, updated_at = @now
                    WHEN NOT MATCHED THEN
                        INSERT (organization_id, website_id, fingerprint, finding_id, rule_code, page_url, classification, review_status,
                                first_detected_at, last_detected_at, resolved_at, reappeared_at, last_crawl_job_id, updated_at)
                        VALUES (@organizationId, @websiteId, @fingerprint, @findingId, @ruleCode, @pageUrl, @classification, @reviewStatus,
                                @firstDetectedAt, @lastDetectedAt, @resolvedAt, @reappearedAt, @lastCrawlJobId, @now);

                    INSERT INTO dbo.seo_issue_lifecycle_events
                        (organization_id, website_id, fingerprint, finding_id, rule_code, page_url, previous_classification, new_classification,
                         previous_review_status, new_review_status, first_detected_at, last_detected_at, resolved_at, reappeared_at,
                         crawl_job_id, changed_by, created_at)
                    SELECT @organizationId, @websiteId, @fingerprint, @findingId, @ruleCode, @pageUrl, @previousClassification, @classification,
                           @previousReviewStatus, @reviewStatus, @firstDetectedAt, @lastDetectedAt, @resolvedAt, @reappearedAt,
                           @crawlJobId, @changedBy, @now
                    WHERE @crawlJobId IS NULL
                       OR NOT EXISTS (SELECT 1 FROM dbo.seo_issue_lifecycle_events e
                                      WHERE e.website_id = @websiteId AND e.fingerprint = @fingerprint
                                        AND e.crawl_job_id = @crawlJobId AND e.new_classification = @classification);

                    COMMIT;
                END TRY
                BEGIN CATCH
                    IF @@TRANCOUNT > 0 ROLLBACK;
                    THROW;
                END CATCH
                """,
                new
                {
                    organizationId, websiteId = s.WebsiteId, fingerprint = s.Fingerprint, findingId = s.FindingId, ruleCode = s.RuleCode,
                    pageUrl = s.PageUrl, classification = s.Classification, reviewStatus = s.ReviewStatus, firstDetectedAt = s.FirstDetectedAt,
                    lastDetectedAt = s.LastDetectedAt, resolvedAt = s.ResolvedAt, reappearedAt = s.ReappearedAt, lastCrawlJobId = s.LastCrawlJobId,
                    previousClassification = t.PreviousClassification, previousReviewStatus = t.PreviousReviewStatus,
                    crawlJobId = t.CrawlJobId, changedBy = t.ChangedBy, now
                }, ct);
        }
    }

    public Task TouchPresentAsync(Guid organizationId, Guid websiteId, Guid snapshotId, Guid crawlJobId, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE s
            SET last_detected_at = @now, last_crawl_job_id = @crawlJobId, updated_at = @now
            FROM seo_issue_lifecycle_state s
            JOIN seo_audit_snapshot_issues i ON i.snapshot_id = @snapshotId AND i.fingerprint = s.fingerprint
            WHERE s.organization_id = @organizationId AND s.website_id = @websiteId AND s.classification <> N'Resolved'
            """,
            new { organizationId, websiteId, snapshotId, crawlJobId, now }, ct);
}
