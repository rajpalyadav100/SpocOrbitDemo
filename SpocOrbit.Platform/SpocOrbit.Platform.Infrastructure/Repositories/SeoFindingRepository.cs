using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

public sealed class SeoFindingRepository : ISeoFindingRepository
{
    private readonly DapperDataAccess _db;
    public SeoFindingRepository(DapperDataAccess db) => _db = db;

    public Task UpsertAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, string ruleCode, int category,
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
                    -- a resolved finding that recurs re-opens and is flagged as regressed (a fresh
                    -- Resolved→Open transition is a meaningfully different signal than "still open");
                    -- ignored stays ignored, and regressed_at is left untouched for any other transition
                    status = CASE WHEN t.status = 1 THEN 0 ELSE t.status END,
                    regressed_at = CASE WHEN t.status = 1 THEN SYSDATETIMEOFFSET() ELSE t.regressed_at END,
                    resolution_id = CASE WHEN t.status = 1 THEN NULL ELSE t.resolution_id END,
                    last_seen_at = SYSDATETIMEOFFSET(),
                    updated_at = SYSDATETIMEOFFSET()
            WHEN NOT MATCHED THEN
                INSERT (id, organization_id, website_id, crawl_job_id, rule_code, category, severity, url, evidence, description, fingerprint, status)
                VALUES (@id, @organizationId, @websiteId, @crawlJobId, @ruleCode, @category, @severity, @url, @evidence, @description, @fingerprint, 0);

            {ResolutionSql.ReopenAfterScan}
            """,
            new
            {
                id = Guid.NewGuid(), organizationId, websiteId, crawlJobId, ruleCode, category, severity,
                url, evidence, description, fingerprint
            }, ct);

    public Task<IReadOnlyList<SeoFindingRow>> ListAsync(Guid organizationId, Guid websiteId,
        SeoCategory? category, SeoSeverity? severity, FindingStatus? status, CancellationToken ct = default) =>
        _db.QueryAsync<SeoFindingRow>(
            """
            SELECT id AS Id, rule_code AS RuleCode, category AS Category, severity AS Severity, url AS Url,
                   evidence AS Evidence, description AS Description, status AS Status,
                   first_seen_at AS FirstSeenAt, last_seen_at AS LastSeenAt
            FROM seo_findings
            WHERE organization_id = @organizationId AND website_id = @websiteId
              AND (@category IS NULL OR category = @category)
              AND (@severity IS NULL OR severity = @severity)
              AND (@status   IS NULL OR status   = @status)
            ORDER BY severity DESC, rule_code, url
            """,
            new
            {
                organizationId, websiteId,
                category = (int?)category, severity = (int?)severity, status = (int?)status
            }, ct);

    // DG-ON-001-BE: same "current" rule as ProblemRepository (Open, and part of the latest classified crawl or never classified).
    // GAP-05: superseded (duplicate) rule codes are not part of the current set, so each check is counted once by its owner.
    private static readonly string CurrentPredicate =
        $"status = 0 AND (is_current = 1 OR change_status IS NULL) AND {SeoRuleOwnershipSql.NotSuperseded("rule_code")}";

    public Task<IReadOnlyList<SeoSeverityCountRow>> GetCurrentSeverityCountsAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QueryAsync<SeoSeverityCountRow>(
            $"""
            SELECT severity AS Severity, COUNT(*) AS FindingCount
            FROM seo_findings
            WHERE organization_id = @organizationId AND website_id = @websiteId AND {CurrentPredicate}
            GROUP BY severity
            ORDER BY severity DESC
            """,
            new { organizationId, websiteId }, ct);

    public Task<IReadOnlyList<SeoTopRuleRow>> GetTopRulesAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default) =>
        _db.QueryAsync<SeoTopRuleRow>(
            $"""
            SELECT TOP (@take) rule_code AS RuleCode, MAX(category) AS Category, MAX(severity) AS Severity,
                   COUNT(DISTINCT url) AS PagesAffected
            FROM seo_findings
            WHERE organization_id = @organizationId AND website_id = @websiteId AND {CurrentPredicate}
            GROUP BY rule_code
            ORDER BY COUNT(DISTINCT url) DESC, MAX(severity) DESC, rule_code
            """,
            new { organizationId, websiteId, take }, ct);

    public Task<IReadOnlyList<SeoTopPageRow>> GetTopPagesAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default) =>
        _db.QueryAsync<SeoTopPageRow>(
            $"""
            SELECT TOP (@take) url AS Url, COUNT(*) AS IssueCount
            FROM seo_findings
            WHERE organization_id = @organizationId AND website_id = @websiteId AND {CurrentPredicate}
            GROUP BY url
            ORDER BY COUNT(*) DESC, url
            """,
            new { organizationId, websiteId, take }, ct);

    public Task<IReadOnlyList<SeoFindingRow>> ListRecentCurrentAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default) =>
        _db.QueryAsync<SeoFindingRow>(
            $"""
            SELECT TOP (@take) id AS Id, rule_code AS RuleCode, category AS Category, severity AS Severity, url AS Url,
                   evidence AS Evidence, description AS Description, status AS Status,
                   first_seen_at AS FirstSeenAt, last_seen_at AS LastSeenAt
            FROM seo_findings
            WHERE organization_id = @organizationId AND website_id = @websiteId AND {CurrentPredicate}
            ORDER BY last_seen_at DESC, id
            """,
            new { organizationId, websiteId, take }, ct);

    public async Task<SeoFindingRow?> GetByIdAsync(Guid organizationId, Guid websiteId, Guid findingId, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<SeoFindingRow>(
            """
            SELECT id AS Id, rule_code AS RuleCode, category AS Category, severity AS Severity, url AS Url,
                   evidence AS Evidence, description AS Description, status AS Status,
                   first_seen_at AS FirstSeenAt, last_seen_at AS LastSeenAt
            FROM seo_findings
            WHERE id = @findingId AND organization_id = @organizationId AND website_id = @websiteId
            """,
            new { findingId, organizationId, websiteId }, ct);

        return rows.FirstOrDefault();
    }

    public async Task<SeoFindingRow?> UpdateStatusAsync(Guid organizationId, Guid websiteId, Guid findingId,
        FindingStatus status, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<SeoFindingRow>(
            $"""
            UPDATE seo_findings
            -- Any explicit user action (reopen/ignore) acknowledges the regression, if any. Leaving Resolved drops the resolution link.
            SET status = @status, regressed_at = NULL, resolution_id = NULL, updated_at = SYSDATETIMEOFFSET()
            OUTPUT inserted.id AS Id, inserted.rule_code AS RuleCode, inserted.category AS Category,
                   inserted.severity AS Severity, inserted.url AS Url, inserted.evidence AS Evidence,
                   inserted.description AS Description, inserted.status AS Status,
                   inserted.first_seen_at AS FirstSeenAt, inserted.last_seen_at AS LastSeenAt
            WHERE id = @findingId AND organization_id = @organizationId AND website_id = @websiteId;

            {ResolutionSql.ReopenAfterStatusChange}
            """,
            new { findingId, organizationId, websiteId, status = (int)status }, ct);

        return rows.FirstOrDefault();
    }
}
