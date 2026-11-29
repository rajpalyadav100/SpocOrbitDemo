using Microsoft.Data.SqlClient;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// BE-ON-010: Dapper access for the keyword library and page keyword mappings. Every query filters <c>organization_id</c> and <c>website_id</c>; the shared
/// keyword table is organization-scoped. A mapping change and its history row run in one transaction. All user input is a parameter; SQL text is constant.
/// </summary>
public sealed class KeywordMappingRepository : IKeywordMappingRepository
{
    private const string Columns =
        """
        m.id AS Id, m.organization_id AS OrganizationId, m.website_id AS WebsiteId, m.keyword_id AS KeywordId, k.keyword_text AS Keyword,
        m.page_url AS PageUrl, m.mapping_type AS MappingType, m.status AS Status, m.source AS Source, m.search_intent AS SearchIntent,
        m.created_by AS CreatedBy, m.updated_by AS UpdatedBy, m.created_at AS CreatedAt, m.updated_at AS UpdatedAt
        """;

    private const string From =
        """
        FROM seo_page_keyword_mappings m
        JOIN seo_keywords k ON k.id = m.keyword_id AND k.organization_id = m.organization_id
        """;

    private const string PageKey = "CAST(HASHBYTES('SHA2_256', LOWER(@pageUrl)) AS BINARY(32))";

    private const string PageFilter =
        """
        WHERE m.organization_id = @organizationId AND m.website_id = @websiteId
          AND (@status IS NULL OR m.status = @status)
          AND (@intent IS NULL OR m.search_intent = @intent)
          AND (@like IS NULL OR m.page_url LIKE @like ESCAPE N'\' OR k.keyword_text LIKE @like ESCAPE N'\')
        """;

    private readonly DapperDataAccess _db;
    public KeywordMappingRepository(DapperDataAccess db) => _db = db;

    public async Task<Guid> GetOrCreateKeywordAsync(Guid organizationId, string keywordText, DateTimeOffset now, CancellationToken ct = default)
    {
        const string select =
            """
            SELECT id FROM seo_keywords
            WHERE organization_id = @organizationId AND keyword_key = CAST(HASHBYTES('SHA2_256', LOWER(@keywordText)) AS BINARY(32))
            """;
        var existing = await _db.QuerySingleOrDefaultAsync<Guid?>(select, new { organizationId, keywordText }, ct);
        if (existing.HasValue) return existing.Value;

        var id = Guid.NewGuid();
        try
        {
            await _db.ExecuteAsync(
                "INSERT INTO seo_keywords (id, organization_id, keyword_text, created_at) VALUES (@id, @organizationId, @keywordText, @now)",
                new { id, organizationId, keywordText, now }, ct);
            return id;
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            // Lost a race: the unique (organization, keyword) index guarantees the row exists now.
            return (await _db.QuerySingleOrDefaultAsync<Guid?>(select, new { organizationId, keywordText }, ct)) ?? throw ex;
        }
    }

    public Task<KeywordMappingRow?> GetAsync(Guid organizationId, Guid websiteId, Guid mappingId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<KeywordMappingRow>(
            $"""
             SELECT {Columns} {From}
             WHERE m.id = @mappingId AND m.organization_id = @organizationId AND m.website_id = @websiteId
             """, new { organizationId, websiteId, mappingId }, ct);

    public Task<KeywordMappingRow?> GetActivePrimaryAsync(Guid organizationId, Guid websiteId, string pageUrl, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<KeywordMappingRow>(
            $"""
             SELECT {Columns} {From}
             WHERE m.organization_id = @organizationId AND m.website_id = @websiteId AND m.page_url_key = {PageKey}
               AND m.mapping_type = N'Primary' AND m.status = N'Active'
             """, new { organizationId, websiteId, pageUrl }, ct);

    public async Task<bool> ActiveMappingExistsAsync(Guid organizationId, Guid websiteId, string pageUrl, Guid keywordId, Guid? excludeMappingId,
        CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<int>(
            $"""
             SELECT COUNT(*) FROM seo_page_keyword_mappings m
             WHERE m.organization_id = @organizationId AND m.website_id = @websiteId AND m.page_url_key = {PageKey}
               AND m.keyword_id = @keywordId AND m.status = N'Active' AND (@excludeMappingId IS NULL OR m.id <> @excludeMappingId)
             """, new { organizationId, websiteId, pageUrl, keywordId, excludeMappingId }, ct) > 0;

    public async Task AddAsync(KeywordMappingRow row, CancellationToken ct = default)
    {
        try
        {
            await _db.ExecuteAsync(
                """
                SET XACT_ABORT ON;
                BEGIN TRAN;
                INSERT INTO seo_page_keyword_mappings
                    (id, organization_id, website_id, keyword_id, page_url, mapping_type, status, source, search_intent, created_by, updated_by, created_at, updated_at)
                VALUES (@Id, @OrganizationId, @WebsiteId, @KeywordId, @PageUrl, @MappingType, @Status, @Source, @SearchIntent, @CreatedBy, @UpdatedBy, @CreatedAt, @UpdatedAt);
                INSERT INTO seo_keyword_mapping_history
                    (id, organization_id, website_id, mapping_id, page_url, action, previous_keyword, new_keyword, previous_mapping_type, new_mapping_type, changed_by, changed_at)
                VALUES (@HistoryId, @OrganizationId, @WebsiteId, @Id, @PageUrl, N'Created', NULL, @Keyword, NULL, @MappingType, @CreatedBy, @CreatedAt);
                COMMIT;
                """,
                new
                {
                    row.Id, row.OrganizationId, row.WebsiteId, row.KeywordId, row.PageUrl, row.MappingType, row.Status, row.Source, row.SearchIntent,
                    row.CreatedBy, row.UpdatedBy, row.CreatedAt, row.UpdatedAt, row.Keyword, HistoryId = Guid.NewGuid()
                }, ct);
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            throw new ConflictException("The page already has this keyword or an active primary keyword.");
        }
    }

    public async Task UpdateAsync(KeywordMappingRow row, string action, string? previousKeyword, string? previousMappingType, DateTimeOffset now,
        CancellationToken ct = default)
    {
        try
        {
            await _db.ExecuteAsync(
                """
                SET XACT_ABORT ON;
                BEGIN TRAN;
                UPDATE seo_page_keyword_mappings
                SET keyword_id = @KeywordId, mapping_type = @MappingType, status = @Status, search_intent = @SearchIntent,
                    updated_by = @UpdatedBy, updated_at = @now, archived_at = CASE WHEN @Status = N'Archived' THEN @now ELSE archived_at END
                WHERE id = @Id AND organization_id = @OrganizationId AND website_id = @WebsiteId;
                INSERT INTO seo_keyword_mapping_history
                    (id, organization_id, website_id, mapping_id, page_url, action, previous_keyword, new_keyword, previous_mapping_type, new_mapping_type, changed_by, changed_at)
                VALUES (@HistoryId, @OrganizationId, @WebsiteId, @Id, @PageUrl, @action, @previousKeyword, @Keyword, @previousMappingType, @MappingType, @UpdatedBy, @now);
                COMMIT;
                """,
                new
                {
                    row.Id, row.OrganizationId, row.WebsiteId, row.KeywordId, row.PageUrl, row.MappingType, row.Status, row.SearchIntent, row.UpdatedBy,
                    row.Keyword, now, action, previousKeyword, previousMappingType, HistoryId = Guid.NewGuid()
                }, ct);
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            throw new ConflictException("The page already has this keyword or an active primary keyword.");
        }
    }

    public async Task<(IReadOnlyList<KeywordPageRow> Pages, long Total)> ListPagesAsync(Guid organizationId, Guid websiteId, KeywordMappingFilter filter,
        int offset, int take, CancellationToken ct = default)
    {
        var param = new { organizationId, websiteId, status = filter.Status, intent = filter.Intent, like = LikePattern(filter.Search), offset, take };
        var total = await _db.QuerySingleOrDefaultAsync<long>(
            $"SELECT COUNT(DISTINCT m.page_url_key) {From} {PageFilter}", param, ct);
        var pages = await _db.QueryAsync<KeywordPageRow>(
            $"""
             SELECT p.page_url AS PageUrl
             FROM (SELECT m.page_url_key, MIN(m.page_url) AS page_url {From} {PageFilter} GROUP BY m.page_url_key) p
             ORDER BY p.page_url
             OFFSET @offset ROWS FETCH NEXT @take ROWS ONLY
             """, param, ct);
        return (pages, total);
    }

    public Task<IReadOnlyList<KeywordMappingRow>> ListByPagesAsync(Guid organizationId, Guid websiteId, IReadOnlyList<string> pageUrlsLower, string? status,
        CancellationToken ct = default) =>
        _db.QueryAsync<KeywordMappingRow>(
            $"""
             SELECT {Columns} {From}
             WHERE m.organization_id = @organizationId AND m.website_id = @websiteId AND LOWER(m.page_url) IN @pageUrlsLower
               AND (@status IS NULL OR m.status = @status)
             ORDER BY m.page_url, m.mapping_type, k.keyword_text, m.id
             """, new { organizationId, websiteId, pageUrlsLower, status }, ct);

    public Task<IReadOnlyList<KeywordMappingRow>> ListActiveAsync(Guid organizationId, Guid websiteId, int max, CancellationToken ct = default) =>
        _db.QueryAsync<KeywordMappingRow>(
            $"""
             SELECT TOP (@max) {Columns} {From}
             WHERE m.organization_id = @organizationId AND m.website_id = @websiteId AND m.status = N'Active'
             ORDER BY m.page_url, m.id
             """, new { organizationId, websiteId, max }, ct);

    public Task<IReadOnlyList<KeywordSuggestionRow>> SearchKeywordsAsync(Guid organizationId, Guid websiteId, string term, int take,
        CancellationToken ct = default) =>
        _db.QueryAsync<KeywordSuggestionRow>(
            """
            SELECT TOP (@take) k.id AS KeywordId, k.keyword_text AS Keyword,
                   (SELECT COUNT(DISTINCT m.page_url_key) FROM seo_page_keyword_mappings m
                    WHERE m.keyword_id = k.id AND m.organization_id = @organizationId AND m.website_id = @websiteId AND m.status = N'Active') AS MappedPages
            FROM seo_keywords k
            WHERE k.organization_id = @organizationId AND (@like IS NULL OR k.keyword_text LIKE @like ESCAPE N'\')
            ORDER BY k.keyword_text, k.id
            """, new { organizationId, websiteId, take, like = LikePattern(term) }, ct);

    public async Task<KeywordMappingCountsRow> GetCountsAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<KeywordMappingCountsRow>(
            """
            SELECT COUNT(DISTINCT page_url_key) AS PagesMapped, COUNT(DISTINCT keyword_id) AS TotalKeywords,
                   ISNULL(SUM(CASE WHEN mapping_type = N'Primary' THEN 1 ELSE 0 END), 0) AS PrimaryKeywords,
                   ISNULL(SUM(CASE WHEN mapping_type = N'Secondary' THEN 1 ELSE 0 END), 0) AS SecondaryKeywords
            FROM seo_page_keyword_mappings
            WHERE organization_id = @organizationId AND website_id = @websiteId AND status = N'Active'
            """, new { organizationId, websiteId }, ct) ?? new KeywordMappingCountsRow();

    /// <summary>GAP-14: live count for the <c>onpage_keyword_mappings</c> plan limit (tenant filtered; archived mappings excluded).</summary>
    public Task<long> CountActiveByOrganizationAsync(Guid organizationId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<long>(
            """
            SELECT COUNT_BIG(*)
            FROM seo_page_keyword_mappings
            WHERE organization_id = @organizationId AND status = N'Active'
            """, new { organizationId }, ct);

    public Task<int> CountAnalyzedPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT COUNT(*)
            FROM SEO_PageFacts pf
            JOIN crawl_pages p ON p.id = pf.crawl_page_id
            JOIN crawl_jobs j ON j.id = p.crawl_job_id
            WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId AND pf.extraction_status = 1
            """, new { organizationId, websiteId, crawlJobId }, ct);

    public async Task<(IReadOnlyList<KeywordMappingHistoryRow> Items, long Total)> ListHistoryAsync(Guid organizationId, Guid websiteId, string? pageUrl,
        int offset, int take, CancellationToken ct = default)
    {
        var param = new { organizationId, websiteId, pageUrl, offset, take };
        const string filter =
            """
            WHERE h.organization_id = @organizationId AND h.website_id = @websiteId AND (@pageUrl IS NULL OR LOWER(h.page_url) = @pageUrl)
            """;
        var total = await _db.QuerySingleOrDefaultAsync<long>($"SELECT COUNT(*) FROM seo_keyword_mapping_history h {filter}", param, ct);
        var items = await _db.QueryAsync<KeywordMappingHistoryRow>(
            $"""
             SELECT h.id AS Id, h.mapping_id AS MappingId, h.website_id AS WebsiteId, h.page_url AS PageUrl, h.action AS Action,
                    h.previous_keyword AS PreviousKeyword, h.new_keyword AS NewKeyword, h.previous_mapping_type AS PreviousMappingType,
                    h.new_mapping_type AS NewMappingType, h.changed_by AS ChangedBy, h.changed_at AS ChangedAt
             FROM seo_keyword_mapping_history h {filter}
             ORDER BY h.changed_at DESC, h.id
             OFFSET @offset ROWS FETCH NEXT @take ROWS ONLY
             """, param, ct);
        return (items, total);
    }

    /// <summary>LIKE pattern for a user search term with wildcards escaped (escape character is a backslash); null for an empty term.</summary>
    private static string? LikePattern(string? term)
    {
        if (string.IsNullOrWhiteSpace(term)) return null;
        var escaped = term.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");
        return $"%{escaped}%";
    }
}
