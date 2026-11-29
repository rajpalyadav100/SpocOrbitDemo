using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.AuditNotifications;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>DG-ON-013 F2: audit notification preferences and delivery history/retry over notification_preferences and report_deliveries. Every statement filters organization_id.</summary>
public sealed class AuditNotificationRepository : IAuditNotificationRepository
{
    private readonly DapperDataAccess _db;
    public AuditNotificationRepository(DapperDataAccess db) => _db = db;

    private const string PreferenceColumns =
        """
        email_enabled AS EmailEnabled, in_app_enabled AS InAppEnabled, audit_completed AS AuditCompleted, audit_partial AS AuditPartial,
        audit_failed AS AuditFailed, new_issues AS NewIssues, resolved_issues AS ResolvedIssues, regressed_issues AS RegressedIssues,
        scheduled_run AS ScheduledRun, weekly_report_enabled AS WeeklyReportEnabled, crawl_limit_reached AS CrawlLimitReached,
        report_on_scheduled_completion AS ReportOnScheduledCompletion, report_on_manual_completion AS ReportOnManualCompletion
        """;

    // Only audit-event deliveries are retried here; weekly reports and critical alerts keep their existing behaviour.
    // DG-ON-018: CrawlReport deliveries share the same retry and history.
    private const string AuditTypes =
        "N'AuditCompleted', N'AuditPartial', N'AuditFailed', N'NewIssues', N'ResolvedIssues', N'RegressedIssues', N'ScheduledRun', N'CrawlLimitReached', N'CrawlReport'";

    public async Task<AuditNotificationPreferenceRow> GetPreferencesAsync(Guid organizationId, Guid userId, CancellationToken ct = default) =>
        (await _db.QueryAsync<AuditNotificationPreferenceRow>(
            $"SELECT {PreferenceColumns} FROM notification_preferences WHERE organization_id = @organizationId AND user_id = @userId",
            new { organizationId, userId }, ct)).FirstOrDefault() ?? new AuditNotificationPreferenceRow();

    public async Task<AuditNotificationPreferenceRow> UpsertPreferencesAsync(Guid organizationId, Guid userId, AuditNotificationPreferenceRow p, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<AuditNotificationPreferenceRow>(
            """
            MERGE notification_preferences WITH (HOLDLOCK) AS t
            USING (SELECT @organizationId AS organization_id, @userId AS user_id) AS s
                ON t.organization_id = s.organization_id AND t.user_id = s.user_id
            WHEN MATCHED THEN
                UPDATE SET email_enabled = @EmailEnabled, in_app_enabled = @InAppEnabled, audit_completed = @AuditCompleted,
                           audit_partial = @AuditPartial, audit_failed = @AuditFailed, new_issues = @NewIssues,
                           resolved_issues = @ResolvedIssues, regressed_issues = @RegressedIssues, scheduled_run = @ScheduledRun,
                           weekly_report_enabled = @WeeklyReportEnabled, crawl_limit_reached = @CrawlLimitReached,
                           report_on_scheduled_completion = @ReportOnScheduledCompletion, report_on_manual_completion = @ReportOnManualCompletion,
                           updated_at = SYSDATETIMEOFFSET()
            WHEN NOT MATCHED THEN
                INSERT (id, organization_id, user_id, weekly_report_enabled, email_enabled, in_app_enabled, audit_completed, audit_partial,
                        audit_failed, new_issues, resolved_issues, regressed_issues, scheduled_run, crawl_limit_reached,
                        report_on_scheduled_completion, report_on_manual_completion)
                VALUES (@id, @organizationId, @userId, @WeeklyReportEnabled, @EmailEnabled, @InAppEnabled, @AuditCompleted, @AuditPartial,
                        @AuditFailed, @NewIssues, @ResolvedIssues, @RegressedIssues, @ScheduledRun, @CrawlLimitReached,
                        @ReportOnScheduledCompletion, @ReportOnManualCompletion)
            OUTPUT inserted.email_enabled AS EmailEnabled, inserted.in_app_enabled AS InAppEnabled, inserted.audit_completed AS AuditCompleted,
                   inserted.audit_partial AS AuditPartial, inserted.audit_failed AS AuditFailed, inserted.new_issues AS NewIssues,
                   inserted.resolved_issues AS ResolvedIssues, inserted.regressed_issues AS RegressedIssues,
                   inserted.scheduled_run AS ScheduledRun, inserted.weekly_report_enabled AS WeeklyReportEnabled,
                   inserted.crawl_limit_reached AS CrawlLimitReached,
                   inserted.report_on_scheduled_completion AS ReportOnScheduledCompletion,
                   inserted.report_on_manual_completion AS ReportOnManualCompletion;
            """,
            new
            {
                id = Guid.NewGuid(), organizationId, userId, p.EmailEnabled, p.InAppEnabled, p.AuditCompleted, p.AuditPartial, p.AuditFailed,
                p.NewIssues, p.ResolvedIssues, p.RegressedIssues, p.ScheduledRun, p.WeeklyReportEnabled, p.CrawlLimitReached,
                p.ReportOnScheduledCompletion, p.ReportOnManualCompletion
            }, ct);
        return rows.First();
    }

    public Task<CrawlReportSummaryRow?> GetJobReportSummaryAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<CrawlReportSummaryRow>(
            """
            SELECT TOP (1) total_issues AS TotalIssues, critical_issues AS CriticalIssues, high_issues AS HighIssues,
                   medium_issues AS MediumIssues, low_issues AS LowIssues, overall_score AS OverallScore
            FROM seo_audit_snapshots
            WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId
            ORDER BY snapshot_created_at DESC
            """, new { organizationId, websiteId, crawlJobId }, ct);

    // GAP-16: issue types of the job's own (latest) snapshot, grouped by rule. Both tables filter organization_id; the snapshot also filters
    // website and job, so another tenant's or job's issues are never read. Ties are broken by rule code so the order is stable.
    public Task<IReadOnlyList<CrawlReportTopIssueRow>> GetJobTopIssuesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int limit, CancellationToken ct = default) =>
        _db.QueryAsync<CrawlReportTopIssueRow>(
            """
            SELECT TOP (@limit) i.rule_code AS RuleCode, MAX(i.severity) AS Severity,
                   COUNT(DISTINCT i.page_url) AS AffectedPages, COUNT(*) AS Occurrences
            FROM seo_audit_snapshot_issues i
            WHERE i.organization_id = @organizationId AND i.website_id = @websiteId
              AND i.snapshot_id = (SELECT TOP (1) s.id FROM seo_audit_snapshots s
                                   WHERE s.organization_id = @organizationId AND s.website_id = @websiteId AND s.crawl_job_id = @crawlJobId
                                   ORDER BY s.snapshot_created_at DESC)
            GROUP BY i.rule_code
            ORDER BY MAX(i.severity) DESC, COUNT(DISTINCT i.page_url) DESC, COUNT(*) DESC, i.rule_code
            """, new { organizationId, websiteId, crawlJobId, limit }, ct);

    // DG-ON-018: one row per module that has a run for this crawl job (latest run wins). Every branch filters organization_id.
    // GAP-08: CompletedAt is each module run's own completed_at (recommendations: when the newest one was created).
    public Task<IReadOnlyList<CrawlModuleResultRow>> GetJobModuleResultsAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QueryAsync<CrawlModuleResultRow>(
            """
            SELECT * FROM (SELECT TOP (1) N'TechnicalSeo' AS Module, status AS Status, pages_analyzed AS PagesAnalyzed, errors + warnings AS Issues,
                                  errors AS Extra1, warnings AS Extra2, CAST(indexability_score AS DECIMAL(9,2)) AS Score, completed_at AS CompletedAt
                           FROM seo_technical_evaluations WHERE organization_id = @organizationId AND crawl_job_id = @crawlJobId
                           ORDER BY completed_at DESC) t
            UNION ALL
            SELECT * FROM (SELECT TOP (1) N'Metadata', status, pages_analyzed, metadata_issues + heading_issues, metadata_issues, heading_issues, NULL, completed_at
                           FROM seo_metadata_evaluations WHERE organization_id = @organizationId AND crawl_job_id = @crawlJobId
                           ORDER BY completed_at DESC) m (Module, Status, PagesAnalyzed, Issues, Extra1, Extra2, Score, CompletedAt)
            UNION ALL
            SELECT * FROM (SELECT TOP (1) N'ContentQuality', status, pages_analyzed, issue_count, NULL, NULL, NULL, completed_at
                           FROM seo_content_analysis_runs WHERE organization_id = @organizationId AND crawl_job_id = @crawlJobId
                           ORDER BY completed_at DESC) c (Module, Status, PagesAnalyzed, Issues, Extra1, Extra2, Score, CompletedAt)
            UNION ALL
            SELECT * FROM (SELECT TOP (1) N'LinksImages', status, NULL, issue_count, links_total, images_total, NULL, completed_at
                           FROM seo_link_image_runs WHERE organization_id = @organizationId AND crawl_job_id = @crawlJobId
                           ORDER BY completed_at DESC) l (Module, Status, PagesAnalyzed, Issues, Extra1, Extra2, Score, CompletedAt)
            UNION ALL
            SELECT * FROM (SELECT TOP (1) N'Sitemaps', status, NULL, issue_count, sitemap_count, NULL, NULL, completed_at
                           FROM seo_sitemap_runs WHERE organization_id = @organizationId AND crawl_job_id = @crawlJobId
                           ORDER BY completed_at DESC) s (Module, Status, PagesAnalyzed, Issues, Extra1, Extra2, Score, CompletedAt)
            UNION ALL
            SELECT * FROM (SELECT TOP (1) N'StructuredData', status, pages_processed, issue_count, entity_count, NULL, NULL, completed_at
                           FROM seo_structured_data_runs WHERE organization_id = @organizationId AND crawl_job_id = @crawlJobId
                           ORDER BY completed_at DESC) d (Module, Status, PagesAnalyzed, Issues, Extra1, Extra2, Score, CompletedAt)
            UNION ALL
            SELECT * FROM (SELECT TOP (1) N'PagePerformance', a.status, a.targets_done,
                                  (SELECT COUNT(*) FROM seo_performance_issues i WHERE i.organization_id = a.organization_id AND i.audit_id = a.id),
                                  a.targets_failed, NULL, NULL, a.completed_at
                           FROM seo_performance_audits a WHERE a.organization_id = @organizationId AND a.crawl_job_id = @crawlJobId
                           ORDER BY a.requested_at DESC) p (Module, Status, PagesAnalyzed, Issues, Extra1, Extra2, Score, CompletedAt)
            UNION ALL
            SELECT N'Recommendations', N'Completed', NULL, COUNT(*), SUM(CASE WHEN priority = N'High' THEN 1 ELSE 0 END), NULL, NULL, MAX(created_at)
            FROM seo_page_recommendations WHERE organization_id = @organizationId AND crawl_job_id = @crawlJobId
            HAVING COUNT(*) > 0
            """, new { organizationId, crawlJobId }, ct);

    public async Task<LifecycleCountsRow> GetJobLifecycleCountsAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<LifecycleCountsRow>(
            """
            SELECT ISNULL(SUM(CASE WHEN new_classification = N'New' THEN 1 ELSE 0 END), 0) AS NewIssues,
                   ISNULL(SUM(CASE WHEN new_classification = N'Resolved' THEN 1 ELSE 0 END), 0) AS ResolvedIssues,
                   ISNULL(SUM(CASE WHEN new_classification = N'Regressed' THEN 1 ELSE 0 END), 0) AS RegressedIssues
            FROM seo_issue_lifecycle_events
            WHERE organization_id = @organizationId AND crawl_job_id = @crawlJobId
            """, new { organizationId, crawlJobId }, ct) ?? new LifecycleCountsRow();

    public Task<IReadOnlyList<RetryableDeliveryRow>> ListRetryableAsync(int maxAttempts, DateTimeOffset failedBefore, int limit, CancellationToken ct = default) =>
        _db.QueryAsync<RetryableDeliveryRow>(
            $"""
             SELECT TOP (@limit) rd.id AS Id, rd.organization_id AS OrganizationId, rd.website_id AS WebsiteId, rd.user_id AS UserId,
                    rd.report_type AS ReportType, rd.dedup_key AS DedupKey, u.email AS Email, u.display_name AS DisplayName,
                    rd.attempt_count AS AttemptCount
             FROM report_deliveries rd
             JOIN users u ON u.id = rd.user_id
             WHERE rd.status = 2 AND rd.attempt_count < @maxAttempts AND rd.updated_at <= @failedBefore
               AND rd.report_type IN ({AuditTypes})
             ORDER BY rd.updated_at
             """, new { maxAttempts, failedBefore, limit }, ct);

    public async Task<bool> TryBeginRetryAsync(Guid deliveryId, int expectedAttempt, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE report_deliveries
            SET status = 0, attempt_count = attempt_count + 1, updated_at = SYSDATETIMEOFFSET()
            WHERE id = @deliveryId AND status = 2 AND attempt_count = @expectedAttempt
            """, new { deliveryId, expectedAttempt }, ct) == 1;

    public async Task<RowPage<AuditNotificationHistoryRow>> ListHistoryAsync(Guid organizationId, Guid? websiteId, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        var size = Math.Clamp(pageSize, 1, 100);
        var offset = (Math.Max(1, page) - 1) * size;
        int? statusCode = status?.Trim().ToLowerInvariant() switch { "pending" => 0, "sent" => 1, "failed" => 2, _ => null };
        var where =
            $"""
             rd.organization_id = @organizationId AND (@websiteId IS NULL OR rd.website_id = @websiteId)
               AND (@statusCode IS NULL OR rd.status = @statusCode) AND rd.report_type IN ({AuditTypes})
             """;
        var args = new { organizationId, websiteId, statusCode, offset, size };

        var items = await _db.QueryAsync<AuditNotificationHistoryRow>(
            $"""
             SELECT rd.id AS Id, rd.website_id AS WebsiteId, rd.user_id AS UserId, rd.report_type AS ReportType, rd.status AS Status,
                    rd.error AS Error, rd.attempt_count AS AttemptCount, rd.sent_at AS SentAt, rd.created_at AS CreatedAt
             FROM report_deliveries rd
             WHERE {where}
             ORDER BY rd.created_at DESC, rd.id
             OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY
             """, args, ct);
        var total = await _db.QuerySingleOrDefaultAsync<long>($"SELECT COUNT(*) FROM report_deliveries rd WHERE {where}", args, ct);
        return new RowPage<AuditNotificationHistoryRow>(items, total);
    }
}
