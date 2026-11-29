using Microsoft.Data.SqlClient;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// BE-ON-011: Dapper access for page recommendations, their append-only versions and audit rows. Every query filters <c>organization_id</c> (and
/// <c>website_id</c> where a website is involved; <c>crawl_pages</c> has no tenant column, so it is always joined through <c>crawl_jobs</c>). A record write
/// and its version/audit rows run in one transaction (<c>XACT_ABORT</c>). All user input is a parameter; SQL text is constant.
/// </summary>
public sealed class RecommendationRepository : IRecommendationRepository
{
    private const string Columns =
        """
        r.id, r.organization_id, r.website_id, r.crawl_job_id, r.crawl_page_id, r.page_url, r.recommendation_type, r.rule_code, r.priority, r.status, r.source,
        r.title, r.description, r.suggested_action, r.details, r.tags_json, r.finding_ids_json, r.evidence_json, r.ai_suggestion_json, r.assigned_user_id, r.fingerprint,
        r.current_version, r.created_by, r.updated_by, r.created_at, r.updated_at
        """;

    // Version + audit rows shared by every transactional write. @versionNumber / @previousJson etc. come from RecommendationVersionWrite.
    private const string WriteHistory =
        """
        INSERT INTO seo_page_recommendation_versions (id, organization_id, website_id, recommendation_id, version_number, previous_json, content_json, status,
                                                      change_summary, change_source, changed_by, changed_at, ai_generation_id)
        VALUES (@versionId, @OrganizationId, @WebsiteId, @Id, @versionNumber, @previousJson, @contentJson, @versionStatus, @summary, @changeSource, @changedBy, @changedAt, @aiGenerationId);
        INSERT INTO seo_page_recommendation_audit (id, organization_id, website_id, recommendation_id, action, actor_user_id, details, occurred_at)
        VALUES (NEWID(), @OrganizationId, @WebsiteId, @Id, @auditAction, @changedBy, @auditDetails, @changedAt);
        """;

    private const string InsertColumns =
        """
        INSERT INTO seo_page_recommendations (id, organization_id, website_id, crawl_job_id, crawl_page_id, page_url, recommendation_type, rule_code, priority, status, source,
            title, description, suggested_action, details, tags_json, finding_ids_json, evidence_json, ai_suggestion_json, assigned_user_id, fingerprint, current_version, created_by, updated_by,
            created_at, updated_at)
        VALUES (@Id, @OrganizationId, @WebsiteId, @CrawlJobId, @CrawlPageId, @PageUrl, @RecommendationType, @RuleCode, @Priority, @Status, @Source,
            @Title, @Description, @SuggestedAction, @Details, @TagsJson, @FindingIdsJson, @EvidenceJson, @AiSuggestionJson, @AssignedUserId, @Fingerprint, @CurrentVersion, @CreatedBy, @UpdatedBy,
            @CreatedAt, @UpdatedAt);
        """;

    private readonly DapperDataAccess _db;
    public RecommendationRepository(DapperDataAccess db) => _db = db;

    public Task<PageContextRow?> GetPageContextAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<PageContextRow>(
            """
            SELECT p.id AS CrawlPageId, p.crawl_job_id AS CrawlJobId, p.url AS Url, p.fetched_at AS CrawledAt,
                   COALESCE(pf.page_title, p.title) AS PageTitle, pf.meta_description AS MetaDescription, pf.headings_json AS HeadingsJson, pf.word_count AS WordCount,
                   CAST(CASE WHEN pf.id IS NULL THEN 0 ELSE 1 END AS BIT) AS HasPageFacts
            FROM crawl_pages p
            JOIN crawl_jobs j ON j.id = p.crawl_job_id
            LEFT JOIN SEO_PageFacts pf ON pf.crawl_page_id = p.id
            WHERE p.id = @crawlPageId AND j.organization_id = @organizationId AND j.website_id = @websiteId
            """, new { organizationId, websiteId, crawlPageId }, ct);

    public Task<PageContextRow?> FindPageContextAsync(Guid organizationId, Guid websiteId, string url, Guid? crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<PageContextRow>(
            """
            SELECT TOP (1) p.id AS CrawlPageId, p.crawl_job_id AS CrawlJobId, p.url AS Url, p.fetched_at AS CrawledAt,
                   COALESCE(pf.page_title, p.title) AS PageTitle, pf.meta_description AS MetaDescription, pf.headings_json AS HeadingsJson, pf.word_count AS WordCount,
                   CAST(CASE WHEN pf.id IS NULL THEN 0 ELSE 1 END AS BIT) AS HasPageFacts
            FROM crawl_pages p
            JOIN crawl_jobs j ON j.id = p.crawl_job_id
            LEFT JOIN SEO_PageFacts pf ON pf.crawl_page_id = p.id
            WHERE p.url = @url AND j.organization_id = @organizationId AND j.website_id = @websiteId AND (@crawlJobId IS NULL OR p.crawl_job_id = @crawlJobId)
            ORDER BY COALESCE(j.completed_at, j.requested_at) DESC, p.created_at DESC
            """, new { organizationId, websiteId, url, crawlJobId }, ct);

    public Task<IReadOnlyList<RuleInputRow>> ListRuleInputsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QueryAsync<RuleInputRow>(
            """
            SELECT f.id AS FindingId, f.rule_code AS RuleCode, f.severity AS Severity, f.evidence AS Evidence, f.description AS Description,
                   p.id AS CrawlPageId, p.url AS PageUrl, COALESCE(pf.page_title, p.title) AS PageTitle, pf.meta_description AS MetaDescription
            FROM seo_findings f
            JOIN crawl_pages p ON p.crawl_job_id = f.crawl_job_id AND p.url = f.url
            JOIN crawl_jobs j ON j.id = p.crawl_job_id AND j.organization_id = f.organization_id AND j.website_id = f.website_id
            LEFT JOIN SEO_PageFacts pf ON pf.crawl_page_id = p.id
            WHERE f.organization_id = @organizationId AND f.website_id = @websiteId AND f.crawl_job_id = @crawlJobId AND f.status = 0
            ORDER BY p.url, f.rule_code
            """, new { organizationId, websiteId, crawlJobId }, ct, "recommendations.rule-inputs");

    public Task<IReadOnlyList<FindingRow>> GetFindingsAsync(Guid organizationId, Guid websiteId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
        _db.QueryAsync<FindingRow>(
            """
            SELECT id AS Id, crawl_job_id AS CrawlJobId, rule_code AS RuleCode, severity AS Severity, url AS Url, evidence AS Evidence, description AS Description,
                   status AS Status, last_seen_at AS LastSeenAt
            FROM seo_findings
            WHERE organization_id = @organizationId AND website_id = @websiteId AND id IN @ids
            ORDER BY severity DESC, rule_code
            """, new { organizationId, websiteId, ids }, ct);

    public Task<IReadOnlyList<FindingRow>> ListFindingsByUrlAsync(Guid organizationId, Guid websiteId, string url, Guid? crawlJobId, CancellationToken ct = default) =>
        _db.QueryAsync<FindingRow>(
            """
            SELECT TOP (20) id AS Id, crawl_job_id AS CrawlJobId, rule_code AS RuleCode, severity AS Severity, url AS Url, evidence AS Evidence, description AS Description,
                   status AS Status, last_seen_at AS LastSeenAt
            FROM seo_findings
            WHERE organization_id = @organizationId AND website_id = @websiteId AND url = @url AND status = 0
              AND (@crawlJobId IS NULL OR crawl_job_id = @crawlJobId)
            ORDER BY severity DESC, rule_code
            """, new { organizationId, websiteId, url, crawlJobId }, ct);

    public Task<IReadOnlyList<string>> ListRelatedPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyCollection<string> ruleCodes, string excludeUrl, int max,
        CancellationToken ct = default) =>
        _db.QueryAsync<string>(
            """
            SELECT DISTINCT TOP (@max) url
            FROM seo_findings
            WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId AND status = 0
              AND rule_code IN @ruleCodes AND url <> @excludeUrl
            ORDER BY url
            """, new { organizationId, websiteId, crawlJobId, ruleCodes, excludeUrl, max }, ct);

    public async Task<bool> InsertRuleAsync(RecommendationRow row, RecommendationVersionWrite version, CancellationToken ct = default)
    {
        try
        {
            var created = await _db.QuerySingleOrDefaultAsync<int>(
                "SET XACT_ABORT ON; BEGIN TRAN; " +
                "IF EXISTS (SELECT 1 FROM seo_page_recommendations WITH (UPDLOCK, HOLDLOCK) WHERE website_id = @WebsiteId AND fingerprint = @Fingerprint) " +
                "BEGIN ROLLBACK; SELECT 0; RETURN; END; " +
                InsertColumns + WriteHistory + " COMMIT; SELECT 1;",
                Params(row, version), ct);
            return created == 1;
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return false; // lost the race against a concurrent generation: the unique fingerprint index guarantees the record exists
        }
    }

    public Task InsertAsync(RecommendationRow row, RecommendationVersionWrite version, CancellationToken ct = default) =>
        _db.ExecuteAsync("SET XACT_ABORT ON; BEGIN TRAN; " + InsertColumns + WriteHistory + " COMMIT;", Params(row, version), ct);

    public Task<RecommendationRow?> GetAsync(Guid organizationId, Guid id, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<RecommendationRow>(
            $"SELECT {Columns} FROM seo_page_recommendations r WHERE r.organization_id = @organizationId AND r.id = @id AND r.deleted_at IS NULL",
            new { organizationId, id }, ct);

    public async Task<(IReadOnlyList<RecommendationRow> Items, long TotalCount)> ListAsync(Guid organizationId, RecommendationFilter f, int offset, int pageSize, CancellationToken ct = default)
    {
        const string where =
            """
            WHERE r.organization_id = @organizationId AND r.website_id = @websiteId AND r.deleted_at IS NULL
              AND (@crawlJobId IS NULL OR r.crawl_job_id = @crawlJobId)
              AND (@type IS NULL OR r.recommendation_type = @type OR (@type = N'TitleMeta' AND r.recommendation_type IN (N'TitleOptimization', N'MetaDescription')))
              AND (@priority IS NULL OR r.priority = @priority)
              AND (@status IS NULL OR r.status = @status)
              AND (@source IS NULL OR r.source = @source OR (@source = N'RuleAndAi' AND r.source = N'RuleAi'))
              AND (@assignedUserId IS NULL OR r.assigned_user_id = @assignedUserId)
              AND (@createdFrom IS NULL OR r.created_at >= @createdFrom) AND (@createdTo IS NULL OR r.created_at <= @createdTo)
              AND (@updatedFrom IS NULL OR r.updated_at >= @updatedFrom) AND (@updatedTo IS NULL OR r.updated_at <= @updatedTo)
              AND (@like IS NULL OR r.page_url LIKE @like ESCAPE N'\' OR r.title LIKE @like ESCAPE N'\' OR r.description LIKE @like ESCAPE N'\' OR r.suggested_action LIKE @like ESCAPE N'\')
              AND (@tag IS NULL OR EXISTS (SELECT 1 FROM OPENJSON(r.tags_json) t WHERE t.[value] = @tag))
            """; // GAP-31: tag is an exact (collation case-insensitive) element match on the stored JSON array; OPENJSON of NULL yields no rows

        // Whitelisted ORDER BY (never built from user text); priority sorts High first, status by workflow order.
        var dir = f.Descending ? "DESC" : "ASC";
        var order = (f.SortBy ?? string.Empty).ToLowerInvariant() switch
        {
            "priority" => $"CASE r.priority WHEN N'High' THEN 3 WHEN N'Medium' THEN 2 ELSE 1 END {dir}, r.updated_at DESC",
            "created" or "createdat" => $"r.created_at {dir}",
            "status" => $"CASE r.status WHEN N'Pending' THEN 1 WHEN N'InReview' THEN 2 WHEN N'Approved' THEN 3 WHEN N'Completed' THEN 4 ELSE 5 END {dir}, r.updated_at DESC",
            _ => $"r.updated_at {dir}"
        };

        var p = new
        {
            organizationId, websiteId = f.WebsiteId, crawlJobId = f.CrawlJobId, type = f.Type, priority = f.Priority, status = f.Status, source = f.Source,
            assignedUserId = f.AssignedUserId, createdFrom = f.CreatedFrom, createdTo = f.CreatedTo, updatedFrom = f.UpdatedFrom, updatedTo = f.UpdatedTo,
            like = Like(f.Search), tag = f.Tag, offset, pageSize
        };
        var total = await _db.QuerySingleOrDefaultAsync<long>($"SELECT COUNT_BIG(*) FROM seo_page_recommendations r {where}", p, ct, "recommendations.count");
        var items = await _db.QueryAsync<RecommendationRow>(
            $"SELECT {Columns} FROM seo_page_recommendations r {where} ORDER BY {order}, r.id OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY", p, ct, "recommendations.list");
        return (items, total);
    }

    public Task<RecommendationCountsRow> GetCountsAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<RecommendationCountsRow>(
            """
            SELECT COUNT_BIG(*) AS Total,
                   COALESCE(SUM(CASE WHEN status = N'Pending' THEN 1 ELSE 0 END), 0) AS Pending,
                   COALESCE(SUM(CASE WHEN status = N'InReview' THEN 1 ELSE 0 END), 0) AS InReview,
                   COALESCE(SUM(CASE WHEN status = N'Approved' THEN 1 ELSE 0 END), 0) AS Approved,
                   COALESCE(SUM(CASE WHEN status = N'Dismissed' THEN 1 ELSE 0 END), 0) AS Dismissed,
                   COALESCE(SUM(CASE WHEN status = N'Completed' THEN 1 ELSE 0 END), 0) AS Completed
            FROM seo_page_recommendations
            WHERE organization_id = @organizationId AND website_id = @websiteId AND deleted_at IS NULL AND (@crawlJobId IS NULL OR crawl_job_id = @crawlJobId)
            """, new { organizationId, websiteId, crawlJobId }, ct)!;

    public Task<IReadOnlyList<CountRow>> GetCountsByAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, string column, CancellationToken ct = default)
    {
        // The column name is chosen from a fixed whitelist, never from caller text.
        var col = column switch
        {
            "recommendation_type" => "recommendation_type",
            "priority" => "priority",
            _ => throw new ArgumentOutOfRangeException(nameof(column))
        };
        return _db.QueryAsync<CountRow>(
            $"""
            SELECT {col} AS [Key], COUNT_BIG(*) AS [Count]
            FROM seo_page_recommendations
            WHERE organization_id = @organizationId AND website_id = @websiteId AND deleted_at IS NULL AND (@crawlJobId IS NULL OR crawl_job_id = @crawlJobId)
            GROUP BY {col} ORDER BY COUNT_BIG(*) DESC, {col}
            """, new { organizationId, websiteId, crawlJobId }, ct);
    }

    public async Task<bool> SaveChangeAsync(RecommendationRow u, int expectedVersion, RecommendationVersionWrite v, CancellationToken ct = default)
    {
        try
        {
            var saved = await _db.QuerySingleOrDefaultAsync<int>(
                """
                SET XACT_ABORT ON;
                BEGIN TRAN;
                UPDATE seo_page_recommendations
                SET recommendation_type = @RecommendationType, priority = @Priority, status = @Status, source = @Source, title = @Title, description = @Description,
                    suggested_action = @SuggestedAction, details = @Details, tags_json = @TagsJson, finding_ids_json = @FindingIdsJson, ai_suggestion_json = @AiSuggestionJson, assigned_user_id = @AssignedUserId,
                    current_version = @CurrentVersion, updated_by = @UpdatedBy, updated_at = @UpdatedAt
                WHERE id = @Id AND organization_id = @OrganizationId AND current_version = @expectedVersion AND deleted_at IS NULL;
                IF @@ROWCOUNT = 0
                BEGIN ROLLBACK; SELECT 0; RETURN; END;
                """ + WriteHistory + " COMMIT; SELECT 1;",
                Params(u, v, expectedVersion), ct);
            return saved == 1;
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return false; // a concurrent writer took the same version number: history is never overwritten, the caller reloads
        }
    }

    public async Task<bool> SoftDeleteAsync(Guid organizationId, Guid id, Guid? actorUserId, DateTimeOffset now, CancellationToken ct = default)
    {
        var deleted = await _db.QuerySingleOrDefaultAsync<int>(
            """
            SET XACT_ABORT ON;
            BEGIN TRAN;
            DECLARE @websiteId UNIQUEIDENTIFIER;
            UPDATE seo_page_recommendations SET deleted_at = @now, updated_at = @now, updated_by = @actorUserId, @websiteId = website_id
            WHERE id = @id AND organization_id = @organizationId AND deleted_at IS NULL;
            IF @@ROWCOUNT = 0
            BEGIN ROLLBACK; SELECT 0; RETURN; END;
            INSERT INTO seo_page_recommendation_audit (id, organization_id, website_id, recommendation_id, action, actor_user_id, details, occurred_at)
            VALUES (NEWID(), @organizationId, @websiteId, @id, N'Deleted', @actorUserId, N'Recommendation deleted (history retained)', @now);
            COMMIT; SELECT 1;
            """, new { organizationId, id, actorUserId, now }, ct);
        return deleted == 1;
    }

    public Task<IReadOnlyList<RecommendationVersionRow>> ListVersionsAsync(Guid organizationId, Guid recommendationId, CancellationToken ct = default) =>
        _db.QueryAsync<RecommendationVersionRow>(
            """
            SELECT id, recommendation_id, version_number, previous_json, content_json, status, change_summary, change_source, changed_by, changed_at, ai_generation_id
            FROM seo_page_recommendation_versions
            WHERE organization_id = @organizationId AND recommendation_id = @recommendationId
            ORDER BY version_number DESC
            """, new { organizationId, recommendationId }, ct);

    public Task<RecommendationVersionRow?> GetVersionAsync(Guid organizationId, Guid recommendationId, Guid versionId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<RecommendationVersionRow>(
            """
            SELECT id, recommendation_id, version_number, previous_json, content_json, status, change_summary, change_source, changed_by, changed_at, ai_generation_id
            FROM seo_page_recommendation_versions
            WHERE organization_id = @organizationId AND recommendation_id = @recommendationId AND id = @versionId
            """, new { organizationId, recommendationId, versionId }, ct);

    public Task<IReadOnlyList<RecommendationAuditRow>> ListAuditAsync(Guid organizationId, Guid recommendationId, CancellationToken ct = default) =>
        _db.QueryAsync<RecommendationAuditRow>(
            """
            SELECT id, action, actor_user_id, details, occurred_at
            FROM seo_page_recommendation_audit
            WHERE organization_id = @organizationId AND recommendation_id = @recommendationId
            ORDER BY occurred_at DESC, id
            """, new { organizationId, recommendationId }, ct);

    private static object Params(RecommendationRow r, RecommendationVersionWrite v, int expectedVersion = 0) => new
    {
        r.Id, r.OrganizationId, r.WebsiteId, r.CrawlJobId, r.CrawlPageId, r.PageUrl, r.RecommendationType, r.RuleCode, r.Priority, r.Status, r.Source, r.Title, r.Description,
        r.SuggestedAction, r.Details, r.TagsJson, r.FindingIdsJson, r.EvidenceJson, r.AiSuggestionJson, r.AssignedUserId, r.Fingerprint, r.CurrentVersion, r.CreatedBy, r.UpdatedBy, r.CreatedAt, r.UpdatedAt,
        expectedVersion,
        versionId = v.VersionId, versionNumber = v.VersionNumber, previousJson = v.PreviousJson, contentJson = v.ContentJson, versionStatus = v.Status, summary = v.Summary,
        changeSource = v.ChangeSource, changedBy = v.ChangedBy, changedAt = v.ChangedAt, aiGenerationId = v.AiGenerationId, auditAction = v.AuditAction, auditDetails = v.AuditDetails
    };

    private static string? Like(string? search)
    {
        if (string.IsNullOrWhiteSpace(search)) return null;
        var escaped = search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");
        return $"%{escaped}%";
    }
}
