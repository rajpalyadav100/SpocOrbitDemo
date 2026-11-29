using SpocOrbit.Platform.Application.Models.Monitoring;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>DG-MON-001. Like ProblemRepository, reads across both seo_findings and a11y_findings via
/// UNION ALL; unlike it, also owns writing the comparison/history tables introduced by this ticket.</summary>
public sealed class CrawlComparisonRepository : ICrawlComparisonRepository
{
    private readonly DapperDataAccess _db;
    public CrawlComparisonRepository(DapperDataAccess db) => _db = db;

    private const string SummaryColumns =
        """
        id AS Id, crawl_job_id AS CrawlJobId, previous_crawl_job_id AS PreviousCrawlJobId, is_baseline AS IsBaseline,
        new_count AS NewCount, resolved_count AS ResolvedCount, unchanged_count AS UnchangedCount,
        regressed_count AS RegressedCount, baseline_count AS BaselineCount, created_at AS CreatedAt
        """;

    // T-SQL OUTPUT needs the inserted. prefix on every column (MERGE ... OUTPUT replaces RETURNING).
    private const string SummaryOutputColumns =
        """
        inserted.id AS Id, inserted.crawl_job_id AS CrawlJobId, inserted.previous_crawl_job_id AS PreviousCrawlJobId,
        inserted.is_baseline AS IsBaseline, inserted.new_count AS NewCount, inserted.resolved_count AS ResolvedCount,
        inserted.unchanged_count AS UnchangedCount, inserted.regressed_count AS RegressedCount,
        inserted.baseline_count AS BaselineCount, inserted.created_at AS CreatedAt
        """;

    public Task<IReadOnlyList<CurrentFindingRow>> GetCurrentFindingsAsync(Guid organizationId, Guid websiteId,
        Guid crawlJobId, CancellationToken ct = default) =>
        _db.QueryAsync<CurrentFindingRow>(
            """
            SELECT 'Seo' AS Source, id AS FindingId, fingerprint AS Fingerprint, rule_code AS RuleCode, first_seen_at AS FirstSeenAt, severity AS Severity
            FROM seo_findings
            WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId
            UNION ALL
            SELECT 'Accessibility' AS Source, id AS FindingId, fingerprint AS Fingerprint, platform_rule_code AS RuleCode, first_seen_at AS FirstSeenAt, severity AS Severity
            FROM a11y_findings
            WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId
            """,
            new { organizationId, websiteId, crawlJobId }, ct);

    public async Task<ComparisonSummaryRow?> GetPreviousComparisonAsync(Guid organizationId, Guid websiteId,
        Guid excludeCrawlJobId, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<ComparisonSummaryRow>(
            $"""
             SELECT TOP (1) {SummaryColumns}
             FROM crawl_comparisons
             WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id != @excludeCrawlJobId
             ORDER BY created_at DESC
             """,
            new { organizationId, websiteId, excludeCrawlJobId }, ct);
        return rows.FirstOrDefault();
    }

    public Task<IReadOnlyList<ComparisonItemRow>> GetActiveItemsAsync(Guid comparisonId, CancellationToken ct = default) =>
        _db.QueryAsync<ComparisonItemRow>(
            """
            SELECT source AS Source, finding_id AS FindingId, fingerprint AS Fingerprint,
                   rule_code AS RuleCode, classification AS Classification, severity AS Severity
            FROM crawl_comparison_items
            WHERE comparison_id = @comparisonId AND classification != 'Resolved'
            """,
            new { comparisonId }, ct);

    public async Task<ComparisonSummaryRow> SaveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId,
        Guid? previousCrawlJobId, bool isBaseline, IReadOnlyList<ComparisonItemRow> items, CancellationToken ct = default)
    {
        var newCount = items.Count(i => i.Classification == "New");
        var resolvedCount = items.Count(i => i.Classification == "Resolved");
        var unchangedCount = items.Count(i => i.Classification == "Unchanged");
        var regressedCount = items.Count(i => i.Classification == "Regressed");
        var baselineCount = items.Count(i => i.Classification == "Baseline");

        var rows = await _db.QueryAsync<ComparisonSummaryRow>(
            $"""
             MERGE crawl_comparisons WITH (HOLDLOCK) AS t
             USING (SELECT @crawlJobId AS crawl_job_id) AS s
                 ON t.crawl_job_id = s.crawl_job_id
             WHEN MATCHED THEN
                 UPDATE SET previous_crawl_job_id = @previousCrawlJobId,
                     is_baseline = @isBaseline,
                     new_count = @newCount,
                     resolved_count = @resolvedCount,
                     unchanged_count = @unchangedCount,
                     regressed_count = @regressedCount,
                     baseline_count = @baselineCount
             WHEN NOT MATCHED THEN
                 INSERT (id, organization_id, website_id, crawl_job_id, previous_crawl_job_id, is_baseline,
                         new_count, resolved_count, unchanged_count, regressed_count, baseline_count)
                 VALUES (@id, @organizationId, @websiteId, @crawlJobId, @previousCrawlJobId, @isBaseline,
                         @newCount, @resolvedCount, @unchangedCount, @regressedCount, @baselineCount)
             OUTPUT {SummaryOutputColumns};
             """,
            new
            {
                id = Guid.NewGuid(), organizationId, websiteId, crawlJobId, previousCrawlJobId, isBaseline,
                newCount, resolvedCount, unchangedCount, regressedCount, baselineCount
            }, ct);
        var comparison = rows.First();

        // Re-running comparison for the same job (rare — e.g. manual retry) replaces its items
        // rather than duplicating them.
        await _db.ExecuteAsync("DELETE FROM crawl_comparison_items WHERE comparison_id = @id", new { comparison.Id }, ct);

        foreach (var item in items)
        {
            await _db.ExecuteAsync(
                """
                INSERT INTO crawl_comparison_items
                    (id, comparison_id, organization_id, website_id, source, finding_id, fingerprint, rule_code, classification, severity)
                VALUES
                    (@id, @comparisonId, @organizationId, @websiteId, @source, @findingId, @fingerprint, @ruleCode, @classification, @severity)
                """,
                new
                {
                    id = Guid.NewGuid(), comparisonId = comparison.Id, organizationId, websiteId,
                    item.Source, item.FindingId, item.Fingerprint, item.RuleCode, item.Classification, item.Severity
                }, ct);
        }

        return comparison;
    }

    public async Task<IReadOnlyList<AbsentFindingStateRow>> GetAbsentFindingStatesAsync(Guid organizationId, Guid websiteId,
        Guid crawlJobId, IReadOnlyList<ComparisonItemRow> absent, CancellationToken ct = default)
    {
        var result = new List<AbsentFindingStateRow>();

        var seoIds = absent.Where(a => a.Source == "Seo").Select(a => a.FindingId).ToArray();
        if (seoIds.Length > 0)
        {
            // SEO: the page counts as re-checked when this crawl fetched it successfully.
            result.AddRange(await _db.QueryAsync<AbsentFindingStateRow>(
                """
                SELECT 'Seo' AS Source, sf.id AS FindingId,
                       CAST(CASE WHEN EXISTS (SELECT 1 FROM crawl_pages p
                                              WHERE p.crawl_job_id = @crawlJobId AND p.url = sf.url AND p.status = 1)
                                 THEN 1 ELSE 0 END AS BIT) AS PageRechecked,
                       sf.not_rechecked_crawls AS NotRecheckedCrawls
                FROM seo_findings sf
                WHERE sf.organization_id = @organizationId AND sf.website_id = @websiteId AND sf.id IN @ids
                """,
                new { organizationId, websiteId, crawlJobId, ids = seoIds }, ct));
        }

        var a11yIds = absent.Where(a => a.Source == "Accessibility").Select(a => a.FindingId).ToArray();
        if (a11yIds.Length > 0)
        {
            // Accessibility: re-checked only when this crawl's axe scan of the page actually completed.
            result.AddRange(await _db.QueryAsync<AbsentFindingStateRow>(
                """
                SELECT 'Accessibility' AS Source, af.id AS FindingId,
                       CAST(CASE WHEN EXISTS (SELECT 1 FROM crawl_pages p
                                              WHERE p.crawl_job_id = @crawlJobId AND p.url = af.url AND p.a11y_status = 'Scanned')
                                 THEN 1 ELSE 0 END AS BIT) AS PageRechecked,
                       af.not_rechecked_crawls AS NotRecheckedCrawls
                FROM a11y_findings af
                WHERE af.organization_id = @organizationId AND af.website_id = @websiteId AND af.id IN @ids
                """,
                new { organizationId, websiteId, crawlJobId, ids = a11yIds }, ct));
        }

        return result;
    }

    // One statement pair per findings table: stamp the classification on rows in this comparison, then retire rows that
    // are no longer part of it. consecutive_crawls / not_rechecked_crawls only advance once per job (re-run safe).
    private static string ProblemStateStatements(string table, string source) =>
        $"""
         UPDATE f
         SET change_status = i.classification,
             is_current = 1,
             consecutive_crawls = CASE WHEN f.classified_crawl_job_id = @crawlJobId THEN f.consecutive_crawls
                                       WHEN i.classification = 'Unchanged' THEN f.consecutive_crawls + 1
                                       ELSE 1 END,
             not_rechecked_crawls = CASE WHEN f.classified_crawl_job_id = @crawlJobId THEN f.not_rechecked_crawls
                                         WHEN i.classification = 'NotRechecked' THEN f.not_rechecked_crawls + 1
                                         ELSE 0 END,
             classified_crawl_job_id = @crawlJobId
         FROM {table} f
         JOIN crawl_comparison_items i ON i.finding_id = f.id AND i.source = '{source}' AND i.comparison_id = @comparisonId
         WHERE f.organization_id = @organizationId AND f.website_id = @websiteId;

         -- Resolved is shown for one crawl only; dropped NotRechecked rows and never-classified legacy rows leave too.
         UPDATE f
         SET is_current = 0,
             change_status = COALESCE(f.change_status, 'NotRechecked')
         FROM {table} f
         WHERE f.organization_id = @organizationId AND f.website_id = @websiteId
           AND (f.is_current = 1 OR f.change_status IS NULL)
           AND NOT EXISTS (SELECT 1 FROM crawl_comparison_items i
                           WHERE i.comparison_id = @comparisonId AND i.source = '{source}' AND i.finding_id = f.id);
         """;

    public Task ApplyProblemStateAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid comparisonId,
        CancellationToken ct = default) =>
        _db.ExecuteAsync(
            $"""
             SET XACT_ABORT ON;
             BEGIN TRY
                 BEGIN TRAN;

                 -- One classification per website at a time.
                 DECLARE @resource NVARCHAR(255) = N'problems:' + CONVERT(NVARCHAR(36), @websiteId);
                 DECLARE @lock INT;
                 EXEC @lock = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
                 IF @lock < 0 THROW 50001, 'Could not lock problem classification for the website.', 1;

                 -- A job that completed before the one already classified is stale: skip it.
                 IF EXISTS (SELECT 1
                            FROM websites w
                            JOIN crawl_jobs latest ON latest.id = w.latest_classified_crawl_job_id
                            JOIN crawl_jobs cur ON cur.id = @crawlJobId
                            WHERE w.id = @websiteId AND w.organization_id = @organizationId
                              AND latest.id <> cur.id AND latest.completed_at > cur.completed_at)
                 BEGIN
                     COMMIT;
                     RETURN;
                 END

                 {ProblemStateStatements("seo_findings", "Seo")}
                 {ProblemStateStatements("a11y_findings", "Accessibility")}

                 UPDATE websites
                 SET latest_classified_crawl_job_id = @crawlJobId, latest_classified_at = SYSDATETIMEOFFSET()
                 WHERE id = @websiteId AND organization_id = @organizationId;

                 UPDATE crawl_jobs SET problems_classified_at = SYSDATETIMEOFFSET()
                 WHERE id = @crawlJobId AND organization_id = @organizationId;

                 COMMIT;
             END TRY
             BEGIN CATCH
                 IF @@TRANCOUNT > 0 ROLLBACK;
                 THROW;
             END CATCH
             """,
            new { organizationId, websiteId, crawlJobId, comparisonId }, ct);

    public async Task<ComparisonSummaryRow?> GetLatestAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<ComparisonSummaryRow>(
            $"""
             SELECT TOP (1) {SummaryColumns} FROM crawl_comparisons
             WHERE organization_id = @organizationId AND website_id = @websiteId
             ORDER BY created_at DESC
             """,
            new { organizationId, websiteId }, ct);
        return rows.FirstOrDefault();
    }

    public Task<IReadOnlyList<ComparisonSummaryRow>> ListHistoryAsync(Guid organizationId, Guid websiteId,
        int limit, CancellationToken ct = default) =>
        _db.QueryAsync<ComparisonSummaryRow>(
            $"""
             SELECT TOP (@limit) {SummaryColumns} FROM crawl_comparisons
             WHERE organization_id = @organizationId AND website_id = @websiteId
             ORDER BY created_at DESC
             """,
            new { organizationId, websiteId, limit }, ct);

    public async Task<ComparisonSummaryRow?> GetByIdAsync(Guid organizationId, Guid comparisonId, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<ComparisonSummaryRow>(
            $"""
             SELECT {SummaryColumns} FROM crawl_comparisons
             WHERE id = @comparisonId AND organization_id = @organizationId
             """,
            new { comparisonId, organizationId }, ct);
        return rows.FirstOrDefault();
    }

    public Task<IReadOnlyList<ComparisonItemRow>> GetItemsAsync(Guid comparisonId, string? classification, CancellationToken ct = default) =>
        _db.QueryAsync<ComparisonItemRow>(
            """
            SELECT source AS Source, finding_id AS FindingId, fingerprint AS Fingerprint,
                   rule_code AS RuleCode, classification AS Classification, severity AS Severity
            FROM crawl_comparison_items
            WHERE comparison_id = @comparisonId AND (@classification IS NULL OR classification = @classification)
            ORDER BY classification, rule_code
            """,
            new { comparisonId, classification }, ct);
}
