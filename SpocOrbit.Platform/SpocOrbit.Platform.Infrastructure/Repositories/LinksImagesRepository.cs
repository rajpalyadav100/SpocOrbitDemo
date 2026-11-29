using System.Text.Json;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Data.SqlClient;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.LinksImages;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Links;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// DG-ON-007: Dapper access for Link and Image analysis. Crawl pages and page facts have no tenant column of their own, so every read is joined to
/// <c>crawl_jobs</c> and filtered by organization, website and audit; link and image rows, runs and findings filter <c>organization_id</c> directly.
/// All user input is a parameter; SQL text is constant (sort fields come from allow-lists). Nothing is deleted: re-processing an audit only inserts
/// occurrences that do not exist yet (unique per crawl job and occurrence hash) and updates validation results of unchecked rows.
/// </summary>
public sealed class LinksImagesRepository : ILinksImagesRepository
{
    private const int WriteChunk = 500;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly DapperDataAccess _db;
    public LinksImagesRepository(DapperDataAccess db) => _db = db;

    public Task<int> CountPagesWithFactsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT COUNT(*)
            FROM SEO_PageFacts pf
            JOIN crawl_pages p ON p.id = pf.crawl_page_id
            JOIN crawl_jobs j ON j.id = p.crawl_job_id
            WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId AND pf.extraction_status = 1
            """, new { organizationId, websiteId, crawlJobId }, ct);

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
                    SELECT TOP (1) id FROM seo_link_image_runs
                    WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId
                      AND status IN (N'Pending', N'Running'));
                IF @existing IS NOT NULL
                    SELECT @existing AS Id, CAST(0 AS BIT) AS Created;
                ELSE
                BEGIN
                    INSERT INTO seo_link_image_runs (id, organization_id, website_id, crawl_job_id, rule_set_version, status, requested_at)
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

    public Task<LinksImagesWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<LinksImagesWorkItem>(
            """
            WITH next AS (
                SELECT TOP (1) id FROM seo_link_image_runs WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE status = N'Pending' OR (status = N'Running' AND claimed_at <= @leaseCutoff)
                ORDER BY requested_at)
            UPDATE e SET status = N'Running', claimed_at = @now, started_at = COALESCE(e.started_at, @now)
            OUTPUT inserted.id AS Id, inserted.organization_id AS OrganizationId, inserted.website_id AS WebsiteId, inserted.crawl_job_id AS CrawlJobId
            FROM seo_link_image_runs e JOIN next n ON n.id = e.id
            """, new { now, leaseCutoff }, ct);

    public Task UpdateProgressAsync(Guid runId, string phase, int linksTotal, int linksChecked, int imagesTotal, int imagesChecked, DateTimeOffset now,
        CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_link_image_runs
            SET phase = @phase, links_total = @linksTotal, links_checked = @linksChecked, images_total = @imagesTotal, images_checked = @imagesChecked,
                claimed_at = @now
            WHERE id = @runId AND status = N'Running'
            """, new { runId, phase, linksTotal, linksChecked, imagesTotal, imagesChecked, now }, ct);

    public Task CompleteAsync(Guid runId, string status, int issueCount, string resultsJson, DateTimeOffset completedAt, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_link_image_runs
            SET status = @status, phase = NULL, issue_count = @issueCount, results_json = @resultsJson, error_code = NULL, completed_at = @completedAt
            WHERE id = @runId AND status = N'Running'
            """, new { runId, status, issueCount, resultsJson, completedAt }, ct);

    public Task FailAsync(Guid runId, string errorCode, DateTimeOffset completedAt, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_link_image_runs
            SET status = N'Failed', error_code = @errorCode, completed_at = @completedAt
            WHERE id = @runId AND status IN (N'Pending', N'Running')
            """, new { runId, errorCode, completedAt }, ct);

    private const string RunColumns =
        """
        id AS Id, crawl_job_id AS CrawlJobId, rule_set_version AS RuleSetVersion, status AS Status, phase AS Phase, issue_count AS IssueCount,
        results_json AS ResultsJson, requested_at AS RequestedAt, started_at AS StartedAt, completed_at AS CompletedAt
        """;

    public Task<LinksImagesRunRow?> GetLatestCompletedAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<LinksImagesRunRow>(
            $"""
             SELECT TOP (1) {RunColumns}
             FROM seo_link_image_runs
             WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId
               AND status IN (N'Completed', N'CompletedWithErrors')
             ORDER BY completed_at DESC, id
             """, new { organizationId, websiteId, crawlJobId }, ct);

    public Task<LinksImagesRunRow?> GetActiveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<LinksImagesRunRow>(
            """
            SELECT TOP (1) id AS Id, crawl_job_id AS CrawlJobId, rule_set_version AS RuleSetVersion, status AS Status, phase AS Phase,
                   requested_at AS RequestedAt, started_at AS StartedAt
            FROM seo_link_image_runs
            WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId AND status IN (N'Pending', N'Running')
            ORDER BY requested_at DESC, id
            """, new { organizationId, websiteId, crawlJobId }, ct);

    public Task<IReadOnlyList<LinksImagesRunRow>> ListLatestPerAuditAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default) =>
        _db.QueryAsync<LinksImagesRunRow>(
            $"""
             WITH ranked AS (
                 SELECT *, ROW_NUMBER() OVER (PARTITION BY crawl_job_id ORDER BY completed_at DESC, id) AS rn
                 FROM seo_link_image_runs
                 WHERE organization_id = @organizationId AND website_id = @websiteId AND status IN (N'Completed', N'CompletedWithErrors'))
             SELECT TOP (@take) {RunColumns}
             FROM ranked
             WHERE rn = 1
             ORDER BY completed_at DESC, id
             """, new { organizationId, websiteId, take }, ct);

    // ---- extraction and validation ----

    public Task<IReadOnlyList<LinkPage>> LoadPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, CancellationToken ct = default) =>
        _db.QueryAsync<LinkPage>(
            """
            SELECT TOP (@max) p.id AS CrawlPageId, p.url AS Url, p.final_url AS FinalUrl, p.status AS CrawlStatus, p.status_code AS StatusCode,
                   p.discovery_source AS DiscoverySource, p.redirect_chain_json AS RedirectChainJson, p.fetched_at AS FetchedAt,
                   pf.extraction_status AS ExtractionStatus, pf.canonical_url AS CanonicalUrl
            FROM crawl_pages p
            JOIN crawl_jobs j ON j.id = p.crawl_job_id
            LEFT JOIN SEO_PageFacts pf ON pf.crawl_page_id = p.id
            WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId
            ORDER BY p.url, p.id
            """, new { organizationId, websiteId, crawlJobId, max }, ct);

    public Task<IReadOnlyList<LinksImagesFactsRow>> LoadFactsBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid? afterPageId, int take,
        CancellationToken ct = default) =>
        _db.QueryAsync<LinksImagesFactsRow>(
            """
            SELECT TOP (@take) p.id AS CrawlPageId, p.url AS Url, pf.links_json AS LinksJson, pf.images_json AS ImagesJson
            FROM SEO_PageFacts pf
            JOIN crawl_pages p ON p.id = pf.crawl_page_id
            JOIN crawl_jobs j ON j.id = p.crawl_job_id
            WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId AND pf.extraction_status = 1
              AND (@afterPageId IS NULL OR p.id > @afterPageId)
            ORDER BY p.id
            """, new { organizationId, websiteId, crawlJobId, afterPageId, take }, ct);

    public async Task InsertLinksAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<LinksImagesLinkInsert> rows, DateTimeOffset now,
        CancellationToken ct = default)
    {
        for (var i = 0; i < rows.Count; i += WriteChunk)
        {
            var json = JsonSerializer.Serialize(rows.Skip(i).Take(WriteChunk), Json);
            await _db.ExecuteAsync(
                """
                INSERT INTO dbo.seo_page_links
                    (organization_id, website_id, crawl_job_id, crawl_page_id, target_url, normalized_target_url, target_crawl_page_id, link_type, anchor_text,
                     rel_value, is_nofollow, check_status, http_status_code, final_url, redirect_hop_count, is_broken, checked_at, occurrence_hash, extracted_at)
                SELECT @organizationId, @websiteId, @crawlJobId, s.crawlPageId, s.targetUrl, s.normalizedTarget, s.targetPageId, s.linkType, s.anchorText,
                       s.relValue, ISNULL(s.isNofollow, 0), s.checkStatus, s.httpStatus, s.finalUrl, s.hops, s.isBroken, s.checkedAt, o.h, @now
                FROM OPENJSON(@json) WITH (
                    crawlPageId uniqueidentifier '$.crawlPageId', targetUrl nvarchar(max) '$.targetUrl', normalizedTarget nvarchar(max) '$.normalizedTarget',
                    targetPageId uniqueidentifier '$.targetPageId', linkType tinyint '$.linkType', anchorText nvarchar(2000) '$.anchorText',
                    relValue nvarchar(500) '$.relValue', isNofollow bit '$.isNofollow', checkStatus tinyint '$.checkStatus', httpStatus int '$.httpStatus',
                    finalUrl nvarchar(max) '$.finalUrl', hops int '$.hops', isBroken bit '$.isBroken', checkedAt datetimeoffset '$.checkedAt',
                    occurrenceHash nvarchar(64) '$.occurrenceHash') s
                CROSS APPLY (SELECT TRY_CONVERT(binary(32), s.occurrenceHash, 2) AS h) o
                JOIN crawl_pages p ON p.id = s.crawlPageId AND p.crawl_job_id = @crawlJobId
                JOIN crawl_jobs j ON j.id = p.crawl_job_id AND j.organization_id = @organizationId AND j.website_id = @websiteId
                WHERE o.h IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM dbo.seo_page_links x WHERE x.crawl_job_id = @crawlJobId AND x.occurrence_hash = o.h)
                """, new { json, organizationId, websiteId, crawlJobId, now }, ct);
        }
    }

    public async Task InsertImagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<LinksImagesImageInsert> rows, DateTimeOffset now,
        CancellationToken ct = default)
    {
        for (var i = 0; i < rows.Count; i += WriteChunk)
        {
            var json = JsonSerializer.Serialize(rows.Skip(i).Take(WriteChunk), Json);
            await _db.ExecuteAsync(
                """
                INSERT INTO dbo.seo_page_images
                    (organization_id, website_id, crawl_job_id, crawl_page_id, image_url, normalized_image_url, alt_text, is_decorative_candidate,
                     width_attribute, height_attribute, loading_attribute, occurrence_hash, extracted_at)
                SELECT @organizationId, @websiteId, @crawlJobId, s.crawlPageId, s.imageUrl, s.normalizedUrl, s.altText, ISNULL(s.isDecorative, 0),
                       s.width, s.height, s.loading, o.h, @now
                FROM OPENJSON(@json) WITH (
                    crawlPageId uniqueidentifier '$.crawlPageId', imageUrl nvarchar(max) '$.imageUrl', normalizedUrl nvarchar(max) '$.normalizedUrl',
                    altText nvarchar(2000) '$.altText', isDecorative bit '$.isDecorative', width int '$.width', height int '$.height',
                    loading nvarchar(50) '$.loading', occurrenceHash nvarchar(64) '$.occurrenceHash') s
                CROSS APPLY (SELECT TRY_CONVERT(binary(32), s.occurrenceHash, 2) AS h) o
                JOIN crawl_pages p ON p.id = s.crawlPageId AND p.crawl_job_id = @crawlJobId
                JOIN crawl_jobs j ON j.id = p.crawl_job_id AND j.organization_id = @organizationId AND j.website_id = @websiteId
                WHERE o.h IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM dbo.seo_page_images x WHERE x.crawl_job_id = @crawlJobId AND x.occurrence_hash = o.h)
                """, new { json, organizationId, websiteId, crawlJobId, now }, ct);
        }
    }

    public Task<IReadOnlyList<string>> ListUncheckedLinkTargetsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int take, CancellationToken ct = default) =>
        _db.QueryAsync<string>(
            """
            SELECT TOP (@take) MIN(normalized_target_url) AS Url
            FROM dbo.seo_page_links
            WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId
              AND link_type = 1 AND check_status = 0 AND normalized_target_url IS NOT NULL
            GROUP BY normalized_target_url_hash
            ORDER BY normalized_target_url_hash
            """, new { organizationId, websiteId, crawlJobId, take }, ct);

    public Task<IReadOnlyList<string>> ListUncheckedExternalLinkTargetsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int take, CancellationToken ct = default) =>
        _db.QueryAsync<string>(
            """
            SELECT TOP (@take) MIN(normalized_target_url) AS Url
            FROM dbo.seo_page_links
            WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId
              AND link_type = 2 AND check_status = 0 AND normalized_target_url IS NOT NULL
            GROUP BY normalized_target_url_hash
            ORDER BY normalized_target_url_hash
            """, new { organizationId, websiteId, crawlJobId, take }, ct);

    public Task SaveExternalLinkChecksAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<LinksImagesLinkCheckSave> results, CancellationToken ct = default) =>
        results.Count == 0
            ? Task.CompletedTask
            : _db.ExecuteAsync(
                """
                UPDATE l SET check_status = s.checkStatus, http_status_code = s.httpStatus, final_url = s.finalUrl, redirect_hop_count = s.hops,
                             is_broken = s.isBroken, checked_at = s.checkedAt, check_error = s.error
                FROM dbo.seo_page_links l
                JOIN OPENJSON(@json) WITH (
                    normalizedTarget nvarchar(max) '$.normalizedTarget', checkStatus tinyint '$.checkStatus', httpStatus int '$.httpStatus',
                    finalUrl nvarchar(max) '$.finalUrl', hops int '$.hops', isBroken bit '$.isBroken', error nvarchar(2000) '$.error',
                    checkedAt datetimeoffset '$.checkedAt') s
                  ON l.normalized_target_url_hash = CAST(HASHBYTES('SHA2_256', s.normalizedTarget) AS BINARY(32))
                WHERE l.organization_id = @organizationId AND l.website_id = @websiteId AND l.crawl_job_id = @crawlJobId
                  AND l.link_type = 2 AND l.check_status = 0
                """, new { json = JsonSerializer.Serialize(results, Json), organizationId, websiteId, crawlJobId }, ct);

    public Task<IReadOnlyList<string>> ListUncheckedImageUrlsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int take, CancellationToken ct = default) =>
        _db.QueryAsync<string>(
            """
            SELECT TOP (@take) MIN(normalized_image_url) AS Url
            FROM dbo.seo_page_images
            WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId
              AND image_status = 0 AND normalized_image_url IS NOT NULL
            GROUP BY normalized_image_url_hash
            ORDER BY normalized_image_url_hash
            """, new { organizationId, websiteId, crawlJobId, take }, ct);

    public Task SaveLinkChecksAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<LinksImagesLinkCheckSave> results, CancellationToken ct = default) =>
        results.Count == 0
            ? Task.CompletedTask
            : _db.ExecuteAsync(
                """
                UPDATE l SET check_status = s.checkStatus, http_status_code = s.httpStatus, final_url = s.finalUrl, redirect_hop_count = s.hops,
                             is_broken = s.isBroken, checked_at = s.checkedAt, check_error = s.error
                FROM dbo.seo_page_links l
                JOIN OPENJSON(@json) WITH (
                    normalizedTarget nvarchar(max) '$.normalizedTarget', checkStatus tinyint '$.checkStatus', httpStatus int '$.httpStatus',
                    finalUrl nvarchar(max) '$.finalUrl', hops int '$.hops', isBroken bit '$.isBroken', error nvarchar(2000) '$.error',
                    checkedAt datetimeoffset '$.checkedAt') s
                  ON l.normalized_target_url_hash = CAST(HASHBYTES('SHA2_256', s.normalizedTarget) AS BINARY(32))
                WHERE l.organization_id = @organizationId AND l.website_id = @websiteId AND l.crawl_job_id = @crawlJobId
                  AND l.link_type = 1 AND l.check_status = 0
                """, new { json = JsonSerializer.Serialize(results, Json), organizationId, websiteId, crawlJobId }, ct);

    public Task SaveImageChecksAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<LinksImagesImageCheckSave> results, CancellationToken ct = default) =>
        results.Count == 0
            ? Task.CompletedTask
            : _db.ExecuteAsync(
                """
                UPDATE i SET image_status = s.status, http_status_code = s.httpStatus, content_type = s.contentType, format_name = s.fmt,
                             file_size_bytes = s.bytes, checked_at = s.checkedAt, check_error = s.error,
                             natural_width = s.naturalWidth, natural_height = s.naturalHeight
                FROM dbo.seo_page_images i
                JOIN OPENJSON(@json) WITH (
                    normalizedUrl nvarchar(max) '$.normalizedUrl', status tinyint '$.status', httpStatus int '$.httpStatus',
                    contentType nvarchar(200) '$.contentType', fmt nvarchar(50) '$.format', bytes bigint '$.bytes', error nvarchar(2000) '$.error',
                    checkedAt datetimeoffset '$.checkedAt', naturalWidth int '$.naturalWidth', naturalHeight int '$.naturalHeight') s
                  ON i.normalized_image_url_hash = CAST(HASHBYTES('SHA2_256', s.normalizedUrl) AS BINARY(32))
                WHERE i.organization_id = @organizationId AND i.website_id = @websiteId AND i.crawl_job_id = @crawlJobId AND i.image_status = 0
                """, new { json = JsonSerializer.Serialize(results, Json), organizationId, websiteId, crawlJobId }, ct);

    private sealed class ProgressRow
    {
        public int LinksTotal { get; set; }
        public int LinksChecked { get; set; }
        public int ImagesTotal { get; set; }
        public int ImagesChecked { get; set; }
    }

    public async Task<(int LinksTotal, int LinksChecked, int ImagesTotal, int ImagesChecked)> CountProgressAsync(Guid organizationId, Guid websiteId,
        Guid crawlJobId, CancellationToken ct = default)
    {
        var r = await _db.QuerySingleOrDefaultAsync<ProgressRow>(
            """
            SELECT
              (SELECT COUNT(*) FROM dbo.seo_page_links WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId AND link_type = 1) AS LinksTotal,
              (SELECT COUNT(*) FROM dbo.seo_page_links WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId AND link_type = 1 AND check_status <> 0) AS LinksChecked,
              (SELECT COUNT(*) FROM dbo.seo_page_images WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId) AS ImagesTotal,
              (SELECT COUNT(*) FROM dbo.seo_page_images WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId AND image_status <> 0) AS ImagesChecked
            """, new { organizationId, websiteId, crawlJobId }, ct);
        return r is null ? (0, 0, 0, 0) : (r.LinksTotal, r.LinksChecked, r.ImagesTotal, r.ImagesChecked);
    }

    // ---- evaluation ----

    public Task<IReadOnlyList<LinkRecord>> LoadLinksAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, CancellationToken ct = default) =>
        _db.QueryAsync<LinkRecord>(
            """
            SELECT TOP (@max) l.id AS Id, l.crawl_page_id AS SourcePageId, sp.url AS SourceUrl, l.target_url AS TargetUrl,
                   l.normalized_target_url AS NormalizedTarget, l.target_crawl_page_id AS TargetPageId, l.link_type AS LinkType, l.anchor_text AS Anchor,
                   l.is_nofollow AS Nofollow, l.check_status AS CheckStatus, l.http_status_code AS HttpStatus, l.final_url AS FinalUrl,
                   l.redirect_hop_count AS Hops, l.is_broken AS IsBroken
            FROM dbo.seo_page_links l
            JOIN dbo.crawl_pages sp ON sp.id = l.crawl_page_id
            WHERE l.organization_id = @organizationId AND l.website_id = @websiteId AND l.crawl_job_id = @crawlJobId
            ORDER BY sp.url, l.id
            """, new { organizationId, websiteId, crawlJobId, max }, ct);

    public Task<IReadOnlyList<ImageRecord>> LoadImagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, CancellationToken ct = default) =>
        _db.QueryAsync<ImageRecord>(
            """
            SELECT TOP (@max) i.id AS Id, i.crawl_page_id AS PageId, sp.url AS PageUrl, i.image_url AS ImageUrl, i.alt_text AS AltText,
                   i.is_decorative_candidate AS IsDecorativeCandidate, i.width_attribute AS WidthAttribute, i.height_attribute AS HeightAttribute,
                   i.natural_width AS NaturalWidth, i.natural_height AS NaturalHeight, i.file_size_bytes AS FileSizeBytes, i.content_type AS ContentType,
                   i.image_status AS Status, i.http_status_code AS HttpStatus
            FROM dbo.seo_page_images i
            JOIN dbo.crawl_pages sp ON sp.id = i.crawl_page_id
            WHERE i.organization_id = @organizationId AND i.website_id = @websiteId AND i.crawl_job_id = @crawlJobId
            ORDER BY sp.url, i.id
            """, new { organizationId, websiteId, crawlJobId, max }, ct);

    // Same MERGE contract as ContentAnalysisRepository.UpsertFindingAsync (unique (website_id, fingerprint); Resolved recurs -> Open + regressed,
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

    public Task<IReadOnlyList<LinksImagesFindingDateRow>> ListFindingDatesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QueryAsync<LinksImagesFindingDateRow>(
            """
            SELECT rule_code AS RuleCode, MIN(first_seen_at) AS FirstSeenAt, MAX(last_seen_at) AS LastSeenAt
            FROM seo_findings
            WHERE organization_id = @organizationId AND website_id = @websiteId AND (rule_code LIKE N'LINK-%' OR rule_code LIKE N'IMG-%')
            GROUP BY rule_code
            ORDER BY rule_code
            """, new { organizationId, websiteId }, ct);

    public Task<IReadOnlyList<LinksImagesRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QueryAsync<LinksImagesRuleStatusRow>(
            """
            SELECT rule_code AS RuleCode,
                   SUM(CASE WHEN status = 0 THEN 1 ELSE 0 END) AS OpenCount,
                   SUM(CASE WHEN status = 1 THEN 1 ELSE 0 END) AS ResolvedCount,
                   SUM(CASE WHEN status = 2 THEN 1 ELSE 0 END) AS IgnoredCount,
                   -- GAP-18: the unified status shared by every lifecycle issue of the rule (null when they differ or none exists yet).
                   (SELECT CASE WHEN MIN(s.review_status) = MAX(s.review_status) THEN MIN(s.review_status) END
                    FROM seo_issue_lifecycle_state s
                    WHERE s.organization_id = @organizationId AND s.website_id = @websiteId AND s.rule_code = f.rule_code) AS ReviewStatus
            FROM seo_findings f
            WHERE organization_id = @organizationId AND website_id = @websiteId AND (rule_code LIKE N'LINK-%' OR rule_code LIKE N'IMG-%')
            GROUP BY rule_code
            ORDER BY rule_code
            """, new { organizationId, websiteId }, ct);

    public Task<int> SetRuleStatusAsync(Guid organizationId, Guid websiteId, string ruleCode, int status, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE seo_findings
            SET status = @status, regressed_at = NULL, updated_at = SYSDATETIMEOFFSET()
            WHERE organization_id = @organizationId AND website_id = @websiteId AND rule_code = @ruleCode AND status IN (0, 2)
            """, new { organizationId, websiteId, ruleCode, status }, ct);

    // ---- listings ----

    private const string LinkColumns =
        """
        l.id AS Id, l.crawl_page_id AS SourcePageId, sp.url AS SourceUrl, l.target_url AS TargetUrl, l.normalized_target_url AS NormalizedTargetUrl,
        l.target_crawl_page_id AS TargetPageId, l.link_type AS LinkType, l.anchor_text AS AnchorText, l.rel_value AS Rel, l.is_nofollow AS IsNofollow,
        l.http_status_code AS HttpStatusCode, l.final_url AS FinalUrl, l.redirect_hop_count AS RedirectHopCount, l.check_status AS CheckStatus,
        l.is_broken AS IsBroken, l.checked_at AS CheckedAt,
        (SELECT COUNT(*) FROM dbo.seo_page_links i WHERE i.crawl_job_id = l.crawl_job_id AND i.target_crawl_page_id = l.target_crawl_page_id
            AND i.link_type = 1 AND i.crawl_page_id <> l.target_crawl_page_id) AS IncomingLinkCount,
        (SELECT COUNT(*) FROM dbo.seo_page_links o WHERE o.crawl_job_id = l.crawl_job_id AND o.crawl_page_id = l.crawl_page_id AND o.link_type = 1) AS OutgoingLinkCount
        """;

    private const string LinkFrom =
        """
        FROM dbo.seo_page_links l
        JOIN dbo.crawl_pages sp ON sp.id = l.crawl_page_id
        WHERE l.organization_id = @organizationId AND l.website_id = @websiteId AND l.crawl_job_id = @crawlJobId
          AND (@search IS NULL OR sp.url LIKE @search ESCAPE N'\' OR l.target_url LIKE @search ESCAPE N'\' OR l.anchor_text LIKE @search ESCAPE N'\')
          AND (@linkType IS NULL OR l.link_type = @linkType)
          AND (@notChecked = 0 OR l.check_status = 0)
          AND (@statusMin IS NULL OR (l.http_status_code >= @statusMin AND l.http_status_code <= @statusMax))
          AND (@redirecting IS NULL OR (@redirecting = 1 AND l.redirect_hop_count > 0) OR (@redirecting = 0 AND ISNULL(l.redirect_hop_count, 0) = 0))
        """;

    private static DynamicParameters LinkParams(Guid organizationId, Guid websiteId, Guid crawlJobId, LinksImagesLinkFilter f)
    {
        var (min, max, notChecked) = ParseStatus(f.Status);
        return new DynamicParameters(new
        {
            organizationId, websiteId, crawlJobId, search = Like(f.Search), linkType = ParseLinkType(f.LinkType), notChecked = notChecked ? 1 : 0,
            statusMin = min, statusMax = max, redirecting = f.Redirecting
        });
    }

    public async Task<PagedResult<LinksImagesLinkRow>> ListLinksAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, LinksImagesLinkFilter filter, int offset,
        int take, CancellationToken ct = default)
    {
        var total = await _db.QuerySingleOrDefaultAsync<int>($"SELECT COUNT(*) {LinkFrom}", LinkParams(organizationId, websiteId, crawlJobId, filter), ct);
        var p = LinkParams(organizationId, websiteId, crawlJobId, filter);
        p.Add("offset", offset);
        p.Add("take", take);
        var rows = await _db.QueryAsync<LinksImagesLinkRow>(
            $"SELECT {LinkColumns} {LinkFrom} ORDER BY {LinkOrder(filter)} OFFSET @offset ROWS FETCH NEXT @take ROWS ONLY", p, ct);
        return new PagedResult<LinksImagesLinkRow>(rows, offset / Math.Max(1, take) + 1, take, total);
    }

    public Task<IReadOnlyList<LinksImagesLinkRow>> ExportLinksBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, LinksImagesLinkFilter filter,
        Guid? afterId, int take, CancellationToken ct = default)
    {
        var p = LinkParams(organizationId, websiteId, crawlJobId, filter);
        p.Add("afterId", afterId);
        p.Add("take", take);
        return _db.QueryAsync<LinksImagesLinkRow>(
            $"SELECT TOP (@take) {LinkColumns} {LinkFrom} AND (@afterId IS NULL OR l.id > @afterId) ORDER BY l.id", p, ct);
    }

    private static string LinkOrder(LinksImagesLinkFilter f)
    {
        var dir = f.Descending ? "DESC" : "ASC";
        var key = f.SortBy?.ToLowerInvariant() switch
        {
            "targeturl" => "l.target_url",
            "anchor" => "l.anchor_text",
            "status" => "l.http_status_code",
            "hops" => "l.redirect_hop_count",
            _ => "sp.url"
        };
        return $"{key} {dir}, l.id";
    }

    private const string ImageColumns =
        """
        i.id AS Id, i.crawl_page_id AS PageId, sp.url AS PageUrl, i.image_url AS ImageUrl, i.alt_text AS AltText, i.is_decorative_candidate AS IsDecorativeCandidate,
        i.width_attribute AS WidthAttribute, i.height_attribute AS HeightAttribute, i.natural_width AS NaturalWidth, i.natural_height AS NaturalHeight,
        i.file_size_bytes AS FileSizeBytes, i.content_type AS ContentType, i.format_name AS Format, i.loading_attribute AS Loading, i.image_status AS Status,
        i.http_status_code AS HttpStatusCode, i.checked_at AS CheckedAt
        """;

    private const string ImageFrom =
        """
        FROM dbo.seo_page_images i
        JOIN dbo.crawl_pages sp ON sp.id = i.crawl_page_id
        WHERE i.organization_id = @organizationId AND i.website_id = @websiteId AND i.crawl_job_id = @crawlJobId
          AND (@search IS NULL OR sp.url LIKE @search ESCAPE N'\' OR i.image_url LIKE @search ESCAPE N'\')
          AND (@alt IS NULL OR (@alt = 1 AND i.alt_text IS NULL) OR (@alt = 2 AND i.alt_text = N'') OR (@alt = 3 AND i.alt_text <> N''))
          AND (@format IS NULL OR i.format_name = @format)
          AND (@minBytes IS NULL OR i.file_size_bytes >= @minBytes)
          AND (@maxBytes IS NULL OR i.file_size_bytes <= @maxBytes)
          AND (@imageStatus IS NULL OR i.image_status = @imageStatus)
          AND (@issue IS NULL OR (@issue = 1 AND i.alt_text IS NULL) OR (@issue = 2 AND i.file_size_bytes > @largeBytes)
               OR (@issue = 3 AND (i.width_attribute IS NULL OR i.height_attribute IS NULL)) OR (@issue = 4 AND i.image_status = 2))
        """;

    private static DynamicParameters ImageParams(Guid organizationId, Guid websiteId, Guid crawlJobId, LinksImagesImageFilter f, long largeImageBytes) =>
        new(new
        {
            organizationId, websiteId, crawlJobId, search = Like(f.Search), alt = ParseAlt(f.AltStatus),
            format = string.IsNullOrWhiteSpace(f.Format) || f.Format.Equals("All", StringComparison.OrdinalIgnoreCase) ? null : f.Format.Trim().ToLowerInvariant(),
            minBytes = f.MinBytes, maxBytes = f.MaxBytes, imageStatus = ParseImageStatus(f.ValidationStatus), issue = ParseImageIssue(f.Issue),
            largeBytes = largeImageBytes
        });

    public async Task<PagedResult<LinksImagesImageRow>> ListImagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, LinksImagesImageFilter filter,
        long largeImageBytes, int offset, int take, CancellationToken ct = default)
    {
        var total = await _db.QuerySingleOrDefaultAsync<int>($"SELECT COUNT(*) {ImageFrom}", ImageParams(organizationId, websiteId, crawlJobId, filter, largeImageBytes), ct);
        var p = ImageParams(organizationId, websiteId, crawlJobId, filter, largeImageBytes);
        p.Add("offset", offset);
        p.Add("take", take);
        var rows = await _db.QueryAsync<LinksImagesImageRow>(
            $"SELECT {ImageColumns} {ImageFrom} ORDER BY {ImageOrder(filter)} OFFSET @offset ROWS FETCH NEXT @take ROWS ONLY", p, ct);
        return new PagedResult<LinksImagesImageRow>(rows, offset / Math.Max(1, take) + 1, take, total);
    }

    public Task<IReadOnlyList<LinksImagesImageRow>> ExportImagesBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, LinksImagesImageFilter filter,
        long largeImageBytes, Guid? afterId, int take, CancellationToken ct = default)
    {
        var p = ImageParams(organizationId, websiteId, crawlJobId, filter, largeImageBytes);
        p.Add("afterId", afterId);
        p.Add("take", take);
        return _db.QueryAsync<LinksImagesImageRow>(
            $"SELECT TOP (@take) {ImageColumns} {ImageFrom} AND (@afterId IS NULL OR i.id > @afterId) ORDER BY i.id", p, ct);
    }

    private static string ImageOrder(LinksImagesImageFilter f)
    {
        var dir = f.Descending ? "DESC" : "ASC";
        var key = f.SortBy?.ToLowerInvariant() switch
        {
            "imageurl" => "i.image_url",
            "size" => "i.file_size_bytes",
            "status" => "i.image_status",
            _ => "sp.url"
        };
        return $"{key} {dir}, i.id";
    }

    // ---- filter parsing (values are validated before they get here; unknown values simply do not filter) ----

    private static string? Like(string? search) =>
        string.IsNullOrWhiteSpace(search)
            ? null
            : "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[") + "%";

    private static int? ParseLinkType(string? v) =>
        v?.Trim().ToLowerInvariant() switch { "internal" => 1, "external" => 2, _ => null };

    private static (int? Min, int? Max, bool NotChecked) ParseStatus(string? v)
    {
        if (string.IsNullOrWhiteSpace(v) || v.Equals("All", StringComparison.OrdinalIgnoreCase)) return (null, null, false);
        if (v.Equals("NotChecked", StringComparison.OrdinalIgnoreCase)) return (null, null, true);
        var m = Regex.Match(v.Trim(), @"^([1-5])xx$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
        if (m.Success) return (int.Parse(m.Groups[1].Value) * 100, int.Parse(m.Groups[1].Value) * 100 + 99, false);
        return int.TryParse(v.Trim(), out var code) && code is >= 100 and <= 599 ? (code, code, false) : (null, null, false);
    }

    private static int? ParseAlt(string? v) =>
        v?.Trim().ToLowerInvariant() switch { "missing" => 1, "empty" => 2, "present" => 3, _ => null };

    private static int? ParseImageStatus(string? v) =>
        v?.Trim().ToLowerInvariant() switch { "notchecked" => 0, "available" => 1, "broken" => 2, "skipped" => 3, "failed" => 4, _ => null };

    private static int? ParseImageIssue(string? v) =>
        v?.Trim().ToLowerInvariant() switch { "missingalt" => 1, "largepayload" => 2, "missingdimensions" => 3, "broken" => 4, _ => null };
}
