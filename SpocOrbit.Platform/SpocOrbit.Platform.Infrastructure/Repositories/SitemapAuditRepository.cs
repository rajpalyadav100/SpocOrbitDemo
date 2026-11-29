using System.Text.Json;
using Dapper;
using Microsoft.Data.SqlClient;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Sitemap;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Sitemap;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// BE-ON-008: Dapper access for sitemap audits. Sitemap files and URLs reuse the V036 tables (unique per crawl job and URL hash / per sitemap and URL hash),
/// runs live in <c>seo_sitemap_runs</c> (V037) and issues in <c>seo_findings</c>. Crawl pages and page facts have no tenant column of their own, so every read is
/// joined to <c>crawl_jobs</c> and filtered by organization, website and audit; URL rows are always joined to their sitemap file and filtered by organization,
/// website and audit. All user input is a parameter; SQL text is constant (sort fields come from allow-lists). Nothing is deleted: re-processing an audit only
/// updates rows that already exist and inserts the missing ones.
/// </summary>
public sealed class SitemapAuditRepository : ISitemapAuditRepository
{
    private const int WriteChunk = 500;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly DapperDataAccess _db;
    public SitemapAuditRepository(DapperDataAccess db) => _db = db;

    // ---- run queue ----

    private sealed class EnqueueRow
    {
        public Guid Id { get; set; }
        public bool Created { get; set; }
    }

    public async Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, DateTimeOffset now, string ruleSetVersion,
        CancellationToken ct = default)
    {
        try
        {
            var row = await _db.QuerySingleOrDefaultAsync<EnqueueRow>(
                """
                DECLARE @existing UNIQUEIDENTIFIER = (
                    SELECT TOP (1) id FROM seo_sitemap_runs
                    WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId
                      AND status IN (N'Pending', N'Running'));
                IF @existing IS NOT NULL
                    SELECT @existing AS Id, CAST(0 AS BIT) AS Created;
                ELSE
                BEGIN
                    INSERT INTO seo_sitemap_runs (id, organization_id, website_id, crawl_job_id, rule_set_version, status, requested_at)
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

    public Task<SitemapWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<SitemapWorkItem>(
            """
            WITH next AS (
                SELECT TOP (1) id FROM seo_sitemap_runs WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE status = N'Pending' OR (status = N'Running' AND claimed_at <= @leaseCutoff)
                ORDER BY requested_at)
            UPDATE e SET status = N'Running', claimed_at = @now, started_at = COALESCE(e.started_at, @now)
            OUTPUT inserted.id AS Id, inserted.organization_id AS OrganizationId, inserted.website_id AS WebsiteId, inserted.crawl_job_id AS CrawlJobId
            FROM seo_sitemap_runs e JOIN next n ON n.id = e.id
            """, new { now, leaseCutoff }, ct);

    public Task UpdateProgressAsync(Guid runId, string phase, int sitemapCount, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_sitemap_runs
            SET phase = @phase, sitemap_count = @sitemapCount, claimed_at = @now
            WHERE id = @runId AND status = N'Running'
            """, new { runId, phase, sitemapCount, now }, ct);

    public Task CompleteAsync(Guid runId, string status, int sitemapCount, int issueCount, string resultsJson, DateTimeOffset completedAt, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_sitemap_runs
            SET status = @status, phase = NULL, sitemap_count = @sitemapCount, issue_count = @issueCount, results_json = @resultsJson, error_code = NULL,
                completed_at = @completedAt
            WHERE id = @runId AND status = N'Running'
            """, new { runId, status, sitemapCount, issueCount, resultsJson, completedAt }, ct);

    public Task FailAsync(Guid runId, string errorCode, DateTimeOffset completedAt, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_sitemap_runs
            SET status = N'Failed', error_code = @errorCode, completed_at = @completedAt
            WHERE id = @runId AND status IN (N'Pending', N'Running')
            """, new { runId, errorCode, completedAt }, ct);

    public Task<SitemapRunRow?> GetLatestCompletedAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<SitemapRunRow>(
            """
            SELECT TOP (1) id AS Id, crawl_job_id AS CrawlJobId, rule_set_version AS RuleSetVersion, status AS Status, phase AS Phase, issue_count AS IssueCount,
                   results_json AS ResultsJson, requested_at AS RequestedAt, started_at AS StartedAt, completed_at AS CompletedAt
            FROM seo_sitemap_runs
            WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId
              AND status IN (N'Completed', N'CompletedWithErrors')
            ORDER BY completed_at DESC, id
            """, new { organizationId, websiteId, crawlJobId }, ct);

    public Task<SitemapRunRow?> GetActiveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<SitemapRunRow>(
            """
            SELECT TOP (1) id AS Id, crawl_job_id AS CrawlJobId, rule_set_version AS RuleSetVersion, status AS Status, phase AS Phase,
                   requested_at AS RequestedAt, started_at AS StartedAt
            FROM seo_sitemap_runs
            WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId AND status IN (N'Pending', N'Running')
            ORDER BY requested_at DESC, id
            """, new { organizationId, websiteId, crawlJobId }, ct);

    // ---- processing ----

    public Task<IReadOnlyList<SitemapCrawlPage>> LoadCrawlPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, CancellationToken ct = default) =>
        _db.QueryAsync<SitemapCrawlPage>(
            """
            SELECT TOP (@max) p.id AS CrawlPageId, p.url AS Url, p.final_url AS FinalUrl, p.status AS CrawlStatus, p.status_code AS StatusCode, p.fetched_at AS FetchedAt,
                   pf.extraction_status AS ExtractionStatus, pf.canonical_url AS CanonicalUrl, pf.robots_meta AS RobotsMeta, pf.x_robots_tag AS XRobotsTag
            FROM crawl_pages p
            JOIN crawl_jobs j ON j.id = p.crawl_job_id
            LEFT JOIN SEO_PageFacts pf ON pf.crawl_page_id = p.id
            WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId
            ORDER BY p.url, p.id
            """, new { organizationId, websiteId, crawlJobId, max }, ct);

    public Task<Guid> UpsertAuditAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, SitemapAuditSave a, DateTimeOffset now, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<Guid>(
            """
            MERGE dbo.seo_sitemap_audits WITH (HOLDLOCK) AS t
            USING (SELECT @crawlJobId AS crawl_job_id, @urlHash AS h) AS s
                ON t.crawl_job_id = s.crawl_job_id AND t.sitemap_url_hash = s.h AND t.organization_id = @organizationId
            WHEN MATCHED THEN
                UPDATE SET parent_sitemap_audit_id = @parentId, sitemap_type = @type, audit_status = @auditStatus, validation_status = @validationStatus,
                    discovery_source = @discoverySource, http_status_code = @httpStatus, content_type = @contentType, response_bytes = @bytes,
                    sitemap_last_modified = @lastModified, discovered_url_count = @totalUrls, processed_url_count = @processedUrls, valid_url_count = @validUrls,
                    warning_url_count = @warningUrls, invalid_url_count = @invalidUrls, error_url_count = @errorUrls, error_code = @errorCode,
                    error_message = @errorMessage, started_at = @startedAt, completed_at = @completedAt, updated_at = @now
            WHEN NOT MATCHED THEN
                INSERT (id, organization_id, website_id, crawl_job_id, sitemap_url, sitemap_url_hash, parent_sitemap_audit_id, sitemap_type, audit_status,
                        validation_status, discovery_source, discovered_at, http_status_code, content_type, response_bytes, sitemap_last_modified,
                        discovered_url_count, processed_url_count, valid_url_count, warning_url_count, invalid_url_count, error_url_count, error_code,
                        error_message, started_at, completed_at, created_at, updated_at)
                VALUES (@id, @organizationId, @websiteId, @crawlJobId, @url, @urlHash, @parentId, @type, @auditStatus,
                        @validationStatus, @discoverySource, @discoveredAt, @httpStatus, @contentType, @bytes, @lastModified,
                        @totalUrls, @processedUrls, @validUrls, @warningUrls, @invalidUrls, @errorUrls, @errorCode,
                        @errorMessage, @startedAt, @completedAt, @now, @now)
            OUTPUT inserted.id;
            """,
            new
            {
                id = Guid.NewGuid(), organizationId, websiteId, crawlJobId, url = a.Url, urlHash = SitemapHash.Bytes(a.Url), parentId = a.ParentId, type = a.Type,
                auditStatus = a.AuditStatus, validationStatus = a.ValidationStatus, discoverySource = a.DiscoverySource, discoveredAt = a.DiscoveredAt,
                httpStatus = a.HttpStatus, contentType = a.ContentType, bytes = a.Bytes, lastModified = a.LastModified, totalUrls = a.TotalUrls,
                processedUrls = a.ProcessedUrls, validUrls = a.ValidUrls, warningUrls = a.WarningUrls, invalidUrls = a.InvalidUrls, errorUrls = a.ErrorUrls,
                errorCode = a.ErrorCode, errorMessage = a.ErrorMessage, startedAt = a.StartedAt, completedAt = a.CompletedAt, now
            }, ct);

    public async Task UpsertUrlsAsync(Guid organizationId, Guid websiteId, Guid sitemapAuditId, IReadOnlyList<SitemapUrlSave> rows, DateTimeOffset now,
        CancellationToken ct = default)
    {
        for (var i = 0; i < rows.Count; i += WriteChunk)
        {
            var json = JsonSerializer.Serialize(rows.Skip(i).Take(WriteChunk), Json);
            await _db.ExecuteAsync(
                """
                MERGE dbo.seo_sitemap_urls WITH (HOLDLOCK) AS t
                USING (
                    SELECT a.id AS sitemap_audit_id, a.website_id AS website_id, a.crawl_job_id AS crawl_job_id, j.sourceUrl, j.url, j.normalizedUrl,
                           TRY_CONVERT(binary(32), j.urlHash, 2) AS h, j.lastModRaw, j.lastModifiedAt, j.changeFrequency, j.priority, j.validationStatus,
                           j.crawlStatusCode, j.isValid, j.isIndexable, j.canonicalUrl, TRY_CONVERT(binary(32), j.canonicalHash, 2) AS canonicalHash,
                           j.canonicalMatch, j.isFoundInCrawl, j.lastCrawledAt, j.issueCount, j.message, j.checkedAt
                    FROM OPENJSON(@json) WITH (
                        sourceUrl nvarchar(max) '$.sourceUrl', url nvarchar(max) '$.url', normalizedUrl nvarchar(max) '$.normalizedUrl',
                        urlHash nvarchar(64) '$.urlHash', lastModRaw nvarchar(100) '$.lastModRaw', lastModifiedAt datetimeoffset '$.lastModifiedAt',
                        changeFrequency nvarchar(20) '$.changeFrequency', priority decimal(3,2) '$.priority', validationStatus nvarchar(30) '$.validationStatus',
                        crawlStatusCode int '$.crawlStatusCode', isValid bit '$.isValid', isIndexable bit '$.isIndexable', canonicalUrl nvarchar(max) '$.canonicalUrl',
                        canonicalHash nvarchar(64) '$.canonicalHash', canonicalMatch nvarchar(40) '$.canonicalMatch', isFoundInCrawl bit '$.isFoundInCrawl',
                        lastCrawledAt datetimeoffset '$.lastCrawledAt', issueCount int '$.issueCount', message nvarchar(1000) '$.message',
                        checkedAt datetimeoffset '$.checkedAt') j
                    JOIN dbo.seo_sitemap_audits a ON a.id = @sitemapAuditId AND a.organization_id = @organizationId AND a.website_id = @websiteId
                    WHERE TRY_CONVERT(binary(32), j.urlHash, 2) IS NOT NULL
                ) AS s
                    ON t.sitemap_audit_id = s.sitemap_audit_id AND t.loc_url_hash = s.h
                WHEN MATCHED THEN
                    UPDATE SET normalized_url = s.normalizedUrl, lastmod_raw = s.lastModRaw, last_modified_at = s.lastModifiedAt, change_frequency = s.changeFrequency,
                        priority = s.priority, validation_status = s.validationStatus, http_status_code = s.crawlStatusCode, is_valid = s.isValid,
                        is_indexable = s.isIndexable, canonical_url = s.canonicalUrl, canonical_url_hash = s.canonicalHash,
                        canonical_match_status = s.canonicalMatch, is_found_in_crawl = s.isFoundInCrawl, last_crawled_at = s.lastCrawledAt,
                        issue_count = s.issueCount, validation_error = s.message, checked_at = s.checkedAt, updated_at = @now
                WHEN NOT MATCHED THEN
                    INSERT (id, sitemap_audit_id, website_id, crawl_job_id, sitemap_source_url, loc_url, loc_url_hash, normalized_url, lastmod_raw, last_modified_at,
                            change_frequency, priority, validation_status, http_status_code, is_valid, is_indexable, canonical_url, canonical_url_hash,
                            canonical_match_status, is_found_in_crawl, last_crawled_at, issue_count, validation_error, checked_at, created_at, updated_at)
                    VALUES (NEWID(), s.sitemap_audit_id, s.website_id, s.crawl_job_id, s.sourceUrl, s.url, s.h, s.normalizedUrl, s.lastModRaw, s.lastModifiedAt,
                            s.changeFrequency, s.priority, s.validationStatus, s.crawlStatusCode, s.isValid, s.isIndexable, s.canonicalUrl, s.canonicalHash,
                            s.canonicalMatch, s.isFoundInCrawl, s.lastCrawledAt, s.issueCount, s.message, s.checkedAt, @now, @now);
                """, new { json, organizationId, websiteId, sitemapAuditId, now }, ct);
        }
    }

    // Same MERGE contract as LinksImagesRepository.UpsertFindingAsync (unique (website_id, fingerprint); Resolved recurs -> Open + regressed, Ignored stays
    // ignored). A recurring finding keeps the rule_version that first produced it.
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

    // ---- reads ----

    public Task<IReadOnlyList<SitemapFindingDateRow>> ListFindingDatesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QueryAsync<SitemapFindingDateRow>(
            """
            SELECT rule_code AS RuleCode, MIN(first_seen_at) AS FirstSeenAt, MAX(last_seen_at) AS LastSeenAt
            FROM seo_findings
            WHERE organization_id = @organizationId AND website_id = @websiteId AND rule_code LIKE N'SM-%'
            GROUP BY rule_code
            ORDER BY rule_code
            """, new { organizationId, websiteId }, ct);

    /// <summary>GAP-24: finding counts and the unified status of each SM rule on the website.</summary>
    public Task<IReadOnlyList<OnPageRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QueryAsync<OnPageRuleStatusRow>(OnPageRuleStatusSql.ListRuleStatuses("f.rule_code LIKE N'SM-%'"), new { organizationId, websiteId }, ct);

    public async Task<SitemapTotalsRow> GetTotalsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<SitemapTotalsRow>(
            """
            WITH u AS (
                SELECT x.validation_status AS vs, x.is_found_in_crawl AS found
                FROM dbo.seo_sitemap_urls x
                JOIN dbo.seo_sitemap_audits a ON a.id = x.sitemap_audit_id
                WHERE a.organization_id = @organizationId AND a.website_id = @websiteId AND a.crawl_job_id = @crawlJobId)
            SELECT
              (SELECT COUNT(*) FROM dbo.seo_sitemap_audits WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId) AS SitemapCount,
              (SELECT COUNT(*) FROM dbo.seo_sitemap_audits WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId AND sitemap_type = N'SitemapIndex') AS IndexCount,
              (SELECT COUNT(*) FROM dbo.seo_sitemap_audits WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId AND sitemap_type = N'UrlSet') AS FileCount,
              (SELECT COUNT(*) FROM u) AS TotalUrls,
              (SELECT COUNT(*) FROM u WHERE vs = N'Valid') AS ValidUrls,
              (SELECT COUNT(*) FROM u WHERE vs = N'Warning') AS WarningUrls,
              (SELECT COUNT(*) FROM u WHERE vs IN (N'Invalid', N'Error')) AS ErrorUrls,
              (SELECT COUNT(*) FROM u WHERE found = 1) AS MatchedUrls,
              (SELECT COUNT(*) FROM u WHERE found = 0) AS SitemapOnlyUrls
            """, new { organizationId, websiteId, crawlJobId }, ct) ?? new SitemapTotalsRow();

    private const string AuditColumns =
        """
        a.id AS Id, a.sitemap_url AS SitemapUrl, a.sitemap_type AS SitemapType, a.parent_sitemap_audit_id AS ParentSitemapId, p.sitemap_url AS ParentSitemapUrl,
        a.discovered_url_count AS TotalUrls, a.valid_url_count AS ValidUrls, a.warning_url_count AS WarningCount, a.invalid_url_count AS ErrorCount,
        a.validation_status AS ValidationStatus, a.audit_status AS ProcessingStatus, a.http_status_code AS HttpStatusCode, a.content_type AS ContentType,
        a.response_bytes AS FileSizeBytes, a.sitemap_last_modified AS LastModified, a.discovery_source AS DiscoverySource, a.discovered_at AS DiscoveredAt,
        a.completed_at AS ProcessedAt, a.error_message AS ErrorMessage
        """;

    private const string AuditFrom =
        """
        FROM dbo.seo_sitemap_audits a
        LEFT JOIN dbo.seo_sitemap_audits p ON p.id = a.parent_sitemap_audit_id
        WHERE a.organization_id = @organizationId AND a.website_id = @websiteId AND a.crawl_job_id = @crawlJobId
        """;

    public async Task<PagedResult<SitemapAuditRow>> ListAuditsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, SitemapListFilter filter, int offset, int take,
        CancellationToken ct = default)
    {
        const string whereSql =
            """
              AND (@search IS NULL OR a.sitemap_url LIKE @search ESCAPE N'\')
              AND (@type IS NULL OR a.sitemap_type = @type)
              AND (@status IS NULL OR a.validation_status = @status)
              AND (@discovery IS NULL OR a.discovery_source = @discovery)
            """;
        object Params() => new
        {
            organizationId, websiteId, crawlJobId, search = Like(filter.Search), type = ParseType(filter.Type), status = ParseValue(filter.Status),
            discovery = ParseValue(filter.Discovery), offset, take
        };

        var total = await _db.QuerySingleOrDefaultAsync<int>($"SELECT COUNT(*) {AuditFrom} {whereSql}", Params(), ct);
        var rows = await _db.QueryAsync<SitemapAuditRow>(
            $"SELECT {AuditColumns} {AuditFrom} {whereSql} ORDER BY {AuditOrder(filter)} OFFSET @offset ROWS FETCH NEXT @take ROWS ONLY", Params(), ct);
        return new PagedResult<SitemapAuditRow>(rows, offset / Math.Max(1, take) + 1, take, total);
    }

    private static string AuditOrder(SitemapListFilter f)
    {
        var dir = f.Descending ? "DESC" : "ASC";
        var key = f.SortBy?.ToLowerInvariant() switch
        {
            "url" => "a.sitemap_url",
            "type" => "a.sitemap_type",
            "urlcount" => "a.discovered_url_count",
            "status" => "a.validation_status",
            "lastmodified" => "a.sitemap_last_modified",
            "size" => "a.response_bytes",
            _ => null
        };
        // Default: top-level sitemaps first, then nested ones, so an index precedes its children.
        return key is null
            ? $"CASE WHEN a.parent_sitemap_audit_id IS NULL THEN 0 ELSE 1 END {dir}, a.sitemap_url, a.id"
            : $"{key} {dir}, a.id";
    }

    public Task<SitemapAuditRow?> GetAuditAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid sitemapId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<SitemapAuditRow>(
            $"SELECT {AuditColumns} {AuditFrom} AND a.id = @sitemapId", new { organizationId, websiteId, crawlJobId, sitemapId }, ct);

    public Task SaveSourceAsync(Guid organizationId, Guid websiteId, Guid sitemapAuditId, string content, bool truncated, DateTimeOffset now,
        CancellationToken ct = default) =>
        // Design gap 7: one row per sitemap file; a re-run of the analysis replaces it.
        _db.ExecuteAsync(
            """
            MERGE dbo.seo_sitemap_sources WITH (HOLDLOCK) AS t
            USING (SELECT @sitemapAuditId AS sitemap_audit_id) AS s ON t.sitemap_audit_id = s.sitemap_audit_id
            WHEN MATCHED AND t.organization_id = @organizationId AND t.website_id = @websiteId THEN
                UPDATE SET content = @content, stored_chars = LEN(@content), truncated = @truncated, updated_at = @now
            WHEN NOT MATCHED THEN
                INSERT (organization_id, website_id, sitemap_audit_id, content, stored_chars, truncated, created_at, updated_at)
                VALUES (@organizationId, @websiteId, @sitemapAuditId, @content, LEN(@content), @truncated, @now, @now);
            """,
            new { organizationId, websiteId, sitemapAuditId, content = new DbString { Value = content, IsAnsi = false, Length = -1 }, truncated, now }, ct);

    public Task<SitemapSourceRow?> GetSourceAsync(Guid organizationId, Guid websiteId, Guid sitemapAuditId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<SitemapSourceRow>(
            """
            SELECT content AS Content, stored_chars AS StoredChars, truncated AS Truncated
            FROM dbo.seo_sitemap_sources
            WHERE organization_id = @organizationId AND website_id = @websiteId AND sitemap_audit_id = @sitemapAuditId
            """,
            new { organizationId, websiteId, sitemapAuditId }, ct);

    public async Task<PagedResult<SitemapUrlRow>> ListUrlsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid sitemapId, SitemapUrlFilter filter, int offset,
        int take, CancellationToken ct = default)
    {
        const string fromSql =
            """
            FROM dbo.seo_sitemap_urls u
            JOIN dbo.seo_sitemap_audits a ON a.id = u.sitemap_audit_id
            WHERE a.organization_id = @organizationId AND a.website_id = @websiteId AND a.crawl_job_id = @crawlJobId AND a.id = @sitemapId
              AND (@search IS NULL OR u.loc_url LIKE @search ESCAPE N'\')
              AND (@status IS NULL OR u.validation_status = @status)
              AND (@indexability IS NULL OR (@indexability = 1 AND u.is_indexable = 1) OR (@indexability = 0 AND u.is_indexable = 0)
                   OR (@indexability = -1 AND u.is_indexable IS NULL))
              AND (@canonical IS NULL OR u.canonical_match_status = @canonical)
              AND (@foundInCrawl IS NULL OR u.is_found_in_crawl = @foundInCrawl)
            """;
        const string columns =
            """
            u.id AS Id, u.sitemap_audit_id AS SitemapId, u.loc_url AS Url, u.normalized_url AS NormalizedUrl, u.validation_status AS ValidationStatus,
            CASE WHEN u.is_indexable = 1 THEN N'Indexable' WHEN u.is_indexable = 0 THEN N'Noindex' ELSE N'Unknown' END AS IndexabilityStatus,
            u.canonical_url AS CanonicalUrl, u.canonical_match_status AS CanonicalMatchStatus, u.http_status_code AS CrawlStatusCode,
            u.is_found_in_crawl AS IsFoundInCrawl, u.last_crawled_at AS LastCrawledAt, u.issue_count AS IssueCount, u.validation_error AS ValidationMessage,
            u.last_modified_at AS LastModified, u.change_frequency AS ChangeFrequency, u.priority AS Priority
            """;
        object Params() => new
        {
            organizationId, websiteId, crawlJobId, sitemapId, search = Like(filter.Search), status = ParseValue(filter.Status),
            indexability = ParseIndexability(filter.Indexability), canonical = ParseValue(filter.CanonicalStatus), foundInCrawl = filter.FoundInCrawl, offset, take
        };

        var total = await _db.QuerySingleOrDefaultAsync<int>($"SELECT COUNT(*) {fromSql}", Params(), ct);
        var rows = await _db.QueryAsync<SitemapUrlRow>(
            $"SELECT {columns} {fromSql} ORDER BY {UrlOrder(filter)} OFFSET @offset ROWS FETCH NEXT @take ROWS ONLY", Params(), ct);
        return new PagedResult<SitemapUrlRow>(rows, offset / Math.Max(1, take) + 1, take, total);
    }

    private static string UrlOrder(SitemapUrlFilter f)
    {
        var dir = f.Descending ? "DESC" : "ASC";
        var key = f.SortBy?.ToLowerInvariant() switch
        {
            "status" => "u.validation_status",
            "crawlstatus" => "u.http_status_code",
            "issues" => "u.issue_count",
            "lastcrawled" => "u.last_crawled_at",
            _ => "u.loc_url"
        };
        return $"{key} {dir}, u.id";
    }

    // ---- filter parsing (values are validated before they get here; unknown values simply do not filter) ----

    private static string? Like(string? search) =>
        string.IsNullOrWhiteSpace(search)
            ? null
            : "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[") + "%";

    private static string? ParseValue(string? v) =>
        string.IsNullOrWhiteSpace(v) || v.Equals("All", StringComparison.OrdinalIgnoreCase) ? null : v.Trim();

    /// <summary>"Sitemap" is the API name of the stored "UrlSet" type.</summary>
    private static string? ParseType(string? v) =>
        v?.Trim().ToLowerInvariant() switch { "sitemap" => "UrlSet", "sitemapindex" => "SitemapIndex", _ => null };

    private static int? ParseIndexability(string? v) =>
        v?.Trim().ToLowerInvariant() switch { "indexable" => 1, "noindex" => 0, "unknown" => -1, _ => null };
}
