using Microsoft.Data.SqlClient;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Metadata;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// DG-ON-005: Dapper access for the Metadata and Heading analysis. Crawl pages and page facts have no tenant column of their own, so every
/// read is joined to <c>crawl_jobs</c> and filtered by organization, website and audit; evaluations and findings filter <c>organization_id</c>.
/// All user input is a parameter; SQL text is constant.
/// </summary>
public sealed class MetadataAnalysisRepository : IMetadataAnalysisRepository
{
    private readonly DapperDataAccess _db;
    public MetadataAnalysisRepository(DapperDataAccess db) => _db = db;

    private const string PageColumns =
        """
        p.id AS CrawlPageId, p.url AS Url, p.final_url AS FinalUrl, p.status AS CrawlStatus, p.status_code AS StatusCode,
        p.content_type AS ContentType, p.skipped_reason AS SkippedReason, p.redirect_chain_json AS RedirectChainJson,
        p.fetched_at AS FetchedAt, pf.extraction_status AS ExtractionStatus, pf.page_title AS PageTitle,
        pf.meta_description AS MetaDescription, pf.canonical_url AS CanonicalUrl, pf.robots_meta AS RobotsMeta,
        pf.x_robots_tag AS XRobotsTag, pf.language AS Language, pf.viewport AS Viewport, pf.word_count AS WordCount,
        CASE WHEN @includeJson = 1 THEN pf.headings_json END AS HeadingsJson,
        CASE WHEN @includeJson = 1 THEN pf.open_graph_json END AS OpenGraphJson,
        CASE WHEN @includeJson = 1 THEN pf.social_metadata_json END AS SocialMetadataJson
        """;

    private const string PageFrom =
        """
        FROM crawl_pages p
        JOIN crawl_jobs j ON j.id = p.crawl_job_id
        LEFT JOIN SEO_PageFacts pf ON pf.crawl_page_id = p.id
        WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId
        """;

    public Task<IReadOnlyList<MetadataPageRow>> LoadPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, bool includeJson,
        CancellationToken ct = default) =>
        _db.QueryAsync<MetadataPageRow>(
            $"""
             SELECT TOP (@max) {PageColumns}
             {PageFrom}
             ORDER BY p.url, p.id
             """, new { organizationId, websiteId, crawlJobId, max, includeJson = includeJson ? 1 : 0 }, ct);

    public Task<IReadOnlyList<MetadataPageRow>> LoadPageBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string? afterUrl, Guid? afterId,
        int take, CancellationToken ct = default) =>
        _db.QueryAsync<MetadataPageRow>(
            $"""
             SELECT TOP (@take) {PageColumns}
             {PageFrom}
               AND (@afterUrl IS NULL OR p.url > @afterUrl OR (p.url = @afterUrl AND p.id > @afterId))
             ORDER BY p.url, p.id
             """, new { organizationId, websiteId, crawlJobId, afterUrl, afterId, take, includeJson = 0 }, ct);

    public Task<IReadOnlyList<MetadataPageRow>> LoadPagesByIdsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<Guid> pageIds,
        CancellationToken ct = default) =>
        _db.QueryAsync<MetadataPageRow>(
            $"""
             SELECT {PageColumns}
             {PageFrom}
               AND p.id IN @pageIds
             ORDER BY p.url, p.id
             """, new { organizationId, websiteId, crawlJobId, pageIds, includeJson = 0 }, ct);

    public Task<int> CountExtractedPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT COUNT(*)
            FROM SEO_PageFacts pf
            JOIN crawl_pages p ON p.id = pf.crawl_page_id
            JOIN crawl_jobs j ON j.id = p.crawl_job_id
            WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId
              AND pf.extraction_status = 1
            """, new { organizationId, websiteId, crawlJobId }, ct);

    private sealed class EnqueueRow
    {
        public Guid Id { get; set; }
        public bool Created { get; set; }
    }

    public async Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, DateTimeOffset now,
        string ruleSetVersion, CancellationToken ct = default)
    {
        try
        {
            var row = await _db.QuerySingleOrDefaultAsync<EnqueueRow>(
                """
                DECLARE @existing UNIQUEIDENTIFIER = (
                    SELECT TOP (1) id FROM seo_metadata_evaluations
                    WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId
                      AND status IN (N'Pending', N'Running'));
                IF @existing IS NOT NULL
                    SELECT @existing AS Id, CAST(0 AS BIT) AS Created;
                ELSE
                BEGIN
                    INSERT INTO seo_metadata_evaluations (id, organization_id, website_id, crawl_job_id, rule_set_version, status, requested_at)
                    VALUES (@id, @organizationId, @websiteId, @crawlJobId, @ruleSetVersion, N'Pending', @now);
                    SELECT @id AS Id, CAST(1 AS BIT) AS Created;
                END
                """, new { id = Guid.NewGuid(), organizationId, websiteId, crawlJobId, ruleSetVersion, now }, ct);
            return (row!.Id, row.Created);
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            // Lost the race against a concurrent submission: the unique active-run index guarantees there is one to return.
            var existing = await GetActiveAsync(organizationId, websiteId, crawlJobId, ct);
            if (existing is null) throw;
            return (existing.Id, false);
        }
    }

    public Task<MetadataWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<MetadataWorkItem>(
            """
            WITH next AS (
                SELECT TOP (1) id FROM seo_metadata_evaluations WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE status = N'Pending' OR (status = N'Running' AND claimed_at <= @leaseCutoff)
                ORDER BY requested_at)
            UPDATE e SET status = N'Running', claimed_at = @now, started_at = COALESCE(e.started_at, @now)
            OUTPUT inserted.id AS Id, inserted.organization_id AS OrganizationId, inserted.website_id AS WebsiteId, inserted.crawl_job_id AS CrawlJobId
            FROM seo_metadata_evaluations e JOIN next n ON n.id = e.id
            """, new { now, leaseCutoff }, ct);

    public Task CompleteAsync(Guid evaluationId, string status, int pagesAnalyzed, int metadataIssues, int headingIssues, string resultsJson,
        DateTimeOffset completedAt, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_metadata_evaluations
            SET status = @status, pages_analyzed = @pagesAnalyzed, metadata_issues = @metadataIssues, heading_issues = @headingIssues,
                results_json = @resultsJson, error_code = NULL, completed_at = @completedAt
            WHERE id = @evaluationId AND status = N'Running'
            """, new { evaluationId, status, pagesAnalyzed, metadataIssues, headingIssues, resultsJson, completedAt }, ct);

    public Task FailAsync(Guid evaluationId, string errorCode, DateTimeOffset completedAt, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_metadata_evaluations
            SET status = N'Failed', error_code = @errorCode, completed_at = @completedAt
            WHERE id = @evaluationId AND status IN (N'Pending', N'Running')
            """, new { evaluationId, errorCode, completedAt }, ct);

    private const string EvaluationColumns =
        """
        id AS Id, crawl_job_id AS CrawlJobId, rule_set_version AS RuleSetVersion, status AS Status, pages_analyzed AS PagesAnalyzed,
        metadata_issues AS MetadataIssues, heading_issues AS HeadingIssues, results_json AS ResultsJson, requested_at AS RequestedAt,
        started_at AS StartedAt, completed_at AS CompletedAt
        """;

    public Task<MetadataEvaluationRow?> GetLatestCompletedAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<MetadataEvaluationRow>(
            $"""
             SELECT TOP (1) {EvaluationColumns}
             FROM seo_metadata_evaluations
             WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId
               AND status IN (N'Completed', N'CompletedWithErrors')
             ORDER BY completed_at DESC, id
             """, new { organizationId, websiteId, crawlJobId }, ct);

    public Task<MetadataEvaluationRow?> GetActiveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<MetadataEvaluationRow>(
            """
            SELECT TOP (1) id AS Id, crawl_job_id AS CrawlJobId, rule_set_version AS RuleSetVersion, status AS Status, requested_at AS RequestedAt,
                   started_at AS StartedAt
            FROM seo_metadata_evaluations
            WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId AND status IN (N'Pending', N'Running')
            ORDER BY requested_at DESC, id
            """, new { organizationId, websiteId, crawlJobId }, ct);

    public Task<IReadOnlyList<MetadataEvaluationRow>> ListLatestPerAuditAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default) =>
        _db.QueryAsync<MetadataEvaluationRow>(
            $"""
             WITH ranked AS (
                 SELECT *, ROW_NUMBER() OVER (PARTITION BY crawl_job_id ORDER BY completed_at DESC, id) AS rn
                 FROM seo_metadata_evaluations
                 WHERE organization_id = @organizationId AND website_id = @websiteId AND status IN (N'Completed', N'CompletedWithErrors'))
             SELECT TOP (@take) {EvaluationColumns}
             FROM ranked
             WHERE rn = 1
             ORDER BY completed_at DESC, id
             """, new { organizationId, websiteId, take }, ct);

    // Same MERGE contract as TechnicalSeoRepository.UpsertFindingAsync (unique (website_id, fingerprint); Resolved recurs -> Open + regressed,
    // Ignored stays ignored). A recurring finding keeps the rule_version that first produced it.
    public Task UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category, int severity,
        string url, string? evidence, string description, string fingerprint, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            $"""
            MERGE seo_findings WITH (HOLDLOCK) AS t
            USING (SELECT @websiteId AS website_id, @fingerprint AS fingerprint) AS s
                ON t.website_id = s.website_id AND t.fingerprint = s.fingerprint
            WHEN MATCHED THEN
                UPDATE SET crawl_job_id = @crawlJobId,
                    category = @category,
                    severity = @severity,
                    url = @url,
                    evidence = @evidence,
                    description = @description,
                    status = CASE WHEN t.status = 1 THEN 0 ELSE t.status END,
                    regressed_at = CASE WHEN t.status = 1 THEN SYSDATETIMEOFFSET() ELSE t.regressed_at END,
                    resolution_id = CASE WHEN t.status = 1 THEN NULL ELSE t.resolution_id END,
                    last_seen_at = SYSDATETIMEOFFSET(),
                    updated_at = SYSDATETIMEOFFSET()
            WHEN NOT MATCHED THEN
                INSERT (id, organization_id, website_id, crawl_job_id, rule_code, rule_version, category, severity, url, evidence, description, fingerprint, status)
                VALUES (@id, @organizationId, @websiteId, @crawlJobId, @ruleCode, @ruleVersion, @category, @severity, @url, @evidence, @description, @fingerprint, 0);

            {ResolutionSql.ReopenAfterScan}
            """,
            new
            {
                id = Guid.NewGuid(), organizationId, websiteId, crawlJobId, ruleCode, ruleVersion, category, severity,
                url, evidence, description, fingerprint
            }, ct);

    public Task<IReadOnlyList<MetadataFindingDateRow>> ListFindingDatesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QueryAsync<MetadataFindingDateRow>(
            """
            SELECT rule_code AS RuleCode, MIN(first_seen_at) AS FirstSeenAt, MAX(last_seen_at) AS LastSeenAt
            FROM seo_findings
            WHERE organization_id = @organizationId AND website_id = @websiteId
              AND (rule_code LIKE N'META-%' OR rule_code LIKE N'HEAD-%')
            GROUP BY rule_code
            ORDER BY rule_code
            """, new { organizationId, websiteId }, ct);

    /// <summary>GAP-24: finding counts and the unified status of each META/HEAD rule on the website.</summary>
    public Task<IReadOnlyList<OnPageRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QueryAsync<OnPageRuleStatusRow>(OnPageRuleStatusSql.ListRuleStatuses("f.rule_code LIKE N'META-%' OR f.rule_code LIKE N'HEAD-%'"),
            new { organizationId, websiteId }, ct);
}
