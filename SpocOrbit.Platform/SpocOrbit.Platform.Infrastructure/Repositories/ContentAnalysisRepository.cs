using System.Text.Json;
using Microsoft.Data.SqlClient;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Content;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// DG-ON-006: Dapper access for Content Quality analysis. Crawl pages and page facts have no tenant column of their own, so every read is joined to
/// <c>crawl_jobs</c> and filtered by organization, website and audit; runs, per-page metrics and findings filter <c>organization_id</c>.
/// All user input is a parameter; SQL text is constant.
/// </summary>
public sealed class ContentAnalysisRepository : IContentAnalysisRepository
{
    private const int UpsertChunk = 500;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly DapperDataAccess _db;
    public ContentAnalysisRepository(DapperDataAccess db) => _db = db;

    private const string PageColumns =
        """
        p.id AS CrawlPageId, p.url AS Url, p.final_url AS FinalUrl, p.status AS CrawlStatus, p.status_code AS StatusCode,
        p.content_type AS ContentType, p.skipped_reason AS SkippedReason, p.redirect_chain_json AS RedirectChainJson,
        p.fetched_at AS FetchedAt, pf.extraction_status AS ExtractionStatus, pf.page_title AS PageTitle,
        pf.meta_description AS MetaDescription, pf.canonical_url AS CanonicalUrl, pf.robots_meta AS RobotsMeta,
        pf.x_robots_tag AS XRobotsTag, pf.language AS Language, pf.word_count AS WordCount,
        CASE WHEN @includeText = 1 THEN pf.main_content_text END AS MainContentText,
        CASE WHEN @includeText = 1 THEN pf.headings_json END AS HeadingsJson,
        CASE WHEN @includeText = 1 THEN pf.structured_data_json END AS StructuredDataJson
        """;

    private const string PageFrom =
        """
        FROM crawl_pages p
        JOIN crawl_jobs j ON j.id = p.crawl_job_id
        LEFT JOIN SEO_PageFacts pf ON pf.crawl_page_id = p.id
        WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId
        """;

    public Task<IReadOnlyList<ContentPageRow>> LoadPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, bool includeText,
        CancellationToken ct = default) =>
        _db.QueryAsync<ContentPageRow>(
            $"""
             SELECT TOP (@max) {PageColumns}
             {PageFrom}
             ORDER BY p.url, p.id
             """, new { organizationId, websiteId, crawlJobId, max, includeText = includeText ? 1 : 0 }, ct);

    public Task<IReadOnlyList<ContentPageRow>> LoadPageBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string? afterUrl, Guid? afterId,
        int take, CancellationToken ct = default) =>
        _db.QueryAsync<ContentPageRow>(
            $"""
             SELECT TOP (@take) {PageColumns}
             {PageFrom}
               AND (@afterUrl IS NULL OR p.url > @afterUrl OR (p.url = @afterUrl AND p.id > @afterId))
             ORDER BY p.url, p.id
             """, new { organizationId, websiteId, crawlJobId, afterUrl, afterId, take, includeText = 0 }, ct);

    public Task<IReadOnlyList<ContentPageRow>> LoadPagesByIdsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<Guid> pageIds,
        bool includeText, CancellationToken ct = default) =>
        _db.QueryAsync<ContentPageRow>(
            $"""
             SELECT {PageColumns}
             {PageFrom}
               AND p.id IN @pageIds
             ORDER BY p.url, p.id
             """, new { organizationId, websiteId, crawlJobId, pageIds, includeText = includeText ? 1 : 0 }, ct);

    public Task<int> CountPagesWithMainContentAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT COUNT(*)
            FROM SEO_PageFacts pf
            JOIN crawl_pages p ON p.id = pf.crawl_page_id
            JOIN crawl_jobs j ON j.id = p.crawl_job_id
            WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId
              AND pf.extraction_status = 1 AND pf.main_content_text IS NOT NULL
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
                    SELECT TOP (1) id FROM seo_content_analysis_runs
                    WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId
                      AND status IN (N'Pending', N'Running'));
                IF @existing IS NOT NULL
                    SELECT @existing AS Id, CAST(0 AS BIT) AS Created;
                ELSE
                BEGIN
                    INSERT INTO seo_content_analysis_runs (id, organization_id, website_id, crawl_job_id, rule_set_version, status, requested_at)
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

    public Task<ContentWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<ContentWorkItem>(
            """
            WITH next AS (
                SELECT TOP (1) id FROM seo_content_analysis_runs WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE status = N'Pending' OR (status = N'Running' AND claimed_at <= @leaseCutoff)
                ORDER BY requested_at)
            UPDATE e SET status = N'Running', claimed_at = @now, started_at = COALESCE(e.started_at, @now)
            OUTPUT inserted.id AS Id, inserted.organization_id AS OrganizationId, inserted.website_id AS WebsiteId, inserted.crawl_job_id AS CrawlJobId
            FROM seo_content_analysis_runs e JOIN next n ON n.id = e.id
            """, new { now, leaseCutoff }, ct);

    public Task CompleteAsync(Guid runId, string status, int pagesAnalyzed, int issueCount, string resultsJson, DateTimeOffset completedAt,
        CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_content_analysis_runs
            SET status = @status, pages_analyzed = @pagesAnalyzed, issue_count = @issueCount,
                results_json = @resultsJson, error_code = NULL, completed_at = @completedAt
            WHERE id = @runId AND status = N'Running'
            """, new { runId, status, pagesAnalyzed, issueCount, resultsJson, completedAt }, ct);

    public Task FailAsync(Guid runId, string errorCode, DateTimeOffset completedAt, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_content_analysis_runs
            SET status = N'Failed', error_code = @errorCode, completed_at = @completedAt
            WHERE id = @runId AND status IN (N'Pending', N'Running')
            """, new { runId, errorCode, completedAt }, ct);

    private const string RunColumns =
        """
        id AS Id, crawl_job_id AS CrawlJobId, rule_set_version AS RuleSetVersion, status AS Status, pages_analyzed AS PagesAnalyzed,
        issue_count AS IssueCount, results_json AS ResultsJson, requested_at AS RequestedAt, started_at AS StartedAt, completed_at AS CompletedAt
        """;

    public Task<ContentRunRow?> GetLatestCompletedAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<ContentRunRow>(
            $"""
             SELECT TOP (1) {RunColumns}
             FROM seo_content_analysis_runs
             WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId
               AND status IN (N'Completed', N'CompletedWithErrors')
             ORDER BY completed_at DESC, id
             """, new { organizationId, websiteId, crawlJobId }, ct);

    public Task<ContentRunRow?> GetActiveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<ContentRunRow>(
            """
            SELECT TOP (1) id AS Id, crawl_job_id AS CrawlJobId, rule_set_version AS RuleSetVersion, status AS Status, requested_at AS RequestedAt,
                   started_at AS StartedAt
            FROM seo_content_analysis_runs
            WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId AND status IN (N'Pending', N'Running')
            ORDER BY requested_at DESC, id
            """, new { organizationId, websiteId, crawlJobId }, ct);

    public Task<IReadOnlyList<ContentRunRow>> ListLatestPerAuditAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default) =>
        _db.QueryAsync<ContentRunRow>(
            $"""
             WITH ranked AS (
                 SELECT *, ROW_NUMBER() OVER (PARTITION BY crawl_job_id ORDER BY completed_at DESC, id) AS rn
                 FROM seo_content_analysis_runs
                 WHERE organization_id = @organizationId AND website_id = @websiteId AND status IN (N'Completed', N'CompletedWithErrors'))
             SELECT TOP (@take) {RunColumns}
             FROM ranked
             WHERE rn = 1
             ORDER BY completed_at DESC, id
             """, new { organizationId, websiteId, take }, ct);

    // Same MERGE contract as MetadataAnalysisRepository.UpsertFindingAsync (unique (website_id, fingerprint); Resolved recurs -> Open + regressed,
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

    public async Task UpsertPageAnalysesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string analysisVersion,
        IReadOnlyList<ContentPageAnalysisRow> rows, DateTimeOffset now, CancellationToken ct = default)
    {
        for (var i = 0; i < rows.Count; i += UpsertChunk)
        {
            var json = JsonSerializer.Serialize(rows.Skip(i).Take(UpsertChunk), Json);
            await _db.ExecuteAsync(
                """
                MERGE dbo.seo_page_content_analysis WITH (HOLDLOCK) AS t
                USING (
                    SELECT s.*
                    FROM OPENJSON(@json) WITH (
                        crawlPageId uniqueidentifier '$.crawlPageId', contentHash nvarchar(64) '$.contentHash', languageCode nvarchar(20) '$.languageCode',
                        wordCount int '$.wordCount', characterCount int '$.characterCount', paragraphCount int '$.paragraphCount',
                        headingCount int '$.headingCount', isThin bit '$.isThin', isDuplicate bit '$.isDuplicate',
                        duplicateGroupHash nvarchar(64) '$.duplicateGroupHash', extractionStatus tinyint '$.extractionStatus',
                        contentType nvarchar(50) '$.contentType', similarityGroupId uniqueidentifier '$.similarityGroupId',
                        qualityScore decimal(5,2) '$.qualityScore') s
                    JOIN crawl_pages p ON p.id = s.crawlPageId AND p.crawl_job_id = @crawlJobId
                    JOIN crawl_jobs j ON j.id = p.crawl_job_id AND j.organization_id = @organizationId AND j.website_id = @websiteId
                ) AS s ON t.crawl_page_id = s.crawlPageId AND t.analysis_version = @analysisVersion
                WHEN MATCHED THEN UPDATE SET
                    organization_id = @organizationId, website_id = @websiteId, crawl_job_id = @crawlJobId,
                    content_hash = TRY_CONVERT(varbinary(32), s.contentHash, 2), language_code = s.languageCode, word_count = s.wordCount,
                    character_count = s.characterCount, paragraph_count = s.paragraphCount, heading_count = s.headingCount,
                    is_thin_content = s.isThin, is_duplicate_content = s.isDuplicate,
                    duplicate_group_hash = TRY_CONVERT(varbinary(32), s.duplicateGroupHash, 2), extraction_status = s.extractionStatus,
                    content_type = s.contentType, similarity_group_id = s.similarityGroupId, quality_score = s.qualityScore,
                    analyzed_at = @now, updated_at = @now
                WHEN NOT MATCHED THEN INSERT
                    (organization_id, website_id, crawl_job_id, crawl_page_id, analysis_version, content_hash, language_code, word_count, character_count,
                     paragraph_count, heading_count, is_thin_content, is_duplicate_content, duplicate_group_hash, extraction_status, content_type,
                     similarity_group_id, quality_score, analyzed_at, created_at, updated_at)
                    VALUES (@organizationId, @websiteId, @crawlJobId, s.crawlPageId, @analysisVersion, TRY_CONVERT(varbinary(32), s.contentHash, 2),
                     s.languageCode, s.wordCount, s.characterCount, s.paragraphCount, s.headingCount, s.isThin, s.isDuplicate,
                     TRY_CONVERT(varbinary(32), s.duplicateGroupHash, 2), s.extractionStatus, s.contentType, s.similarityGroupId, s.qualityScore,
                     @now, @now, @now);
                """, new { json, organizationId, websiteId, crawlJobId, analysisVersion, now }, ct);
        }
    }

    public Task<IReadOnlyList<ContentFindingDateRow>> ListFindingDatesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QueryAsync<ContentFindingDateRow>(
            """
            SELECT rule_code AS RuleCode, MIN(first_seen_at) AS FirstSeenAt, MAX(last_seen_at) AS LastSeenAt
            FROM seo_findings
            WHERE organization_id = @organizationId AND website_id = @websiteId AND rule_code LIKE N'CONTENT-%'
            GROUP BY rule_code
            ORDER BY rule_code
            """, new { organizationId, websiteId }, ct);

    // GAP-34: the shared on-page status query (same columns as before; CONTENT rule codes only).
    public Task<IReadOnlyList<OnPageRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QueryAsync<OnPageRuleStatusRow>(OnPageRuleStatusSql.ListRuleStatuses("f.rule_code LIKE N'CONTENT-%'"), new { organizationId, websiteId }, ct);

    public Task<int> SetRuleStatusAsync(Guid organizationId, Guid websiteId, string ruleCode, int status, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_findings
            SET status = @status, regressed_at = NULL, updated_at = SYSDATETIMEOFFSET()
            WHERE organization_id = @organizationId AND website_id = @websiteId AND rule_code = @ruleCode AND status IN (0, 2)
            """, new { organizationId, websiteId, ruleCode, status }, ct);
}
