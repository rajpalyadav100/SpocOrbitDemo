using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Technical;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// DG-ON-004: Dapper access for the Technical SEO engine. <c>seo_technical_rules</c> is global (read-only here); overrides and
/// evaluations filter <c>organization_id</c>; crawl pages and page facts are reached through <c>crawl_jobs</c> (no tenant column of their own).
/// All user input is a parameter; SQL text is constant.
/// </summary>
public sealed class TechnicalSeoRepository : ITechnicalSeoRepository
{
    private readonly DapperDataAccess _db;
    public TechnicalSeoRepository(DapperDataAccess db) => _db = db;

    public Task<IReadOnlyList<TechnicalRuleRow>> ListRuleDefinitionsAsync(CancellationToken ct = default) =>
        _db.QueryAsync<TechnicalRuleRow>(
            """
            SELECT rule_code AS RuleCode, rule_name AS RuleName, category AS Category, description AS Description,
                   default_severity AS DefaultSeverity, rule_version AS RuleVersion, is_enabled AS IsEnabled,
                   configuration_json AS ConfigurationJson, recommendation_template AS RecommendationTemplate
            FROM (SELECT *, ROW_NUMBER() OVER (PARTITION BY rule_code ORDER BY created_at DESC, rule_version DESC) AS rn
                  FROM seo_technical_rules) r
            WHERE r.rn = 1
            ORDER BY rule_code
            """, null, ct);

    public Task<IReadOnlyList<TechnicalRuleOverrideRow>> ListOverridesAsync(Guid organizationId, CancellationToken ct = default) =>
        _db.QueryAsync<TechnicalRuleOverrideRow>(
            """
            SELECT rule_code AS RuleCode, is_enabled AS IsEnabled, severity AS Severity, configuration_json AS ConfigurationJson
            FROM seo_technical_rule_overrides
            WHERE organization_id = @organizationId
            ORDER BY rule_code
            """, new { organizationId }, ct);

    public Task UpsertOverrideAsync(Guid organizationId, string ruleCode, bool isEnabled, int? severity, string? configurationJson,
        DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            MERGE seo_technical_rule_overrides WITH (HOLDLOCK) AS t
            USING (SELECT @organizationId AS organization_id, @ruleCode AS rule_code) AS s
                ON t.organization_id = s.organization_id AND t.rule_code = s.rule_code
            WHEN MATCHED THEN
                UPDATE SET is_enabled = @isEnabled, severity = @severity, configuration_json = @configurationJson, updated_at = @now
            WHEN NOT MATCHED THEN
                INSERT (id, organization_id, rule_code, is_enabled, severity, configuration_json, updated_at)
                VALUES (@id, @organizationId, @ruleCode, @isEnabled, @severity, @configurationJson, @now);
            """,
            new { id = Guid.NewGuid(), organizationId, ruleCode, isEnabled, severity, configurationJson, now }, ct);

    public Task<IReadOnlyList<TechnicalPageRow>> LoadPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max,
        CancellationToken ct = default) =>
        _db.QueryAsync<TechnicalPageRow>(
            """
            SELECT TOP (@max) p.id AS CrawlPageId, p.url AS Url, p.final_url AS FinalUrl, p.status AS CrawlStatus,
                   p.status_code AS StatusCode, p.content_type AS ContentType, p.response_bytes AS ResponseBytes,
                   p.skipped_reason AS SkippedReason, p.redirect_chain_json AS RedirectChainJson,
                   pf.extraction_status AS ExtractionStatus, pf.page_title AS PageTitle, pf.meta_description AS MetaDescription,
                   pf.canonical_url AS CanonicalUrl, pf.robots_meta AS RobotsMeta, pf.x_robots_tag AS XRobotsTag,
                   pf.headings_json AS HeadingsJson, pf.images_json AS ImagesJson, pf.links_json AS LinksJson,
                   pf.response_headers_json AS ResponseHeadersJson, pf.hreflang_json AS HreflangJson,
                   pf.insecure_resources_json AS InsecureResourcesJson, p.discovery_source AS DiscoverySource
            FROM crawl_pages p
            JOIN crawl_jobs j ON j.id = p.crawl_job_id
            LEFT JOIN SEO_PageFacts pf ON pf.crawl_page_id = p.id
            WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId
            ORDER BY p.url, p.id
            """, new { organizationId, websiteId, crawlJobId, max }, ct);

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

    // Same MERGE contract as SeoFindingRepository.UpsertAsync (unique (website_id, fingerprint); Resolved recurs -> Open + regressed,
    // Ignored stays ignored) plus rule_version on insert. A recurring finding keeps the version that first produced it, so a later
    // rule change never silently rewrites history.
    public Task UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category,
        int severity, string url, string? evidence, string description, string fingerprint, CancellationToken ct = default) =>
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

    public Task InsertEvaluationAsync(Guid organizationId, Guid websiteId, TechnicalEvaluationRow r, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            INSERT INTO seo_technical_evaluations
                (id, organization_id, website_id, crawl_job_id, rule_set_version, status, rules_evaluated, pages_analyzed,
                 errors, warnings, info, indexability_score, results_json, started_at, completed_at)
            VALUES
                (@Id, @organizationId, @websiteId, @CrawlJobId, @RuleSetVersion, @Status, @RulesEvaluated, @PagesAnalyzed,
                 @Errors, @Warnings, @Info, @IndexabilityScore, @ResultsJson, @StartedAt, @CompletedAt)
            """,
            new
            {
                r.Id, organizationId, websiteId, r.CrawlJobId, r.RuleSetVersion, r.Status, r.RulesEvaluated, r.PagesAnalyzed,
                r.Errors, r.Warnings, r.Info, r.IndexabilityScore, r.ResultsJson, r.StartedAt, r.CompletedAt
            }, ct);

    private const string EvaluationColumns =
        """
        id AS Id, crawl_job_id AS CrawlJobId, rule_set_version AS RuleSetVersion, status AS Status, rules_evaluated AS RulesEvaluated,
        pages_analyzed AS PagesAnalyzed, errors AS Errors, warnings AS Warnings, info AS Info, indexability_score AS IndexabilityScore,
        results_json AS ResultsJson, started_at AS StartedAt, completed_at AS CompletedAt
        """;

    public Task<TechnicalEvaluationRow?> GetLatestEvaluationAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId,
        CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<TechnicalEvaluationRow>(
            $"""
             SELECT TOP (1) {EvaluationColumns}
             FROM seo_technical_evaluations
             WHERE organization_id = @organizationId AND website_id = @websiteId AND (@crawlJobId IS NULL OR crawl_job_id = @crawlJobId)
             ORDER BY completed_at DESC, id
             """, new { organizationId, websiteId, crawlJobId }, ct);

    public Task<IReadOnlyList<TechnicalEvaluationRow>> ListLatestPerJobAsync(Guid organizationId, Guid websiteId, int take,
        CancellationToken ct = default) =>
        _db.QueryAsync<TechnicalEvaluationRow>(
            $"""
             WITH ranked AS (
                 SELECT *, ROW_NUMBER() OVER (PARTITION BY crawl_job_id ORDER BY completed_at DESC, id) AS rn
                 FROM seo_technical_evaluations
                 WHERE organization_id = @organizationId AND website_id = @websiteId)
             SELECT TOP (@take) {EvaluationColumns}
             FROM ranked
             WHERE rn = 1
             ORDER BY completed_at DESC, id
             """, new { organizationId, websiteId, take }, ct);

    /// <summary>GAP-24: finding counts and the unified status of each TECH rule on the website.</summary>
    public Task<IReadOnlyList<OnPageRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QueryAsync<OnPageRuleStatusRow>(OnPageRuleStatusSql.ListRuleStatuses("f.rule_code LIKE N'TECH-%'"), new { organizationId, websiteId }, ct);
}
