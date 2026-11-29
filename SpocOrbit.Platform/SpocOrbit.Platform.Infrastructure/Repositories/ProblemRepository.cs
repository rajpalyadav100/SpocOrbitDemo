using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>DG-PROB-001 / BE-PROB-001: reuses seo_findings/a11y_findings directly (no new table) via a UNION ALL.
/// Both source branches are projected onto the same shape so they can share one WHERE/ORDER/OFFSET.
/// A finding is part of the "current" set when its crawl was classified as current (is_current = 1) or it has
/// not been classified yet (change_status IS NULL — legacy rows keep showing until their website's next crawl).</summary>
public sealed class ProblemRepository : IProblemRepository
{
    private readonly DapperDataAccess _db;
    private readonly ProblemsOptions _options;

    public ProblemRepository(DapperDataAccess db, ProblemsOptions options)
    {
        _db = db;
        _options = options;
    }

    // problem_status codes (kept in sync with Domain.Enum.ProblemStatus): New=0, Confirmed=1,
    // Regressed=2, Resolved=3, Ignored=4. A resolved/ignored finding is never "new" or "regressed"
    // regardless of first/last-seen timing — status wins.
    // Takes the table alias because "status" is ambiguous once joined against websites (which also
    // has its own status column, WebsiteStatus) — a bare "status" threw an ambiguous-column error,
    // so every reference here is explicitly qualified.
    private static string ProblemStatusCaseFor(string alias) =>
        $"""
         CASE WHEN {alias}.status = 1 THEN 3
              WHEN {alias}.status = 2 THEN 4
              WHEN {alias}.regressed_at IS NOT NULL THEN 2
              WHEN {alias}.first_seen_at = {alias}.last_seen_at THEN 0
              ELSE 1 END
         """;

    // seo_findings.category is stored as SeoCategory (int); a11y findings don't have SEO-style
    // categories, so they're all just "Accessibility" — gives both sources one filterable, readable
    // category column without coupling the dashboard to either scanner's category enum.
    // (No alias needed: "category" only exists on seo_findings, not on websites — not ambiguous.)
    private static readonly string SeoCategoryCase =
        """
        CASE category WHEN 0 THEN 'Content' WHEN 1 THEN 'Indexability' WHEN 2 THEN 'Links'
             WHEN 3 THEN 'Media' WHEN 4 THEN 'Security' WHEN 5 THEN 'StructuredData'
             WHEN 6 THEN 'CanonicalRedirects' ELSE 'Content' END
        """;

    private static readonly string UnionCte =
        $"""
         WITH problems AS (
             SELECT 'Seo' AS source, sf.id, sf.website_id, w.name AS website_name, sf.rule_code,
                    {SeoCategoryCase} AS category, sf.severity, sf.url, sf.description, sf.status,
                    ({ProblemStatusCaseFor("sf")}) AS problem_status,
                    sf.first_seen_at, sf.last_seen_at,
                    sf.change_status, sf.consecutive_crawls,
                    CAST('Automated' AS NVARCHAR(20)) AS review_type, CAST(1 AS INT) AS occurrences
             FROM seo_findings sf
             JOIN websites w ON w.id = sf.website_id
             WHERE sf.organization_id = @organizationId
               AND (sf.is_current = 1 OR sf.change_status IS NULL)
               AND {SeoRuleOwnershipSql.NotSuperseded("sf.rule_code")}
               AND (@excludeArchived = 0 OR w.status <> 2)
             UNION ALL
             SELECT 'Accessibility' AS source, af.id, af.website_id, w.name AS website_name, af.platform_rule_code,
                    'Accessibility' AS category, af.severity, af.url, af.description, af.status,
                    ({ProblemStatusCaseFor("af")}) AS problem_status,
                    af.first_seen_at, af.last_seen_at,
                    af.change_status, af.consecutive_crawls,
                    af.review_type, ISNULL(af.element_count, 1) AS occurrences
             FROM a11y_findings af
             JOIN websites w ON w.id = af.website_id
             WHERE af.organization_id = @organizationId
               AND (af.is_current = 1 OR af.change_status IS NULL)
               AND (@excludeArchived = 0 OR w.status <> 2)
         )
         """;

    // Every filter is optional. "has*" flags avoid depending on how an empty IN list is expanded.
    // @defaultCurrent = 1 → with no explicit change filter, Resolved is left out (the "current problems" view).
    private const string FilterWhere =
        """
        WHERE (@hasWebsites = 0 OR website_id IN @websiteIds)
          AND (@websiteId IS NULL OR website_id = @websiteId)
          AND (@source    IS NULL OR source = @source)
          AND (@hasSources = 0 OR source IN @sources)
          AND (@category  IS NULL OR category = @category)
          AND (@severity  IS NULL OR severity = @severity)
          AND (@hasSeverities = 0 OR severity IN @severities)
          AND (@status    IS NULL OR problem_status = @status)
          AND (@hasWorkflow = 0 OR status IN @workflowStatuses)
          AND ((@hasChanges = 1 AND change_status IN @changes)
               OR (@hasChanges = 0 AND (@defaultCurrent = 0 OR ((change_status IS NULL OR change_status <> 'Resolved') AND (@hasWorkflow = 1 OR status <> 1)))))
          AND (@hasRules = 0 OR rule_code IN @ruleCodes)
          AND (@reviewType IS NULL OR review_type = @reviewType)
          AND (@search IS NULL OR url LIKE '%' + @search + '%'
               OR description LIKE '%' + @search + '%' OR rule_code LIKE '%' + @search + '%'
               OR website_name LIKE '%' + @search + '%'
               OR (@hasTitleCodes = 1 AND rule_code IN @titleCodes))
        """;

    // Allowlisted sort keys → CTE column (never interpolate raw client input into SQL).
    private static readonly Dictionary<string, string> SortColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["severity"] = "severity",
        ["firstSeen"] = "first_seen_at",
        ["website"] = "website_name",
        ["category"] = "category",
        ["rule"] = "rule_code",
        ["url"] = "url",
        ["occurrences"] = "occurrences",
        ["change"] = "change_status"
    };

    private static string OrderBy(string? sort)
    {
        var parts = new List<string>();
        foreach (var token in (sort ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var desc = token.StartsWith('-');
            if (SortColumns.TryGetValue(desc ? token[1..] : token, out var column))
                parts.Add(column + (desc ? " DESC" : " ASC"));
        }

        // Default keeps the pre-existing ordering; the id tie-breaker makes paging stable.
        if (parts.Count == 0) parts.AddRange(new[] { "severity DESC", "last_seen_at DESC" });
        parts.Add("id ASC");
        return string.Join(", ", parts);
    }

    private static object Args(Guid organizationId, ProblemFilters f, bool defaultCurrent, int? offset = null,
        int? pageSize = null, int? countLimit = null)
    {
        var websiteIds = f.WebsiteIds?.ToArray() ?? Array.Empty<Guid>();
        var sources = f.Sources?.Select(s => s.ToString()).ToArray() ?? Array.Empty<string>();
        var severities = f.Severities?.Select(s => (int)s).ToArray() ?? Array.Empty<int>();
        var changes = f.Changes?.ToArray() ?? Array.Empty<string>();
        var workflow = f.WorkflowStatuses?.Select(s => (int)s).ToArray() ?? Array.Empty<int>();
        var rules = f.RuleCodes?.ToArray() ?? Array.Empty<string>();
        var titleCodes = f.TitleRuleCodes?.ToArray() ?? Array.Empty<string>();

        return new
        {
            organizationId,
            // Archived websites are excluded unless the caller named one explicitly.
            excludeArchived = f.WebsiteId is null && websiteIds.Length == 0 ? 1 : 0,
            hasWebsites = websiteIds.Length > 0 ? 1 : 0, websiteIds,
            websiteId = f.WebsiteId,
            source = f.Source?.ToString(),
            hasSources = sources.Length > 0 ? 1 : 0, sources,
            category = f.Category,
            severity = (int?)f.Severity,
            hasSeverities = severities.Length > 0 ? 1 : 0, severities,
            status = (int?)f.Status,
            hasWorkflow = workflow.Length > 0 ? 1 : 0, workflowStatuses = workflow,
            hasChanges = changes.Length > 0 ? 1 : 0, changes,
            defaultCurrent = defaultCurrent ? 1 : 0,
            hasRules = rules.Length > 0 ? 1 : 0, ruleCodes = rules,
            reviewType = f.ReviewType,
            search = string.IsNullOrWhiteSpace(f.Search) ? null : f.Search,
            hasTitleCodes = titleCodes.Length > 0 ? 1 : 0, titleCodes,
            offset = offset ?? 0,
            pageSize = pageSize ?? 0,
            countLimit = countLimit ?? 0
        };
    }

    public async Task<(IReadOnlyList<ProblemRow> Items, long TotalCount)> ListAsync(
        Guid organizationId, ProblemFilters filters, PageRequest page, int countCap, CancellationToken ct = default)
    {
        var args = Args(organizationId, filters, defaultCurrent: true, page.Offset, page.PageSize, countCap + 1);
        var timeout = _options.StatementTimeoutSeconds;

        // Count is capped (TOP countCap+1) so a huge result set never costs a full count.
        var total = await _db.QuerySingleOrDefaultAsync<int>(
            $"""
             {UnionCte}
             SELECT COUNT(*) FROM (SELECT TOP (@countLimit) 1 AS x FROM problems {FilterWhere}) c
             """,
            args, ct, "Problems.Count", timeout);

        var rows = await _db.QueryAsync<ProblemRow>(
            $"""
             {UnionCte}
             SELECT source AS Source, id AS Id, website_id AS WebsiteId, website_name AS WebsiteName,
                    rule_code AS RuleCode, category AS Category, severity AS Severity, url AS Url,
                    description AS Description, status AS Status, problem_status AS ProblemStatus,
                    first_seen_at AS FirstSeenAt, last_seen_at AS LastSeenAt,
                    change_status AS ChangeStatus, consecutive_crawls AS ConsecutiveCrawls,
                    review_type AS ReviewType, occurrences AS Occurrences
             FROM problems
             {FilterWhere}
             ORDER BY {OrderBy(filters.Sort)}
             OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
             """,
            args, ct, "Problems.List", timeout);

        return (rows, total);
    }

    public async Task<ProblemSummaryRow> GetSummaryAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default)
    {
        // Deliberately scoped only by org/website, not by the table's other filters — the summary
        // cards are the stable "big picture", independent of whatever the table below is filtered to.
        var rows = await _db.QueryAsync<ProblemSummaryRow>(
            $"""
             {UnionCte}
             SELECT
                 COUNT(*) AS Total,
                 ISNULL(SUM(CASE WHEN problem_status = 0 THEN 1 ELSE 0 END), 0) AS New,
                 ISNULL(SUM(CASE WHEN problem_status = 1 THEN 1 ELSE 0 END), 0) AS Confirmed,
                 ISNULL(SUM(CASE WHEN problem_status = 2 THEN 1 ELSE 0 END), 0) AS Regressed,
                 ISNULL(SUM(CASE WHEN problem_status = 3 THEN 1 ELSE 0 END), 0) AS Resolved,
                 ISNULL(SUM(CASE WHEN problem_status = 4 THEN 1 ELSE 0 END), 0) AS Ignored,
                 ISNULL(SUM(CASE WHEN severity = 2 THEN 1 ELSE 0 END), 0) AS Errors,
                 ISNULL(SUM(CASE WHEN severity = 1 THEN 1 ELSE 0 END), 0) AS Warnings,
                 ISNULL(SUM(CASE WHEN severity = 0 THEN 1 ELSE 0 END), 0) AS Infos
             FROM problems
             WHERE (@websiteId IS NULL OR website_id = @websiteId)
             """,
            new { organizationId, websiteId, excludeArchived = websiteId is null ? 1 : 0 }, ct,
            "Problems.Summary", _options.StatementTimeoutSeconds);

        return rows.FirstOrDefault() ?? new ProblemSummaryRow();
    }

    public async Task<ProblemOverviewRows> GetOverviewAsync(Guid organizationId, ProblemFilters filters, CancellationToken ct = default)
    {
        var args = Args(organizationId, filters, defaultCurrent: false);
        var timeout = _options.StatementTimeoutSeconds;

        var groups = await _db.QueryAsync<ProblemOverviewGroupRow>(
            $"""
             {UnionCte}
             SELECT severity AS Severity, source AS Source, change_status AS ChangeStatus, review_type AS ReviewType,
                    COUNT(*) AS ProblemCount
             FROM problems
             {FilterWhere}
             GROUP BY severity, source, change_status, review_type
             """,
            args, ct, "Problems.Overview", timeout);

        var top = await _db.QueryAsync<ProblemWebsiteCountRow>(
            $"""
             {UnionCte}
             SELECT TOP (5) website_id AS WebsiteId, MAX(website_name) AS WebsiteName,
                    SUM(CASE WHEN severity = 2 THEN 1 ELSE 0 END) AS Errors,
                    SUM(CASE WHEN severity = 1 THEN 1 ELSE 0 END) AS Warnings,
                    COUNT(*) AS Total
             FROM problems
             {FilterWhere}
               AND (change_status IS NULL OR change_status <> 'Resolved')
             GROUP BY website_id
             ORDER BY SUM(CASE WHEN severity = 2 THEN 1 ELSE 0 END) DESC, COUNT(*) DESC, website_id
             """,
            args, ct, "Problems.TopWebsites", timeout);

        var websites = await _db.QueryAsync<ProblemWebsiteScanRow>(
            """
            SELECT w.id AS WebsiteId, MAX(cj.completed_at) AS LastCompletedAt
            FROM websites w
            LEFT JOIN crawl_jobs cj ON cj.website_id = w.id AND cj.status = 2
            WHERE w.organization_id = @organizationId
              AND (@excludeArchived = 0 OR w.status <> 2)
              AND (@hasWebsites = 0 OR w.id IN @websiteIds)
              AND (@websiteId IS NULL OR w.id = @websiteId)
            GROUP BY w.id
            """,
            args, ct, "Problems.WebsiteScans", timeout);

        var withProblems = await _db.QuerySingleOrDefaultAsync<int>(
            $"""
             {UnionCte}
             SELECT COUNT(DISTINCT website_id) FROM problems
             {FilterWhere}
               AND (change_status IS NULL OR change_status <> 'Resolved')
             """,
            args, ct, "Problems.WebsitesWithProblems", timeout);

        return new ProblemOverviewRows(groups, top, websites, withProblems);
    }

    public async Task<ProblemDetailRow?> GetDetailAsync(Guid organizationId, ProblemSource source, Guid findingId, CancellationToken ct = default)
    {
        // Two straight (non-unioned) lookups by source — cheaper and simpler than routing a single
        // finding through the full UNION, and the source is already known from the route.
        if (source == ProblemSource.Seo)
        {
            var rows = await _db.QueryAsync<ProblemDetailRow>(
                $"""
                 SELECT 'Seo' AS Source, sf.id AS Id, sf.website_id AS WebsiteId, w.name AS WebsiteName,
                        sf.rule_code AS RuleCode, {SeoCategoryCase} AS Category, sf.severity AS Severity,
                        sf.url AS Url, sf.description AS Description, sf.status AS Status,
                        ({ProblemStatusCaseFor("sf")}) AS ProblemStatus, sf.first_seen_at AS FirstSeenAt, sf.last_seen_at AS LastSeenAt,
                        sf.evidence AS Evidence, NULL AS Selector, NULL AS HelpUrl, NULL AS Impact, CAST(0 AS BIT) AS NeedsManualReview,
                        NULL AS AxeRuleId,
                        sf.change_status AS ChangeStatus, sf.consecutive_crawls AS ConsecutiveCrawls,
                        CAST('Automated' AS NVARCHAR(20)) AS ReviewType, CAST(1 AS INT) AS Occurrences,
                        sf.fingerprint AS Fingerprint,
                        CAST(CASE WHEN sf.is_current = 1 OR sf.change_status IS NULL THEN 1 ELSE 0 END AS BIT) AS IsCurrent,
                        NULL AS EvidenceJson
                 FROM seo_findings sf
                 JOIN websites w ON w.id = sf.website_id
                 WHERE sf.id = @findingId AND sf.organization_id = @organizationId
                 """,
                new { organizationId, findingId }, ct, "Problems.Detail", _options.StatementTimeoutSeconds);
            return rows.FirstOrDefault();
        }
        else
        {
            var rows = await _db.QueryAsync<ProblemDetailRow>(
                $"""
                 SELECT 'Accessibility' AS Source, af.id AS Id, af.website_id AS WebsiteId, w.name AS WebsiteName,
                        af.platform_rule_code AS RuleCode, 'Accessibility' AS Category, af.severity AS Severity,
                        af.url AS Url, af.description AS Description, af.status AS Status,
                        ({ProblemStatusCaseFor("af")}) AS ProblemStatus, af.first_seen_at AS FirstSeenAt, af.last_seen_at AS LastSeenAt,
                        af.evidence AS Evidence, af.selector AS Selector, af.help_url AS HelpUrl,
                        CASE af.impact WHEN 0 THEN 'Minor' WHEN 1 THEN 'Moderate' WHEN 2 THEN 'Serious' WHEN 3 THEN 'Critical' END AS Impact,
                        af.needs_manual_review AS NeedsManualReview, af.axe_rule_id AS AxeRuleId,
                        af.change_status AS ChangeStatus, af.consecutive_crawls AS ConsecutiveCrawls,
                        af.review_type AS ReviewType, ISNULL(af.element_count, 1) AS Occurrences,
                        af.fingerprint AS Fingerprint,
                        CAST(CASE WHEN af.is_current = 1 OR af.change_status IS NULL THEN 1 ELSE 0 END AS BIT) AS IsCurrent,
                        af.evidence_json AS EvidenceJson
                 FROM a11y_findings af
                 JOIN websites w ON w.id = af.website_id
                 WHERE af.id = @findingId AND af.organization_id = @organizationId
                 """,
                new { organizationId, findingId }, ct, "Problems.Detail", _options.StatementTimeoutSeconds);
            return rows.FirstOrDefault();
        }
    }

    public Task<IReadOnlyList<ProblemHistoryRow>> GetHistoryAsync(Guid organizationId, Guid websiteId, ProblemSource source,
        string fingerprint, int take, CancellationToken ct = default) =>
        _db.QueryAsync<ProblemHistoryRow>(
            """
            SELECT TOP (@take) j.id AS CrawlJobId, j.completed_at AS CompletedAt,
                   CASE WHEN i.classification IS NULL OR i.classification = 'Resolved' THEN 'NotDetected'
                        WHEN i.classification = 'NotRechecked' THEN 'NotChecked'
                        ELSE 'Detected' END AS Detected
            FROM crawl_comparisons c
            JOIN crawl_jobs j ON j.id = c.crawl_job_id
            LEFT JOIN crawl_comparison_items i
                   ON i.comparison_id = c.id AND i.source = @source AND i.fingerprint = @fingerprint
            WHERE c.organization_id = @organizationId AND c.website_id = @websiteId AND j.completed_at IS NOT NULL
            ORDER BY j.completed_at DESC
            """,
            new { organizationId, websiteId, source = source.ToString(), fingerprint, take }, ct,
            "Problems.History", _options.StatementTimeoutSeconds);

    public Task<IReadOnlyList<ProblemRuleCodeRow>> ListRuleCodesAsync(Guid organizationId, CancellationToken ct = default) =>
        _db.QueryAsync<ProblemRuleCodeRow>(
            """
            SELECT DISTINCT 'Seo' AS Source, rule_code AS RuleCode FROM seo_findings WHERE organization_id = @organizationId
            UNION ALL
            SELECT DISTINCT 'Accessibility' AS Source, platform_rule_code AS RuleCode FROM a11y_findings WHERE organization_id = @organizationId
            """,
            new { organizationId }, ct, "Problems.RuleCodes", _options.StatementTimeoutSeconds);
}
