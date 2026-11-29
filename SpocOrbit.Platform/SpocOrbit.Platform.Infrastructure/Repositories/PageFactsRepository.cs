using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Extraction;
using SpocOrbit.Platform.Application.Models.PageFacts;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// DG-ON-003: Dapper access to <c>dbo.SEO_PageFacts</c>. The table carries no organization_id, so every tenant read joins
/// <c>crawl_pages</c> and <c>crawl_jobs</c> and filters organization + website + audit (crawl job). SQL text is built only from
/// constants and a sort/type whitelist; user input (search, ids) is always a parameter.
/// </summary>
public sealed class PageFactsRepository : IPageFactsRepository
{
    private readonly DapperDataAccess _db;
    public PageFactsRepository(DapperDataAccess db) => _db = db;

    private const string Scope =
        """
        FROM SEO_PageFacts pf
        JOIN crawl_pages p ON p.id = pf.crawl_page_id
        JOIN crawl_jobs j ON j.id = p.crawl_job_id
        WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId
        """;

    // Per-page element counts derived from the persisted JSON (OPENJSON of NULL yields no rows).
    private const string PerPageCounts =
        """
        CROSS APPLY (SELECT
            (SELECT COUNT(*) FROM OPENJSON(pf.headings_json) WITH ([level] int '$.level') h WHERE h.[level] = 1) AS H1,
            (SELECT COUNT(*) FROM OPENJSON(pf.images_json)) AS Img,
            (SELECT COUNT(*) FROM OPENJSON(pf.links_json) WITH ([type] nvarchar(20) '$.type') l WHERE l.[type] = 'internal') AS IntLinks,
            (SELECT COUNT(*) FROM OPENJSON(pf.links_json) WITH ([type] nvarchar(20) '$.type') l WHERE l.[type] = 'external') AS ExtLinks,
            (SELECT COUNT(*) FROM OPENJSON(pf.structured_data_json)) AS Sd,
            (SELECT COUNT(*) FROM OPENJSON(pf.hreflang_json)) AS Hl) c
        """;

    private static readonly string ScopeWithCounts = Scope.Replace("WHERE", PerPageCounts + "\nWHERE");

    // Kept out of the interpolated raw strings, where a literal brace pair would be parsed as an interpolation.
    private const string EmptyObject = "'{}'";

    private const string MissingSome =
        "(ISNULL(pf.page_title, '') = '' OR ISNULL(pf.meta_description, '') = '' OR c.H1 = 0)";

    public Task UpsertAsync(Guid crawlPageId, ExtractedPageFacts f, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            MERGE SEO_PageFacts WITH (HOLDLOCK) AS t
            USING (SELECT @crawlPageId AS crawl_page_id) AS s ON t.crawl_page_id = s.crawl_page_id
            WHEN MATCHED THEN UPDATE SET
                extraction_status = @status, extraction_version = @version, content_hash = @hash, page_title = @title,
                meta_description = @meta, canonical_url = @canonical, robots_meta = @robots, x_robots_tag = @xrobots,
                [language] = @language, viewport = @viewport, word_count = @words, headings_json = @headings, images_json = @images,
                links_json = @links, structured_data_json = @structured, open_graph_json = @og, social_metadata_json = @social,
                hreflang_json = @hreflang, response_headers_json = @headers, extraction_error_code = @errorCode,
                extraction_error_message = @errorMessage, main_content_text = @mainText, insecure_resources_json = @insecure,
                extracted_at = @now, claimed_at = NULL, updated_at = @now
            WHEN NOT MATCHED THEN INSERT
                (crawl_page_id, extraction_status, extraction_version, content_hash, page_title, meta_description, canonical_url,
                 robots_meta, x_robots_tag, [language], viewport, word_count, headings_json, images_json, links_json,
                 structured_data_json, open_graph_json, social_metadata_json, hreflang_json, response_headers_json,
                 extraction_error_code, extraction_error_message, main_content_text, insecure_resources_json, extracted_at, created_at, updated_at)
                VALUES (@crawlPageId, @status, @version, @hash, @title, @meta, @canonical, @robots, @xrobots, @language, @viewport,
                 @words, @headings, @images, @links, @structured, @og, @social, @hreflang, @headers, @errorCode, @errorMessage,
                 @mainText, @insecure, @now, @now, @now);
            """,
            new
            {
                crawlPageId, status = (byte)f.Status, version = f.Version, hash = f.ContentHash, title = f.PageTitle,
                meta = f.MetaDescription, canonical = f.CanonicalUrl, robots = f.RobotsMeta, xrobots = f.XRobotsTag,
                language = f.Language, viewport = f.Viewport, words = f.WordCount, headings = f.HeadingsJson, images = f.ImagesJson,
                links = f.LinksJson, structured = f.StructuredDataJson, og = f.OpenGraphJson, social = f.SocialMetadataJson,
                hreflang = f.HreflangJson, headers = f.ResponseHeadersJson, errorCode = f.ErrorCode, errorMessage = f.ErrorMessage, mainText = f.MainContentText,
                insecure = f.InsecureResourcesJson, now
            }, ct);

    public async Task<(int TotalPages, int EligiblePages)> EnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId,
        bool retryFailedOnly, DateTimeOffset now, CancellationToken ct = default)
    {
        var args = new { organizationId, websiteId, crawlJobId, retryFailedOnly, now, version = HtmlFactsExtractor.Version };

        // Missing rows for fetched pages (the unique crawl_page_id key makes a concurrent double submit harmless), then Failed -> Pending.
        await _db.ExecuteAsync(
            """
            IF @retryFailedOnly = 0
            INSERT INTO SEO_PageFacts (crawl_page_id, extraction_status, extraction_version, created_at, updated_at)
            SELECT p.id, 0, @version, @now, @now
            FROM crawl_pages p JOIN crawl_jobs j ON j.id = p.crawl_job_id
            WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId
              AND p.status = 1 AND NOT EXISTS (SELECT 1 FROM SEO_PageFacts f WHERE f.crawl_page_id = p.id);

            UPDATE f SET extraction_status = 0, extraction_error_code = NULL, extraction_error_message = NULL,
                         claimed_at = NULL, updated_at = @now
            FROM SEO_PageFacts f
            JOIN crawl_pages p ON p.id = f.crawl_page_id
            JOIN crawl_jobs j ON j.id = p.crawl_job_id
            WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId
              AND f.extraction_status = 2;

            -- DG-ON-006: Completed rows written by an older extractor have no main content text; queue them again so content analysis can use them.
            IF @retryFailedOnly = 0
            UPDATE f SET extraction_status = 0, extraction_error_code = NULL, extraction_error_message = NULL,
                         claimed_at = NULL, updated_at = @now
            FROM SEO_PageFacts f
            JOIN crawl_pages p ON p.id = f.crawl_page_id
            JOIN crawl_jobs j ON j.id = p.crawl_job_id
            WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId
              AND f.extraction_status = 1 AND f.extraction_version <> @version;
            """, args, ct);

        var total = await _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT COUNT(*) FROM crawl_pages p JOIN crawl_jobs j ON j.id = p.crawl_job_id
            WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId AND p.status = 1
            """, args, ct);
        var pending = await CountPendingAsync(organizationId, websiteId, crawlJobId, ct);
        return (total, pending);
    }

    public Task<int> CountPendingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<int>($"SELECT COUNT(*) {Scope} AND pf.extraction_status = 0",
            new { organizationId, websiteId, crawlJobId }, ct);

    public async Task<IReadOnlyList<PageFactsWorkItem>> ClaimPendingAsync(int batchSize, DateTimeOffset now, DateTimeOffset leaseCutoff,
        CancellationToken ct = default)
    {
        var ids = await _db.QueryAsync<Guid>(
            """
            WITH next AS (
                SELECT TOP (@batchSize) id FROM SEO_PageFacts WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE extraction_status = 0 AND (claimed_at IS NULL OR claimed_at <= @leaseCutoff)
                ORDER BY updated_at)
            UPDATE f SET claimed_at = @now
            OUTPUT inserted.crawl_page_id
            FROM SEO_PageFacts f JOIN next n ON n.id = f.id
            """, new { batchSize, now, leaseCutoff }, ct);

        if (ids.Count == 0)
        {
            return Array.Empty<PageFactsWorkItem>();
        }

        return await _db.QueryAsync<PageFactsWorkItem>(
            """
            SELECT p.id AS CrawlPageId, j.organization_id AS OrganizationId, j.website_id AS WebsiteId, p.url AS Url
            FROM crawl_pages p JOIN crawl_jobs j ON j.id = p.crawl_job_id
            WHERE p.id IN @ids
            """, new { ids }, ct);
    }

    public async Task<PageFactsCountsRow> GetCountsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default)
    {
        var args = new { organizationId, websiteId, crawlJobId };
        var total = await _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT COUNT(*) FROM crawl_pages p JOIN crawl_jobs j ON j.id = p.crawl_job_id
            WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId AND p.status = 1
            """, args, ct);

        var row = await _db.QuerySingleOrDefaultAsync<PageFactsCountsRow>(
            $"""
             SELECT
               ISNULL(SUM(CASE WHEN pf.extraction_status = 1 THEN 1 ELSE 0 END), 0) AS Completed,
               ISNULL(SUM(CASE WHEN pf.extraction_status = 1 AND {MissingSome} THEN 1 ELSE 0 END), 0) AS Partial,
               ISNULL(SUM(CASE WHEN pf.extraction_status = 2 THEN 1 ELSE 0 END), 0) AS Failed,
               ISNULL(SUM(CASE WHEN pf.extraction_status = 0 THEN 1 ELSE 0 END), 0) AS Pending,
               ISNULL(SUM(CASE WHEN pf.extraction_status = 3 THEN 1 ELSE 0 END), 0) AS Skipped,
               CAST(ISNULL(SUM(CASE WHEN pf.extraction_status = 1 THEN c.Img ELSE 0 END), 0) AS bigint) AS TotalImages,
               CAST(ISNULL(SUM(CASE WHEN pf.extraction_status = 1 THEN c.IntLinks + c.ExtLinks ELSE 0 END), 0) AS bigint) AS TotalLinks,
               ISNULL(SUM(CASE WHEN pf.extraction_status = 1 AND c.Sd > 0 THEN 1 ELSE 0 END), 0) AS StructuredDataPages
             {ScopeWithCounts}
             """, args, ct) ?? new PageFactsCountsRow();
        row.TotalPages = total;
        return row;
    }

    public async Task<(PageFactsOverviewRow Counts, IReadOnlyList<PageFactsLanguageRow> Languages)> GetOverviewAsync(
        Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default)
    {
        var args = new { organizationId, websiteId, crawlJobId };
        var scope = ScopeWithCounts + " AND pf.extraction_status = 1";

        var counts = await _db.QuerySingleOrDefaultAsync<PageFactsOverviewRow>(
            $"""
             SELECT COUNT(*) AS Completed,
               ISNULL(SUM(CASE WHEN ISNULL(pf.page_title, '') <> '' THEN 1 ELSE 0 END), 0) AS Titles,
               ISNULL(SUM(CASE WHEN ISNULL(pf.meta_description, '') <> '' THEN 1 ELSE 0 END), 0) AS MetaDescriptions,
               ISNULL(SUM(CASE WHEN ISNULL(pf.canonical_url, '') <> '' THEN 1 ELSE 0 END), 0) AS CanonicalUrls,
               ISNULL(SUM(CASE WHEN ISNULL(pf.robots_meta, '') <> '' OR ISNULL(pf.x_robots_tag, '') <> '' THEN 1 ELSE 0 END), 0) AS Robots,
               ISNULL(SUM(CASE WHEN pf.headings_json IS NOT NULL AND pf.headings_json <> '[]' THEN 1 ELSE 0 END), 0) AS Headings,
               ISNULL(SUM(CASE WHEN ISNULL(pf.viewport, '') <> '' THEN 1 ELSE 0 END), 0) AS Viewports,
               ISNULL(SUM(CASE WHEN c.Sd > 0 THEN 1 ELSE 0 END), 0) AS StructuredData,
               ISNULL(SUM(CASE WHEN pf.open_graph_json IS NOT NULL AND pf.open_graph_json <> {EmptyObject} THEN 1 ELSE 0 END), 0) AS OpenGraph,
               ISNULL(SUM(CASE WHEN c.Hl > 0 THEN 1 ELSE 0 END), 0) AS Hreflang
             {scope}
             """, args, ct) ?? new PageFactsOverviewRow();

        var languages = await _db.QueryAsync<PageFactsLanguageRow>(
            $"""
             SELECT LOWER(ISNULL(NULLIF(pf.language, ''), 'unspecified')) AS [Language], COUNT(*) AS PageCount
             {Scope} AND pf.extraction_status = 1
             GROUP BY LOWER(ISNULL(NULLIF(pf.language, ''), 'unspecified'))
             """, args, ct);
        return (counts, languages);
    }

    private static readonly IReadOnlyDictionary<string, string> SortColumns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["url"] = "p.url",
        ["title"] = "pf.page_title",
        ["wordCount"] = "ISNULL(pf.word_count, 0)",
        ["imageCount"] = "c.Img",
        ["h1Count"] = "c.H1",
        ["internalLinks"] = "c.IntLinks",
        ["externalLinks"] = "c.ExtLinks",
        ["status"] = "pf.extraction_status"
    };

    public async Task<(IReadOnlyList<PageFactListRow> Items, long TotalCount)> ListAsync(Guid organizationId, Guid websiteId,
        Guid crawlJobId, PageFactListFilter f, PageRequest page, CancellationToken ct = default)
    {
        const string issue = "(pf.extraction_status = 2 OR (pf.extraction_status = 1 AND " + MissingSome + "))";
        var from = ScopeWithCounts +
                   $"""

                    AND (@status IS NULL OR pf.extraction_status = @status)
                    AND (@type IS NULL OR (@type = 'HTML' AND pf.extraction_status IN (0, 1, 2)) OR (@type = 'NonHtml' AND pf.extraction_status = 3))
                    AND (@issues IS NULL OR (@issues = 'HasIssues' AND {issue}) OR (@issues = 'NoIssues' AND NOT {issue}))
                    AND (@like IS NULL OR p.url LIKE @like ESCAPE '\' OR pf.page_title LIKE @like ESCAPE '\' OR pf.meta_description LIKE @like ESCAPE '\')
                    """;

        var col = f.SortBy is not null && SortColumns.TryGetValue(f.SortBy, out var c) ? c : "p.url";
        var args = new
        {
            organizationId, websiteId, crawlJobId, status = f.Status, type = f.Type, issues = f.Issues, like = Like(f.Search),
            offset = page.Offset, pageSize = page.PageSize
        };

        var total = await _db.QuerySingleOrDefaultAsync<int>($"SELECT COUNT(*) {from}", args, ct);
        var items = await _db.QueryAsync<PageFactListRow>(
            $"""
             SELECT p.id AS CrawlPageId, p.url AS Url, pf.page_title AS Title, pf.meta_description AS MetaDescription,
                    c.H1 AS H1Count, ISNULL(pf.word_count, 0) AS WordCount, c.Img AS ImageCount,
                    c.IntLinks AS InternalLinks, c.ExtLinks AS ExternalLinks, pf.extraction_status AS ExtractionStatus
             {from}
             ORDER BY {col} {(f.Descending ? "DESC" : "ASC")}, p.id
             OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
             """, args, ct);
        return (items, total);
    }

    public Task<PageFactDetailRow?> GetAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid crawlPageId,
        CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<PageFactDetailRow>(
            $"""
             SELECT p.id AS CrawlPageId, p.crawl_job_id AS CrawlJobId, p.url AS Url, p.final_url AS FinalUrl,
                    p.status_code AS StatusCode, p.content_type AS ContentType, pf.extraction_status AS ExtractionStatus,
                    pf.extraction_version AS ExtractionVersion, pf.content_hash AS ContentHash, pf.page_title AS PageTitle,
                    pf.meta_description AS MetaDescription, pf.canonical_url AS CanonicalUrl, pf.robots_meta AS RobotsMeta,
                    pf.x_robots_tag AS XRobotsTag, pf.[language] AS [Language], pf.viewport AS Viewport, pf.word_count AS WordCount,
                    pf.headings_json AS HeadingsJson, pf.images_json AS ImagesJson, pf.links_json AS LinksJson,
                    pf.structured_data_json AS StructuredDataJson, pf.open_graph_json AS OpenGraphJson,
                    pf.social_metadata_json AS SocialMetadataJson, pf.hreflang_json AS HreflangJson,
                    pf.response_headers_json AS ResponseHeadersJson, pf.extraction_error_code AS ExtractionErrorCode,
                    pf.extraction_error_message AS ExtractionErrorMessage, pf.extracted_at AS ExtractedAt
             {Scope} AND p.id = @crawlPageId
             """, new { organizationId, websiteId, crawlJobId, crawlPageId }, ct);

    // Element tabs: type -> (APPLY over the JSON column, projected Name/Value/Detail, search predicate, order). Constants only.
    private sealed record ElementSql(string Apply, string Name, string Value, string Detail, string Search, string Order);

    private static readonly IReadOnlyDictionary<string, ElementSql> Elements = new Dictionary<string, ElementSql>
    {
        [PageFactElementTypes.Headings] = new(
            "CROSS APPLY OPENJSON(pf.headings_json) WITH ([level] int '$.level', [text] nvarchar(1000) '$.text', [order] int '$.order') e",
            "'H' + CAST(e.[level] AS varchar(2))", "e.[text]", "CAST(e.[order] AS varchar(10))",
            "e.[text] LIKE @like ESCAPE '\\'", "e.[order]"),
        [PageFactElementTypes.Images] = new(
            "CROSS APPLY OPENJSON(pf.images_json) WITH ([url] nvarchar(2048) '$.url', [alt] nvarchar(1000) '$.alt', [altMissing] bit '$.altMissing') e",
            "e.[alt]", "e.[url]", "CASE WHEN e.[altMissing] = 1 THEN 'altMissing' END",
            "(e.[url] LIKE @like ESCAPE '\\' OR e.[alt] LIKE @like ESCAPE '\\')", "e.[url]"),
        [PageFactElementTypes.Links] = new(
            "CROSS APPLY OPENJSON(pf.links_json) WITH ([url] nvarchar(2048) '$.url', [text] nvarchar(1000) '$.text', [type] nvarchar(20) '$.type') e",
            "e.[type]", "e.[url]", "e.[text]",
            "(e.[url] LIKE @like ESCAPE '\\' OR e.[text] LIKE @like ESCAPE '\\')", "e.[url]"),
        [PageFactElementTypes.StructuredData] = new(
            "CROSS APPLY OPENJSON(pf.structured_data_json) WITH ([types] nvarchar(max) '$.types' AS JSON, [valid] bit '$.valid', [error] nvarchar(200) '$.error') e",
            "REPLACE(REPLACE(REPLACE(e.[types], '[', ''), ']', ''), '\"', '')", "CASE WHEN e.[valid] = 1 THEN 'valid' ELSE 'invalid' END", "e.[error]",
            "e.[types] LIKE @like ESCAPE '\\'", "e.[types]"),
        [PageFactElementTypes.Response] = new(
            "CROSS APPLY OPENJSON(pf.response_headers_json) e",
            "e.[key]", "e.[value]", "CAST(NULL AS nvarchar(10))",
            "(e.[key] LIKE @like ESCAPE '\\' OR e.[value] LIKE @like ESCAPE '\\')", "e.[key]")
    };

    public async Task<(IReadOnlyList<PageFactElementRow> Items, long TotalCount)> ListElementsAsync(Guid organizationId, Guid websiteId,
        Guid crawlJobId, string type, string? search, PageRequest page, CancellationToken ct = default)
    {
        if (!Elements.TryGetValue(type, out var e))
        {
            throw new ArgumentOutOfRangeException(nameof(type));
        }

        var from = Scope.Replace("WHERE", e.Apply + "\nWHERE") + $" AND pf.extraction_status = 1 AND (@like IS NULL OR {e.Search})";
        var args = new { organizationId, websiteId, crawlJobId, like = Like(search), offset = page.Offset, pageSize = page.PageSize };

        var total = await _db.QuerySingleOrDefaultAsync<int>($"SELECT COUNT(*) {from}", args, ct);
        var items = await _db.QueryAsync<PageFactElementRow>(
            $"""
             SELECT p.id AS CrawlPageId, p.url AS PageUrl, {e.Name} AS Name, {e.Value} AS Value, {e.Detail} AS Detail
             {from}
             ORDER BY p.url, p.id, {e.Order}
             OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
             """, args, ct);
        return (items, total);
    }

    /// <summary>Contains-pattern for LIKE ... ESCAPE '\'; wildcards in user input are escaped so they match literally.</summary>
    internal static string? Like(string? search) =>
        string.IsNullOrWhiteSpace(search)
            ? null
            : "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[") + "%";
}
