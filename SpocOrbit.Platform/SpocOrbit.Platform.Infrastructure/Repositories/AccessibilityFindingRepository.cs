using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

public sealed class AccessibilityFindingRepository : IAccessibilityFindingRepository
{
    private readonly DapperDataAccess _db;
    public AccessibilityFindingRepository(DapperDataAccess db) => _db = db;

    public Task UpsertAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, A11yFindingDraft d, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            $"""
            MERGE a11y_findings WITH (HOLDLOCK) AS t
            USING (SELECT @websiteId AS website_id, @fingerprint AS fingerprint) AS s
                ON t.website_id = s.website_id AND t.fingerprint = s.fingerprint
            WHEN MATCHED THEN
                UPDATE SET crawl_job_id = @crawlJobId,
                    impact = @impact,
                    severity = @severity,
                    url = @url,
                    selector = @selector,
                    evidence = @evidence,
                    description = @description,
                    help_url = @helpUrl,
                    needs_manual_review = @needsManualReview,
                    review_type = @reviewType,
                    tags = @tags,
                    element_count = @elementCount,
                    evidence_json = @evidenceJson,
                    -- a resolved finding that recurs re-opens and is flagged as regressed; ignored stays ignored
                    status = CASE WHEN t.status = 1 THEN 0 ELSE t.status END,
                    regressed_at = CASE WHEN t.status = 1 THEN SYSDATETIMEOFFSET() ELSE t.regressed_at END,
                    resolution_id = CASE WHEN t.status = 1 THEN NULL ELSE t.resolution_id END,
                    last_seen_at = SYSDATETIMEOFFSET(),
                    updated_at = SYSDATETIMEOFFSET()
            WHEN NOT MATCHED THEN
                INSERT (id, organization_id, website_id, crawl_job_id, axe_rule_id, platform_rule_code, impact, severity,
                        url, selector, evidence, description, help_url, needs_manual_review, fingerprint, status,
                        review_type, tags, element_count, evidence_json)
                VALUES (@id, @organizationId, @websiteId, @crawlJobId, @axeRuleId, @platformRuleCode, @impact, @severity,
                        @url, @selector, @evidence, @description, @helpUrl, @needsManualReview, @fingerprint, 0,
                        @reviewType, @tags, @elementCount, @evidenceJson);

            {ResolutionSql.ReopenAfterScan}
            """,
            new
            {
                id = Guid.NewGuid(), organizationId, websiteId, crawlJobId,
                axeRuleId = d.AxeRuleId, platformRuleCode = d.PlatformRuleCode, impact = d.Impact, severity = d.Severity,
                url = d.Url, selector = d.Selector, evidence = d.Evidence, description = d.Description, helpUrl = d.HelpUrl,
                needsManualReview = d.NeedsManualReview, fingerprint = d.Fingerprint, reviewType = d.ReviewType,
                tags = d.Tags, elementCount = d.ElementCount, evidenceJson = d.EvidenceJson
            }, ct);

    public Task DeleteStaleForPageAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string url,
        IReadOnlyCollection<string> keepFingerprints, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            DELETE FROM a11y_findings
            WHERE organization_id = @organizationId AND website_id = @websiteId AND crawl_job_id = @crawlJobId
              AND url = @url AND fingerprint NOT IN @keep
            """,
            new { organizationId, websiteId, crawlJobId, url, keep = keepFingerprints.ToArray() }, ct);

    private const string SelectColumns =
        """
        id AS Id, axe_rule_id AS AxeRuleId, platform_rule_code AS PlatformRuleCode, impact AS Impact,
        severity AS Severity, url AS Url, selector AS Selector, evidence AS Evidence, description AS Description,
        help_url AS HelpUrl, needs_manual_review AS NeedsManualReview, status AS Status,
        first_seen_at AS FirstSeenAt, last_seen_at AS LastSeenAt,
        review_type AS ReviewType, element_count AS ElementCount, crawl_job_id AS CrawlJobId, tags AS Tags
        """;

    // T-SQL OUTPUT needs the inserted. prefix on every column (UPDATE ... OUTPUT replaces RETURNING).
    private const string OutputColumns =
        """
        inserted.id AS Id, inserted.axe_rule_id AS AxeRuleId, inserted.platform_rule_code AS PlatformRuleCode,
        inserted.impact AS Impact, inserted.severity AS Severity, inserted.url AS Url, inserted.selector AS Selector,
        inserted.evidence AS Evidence, inserted.description AS Description, inserted.help_url AS HelpUrl,
        inserted.needs_manual_review AS NeedsManualReview, inserted.status AS Status,
        inserted.first_seen_at AS FirstSeenAt, inserted.last_seen_at AS LastSeenAt,
        inserted.review_type AS ReviewType, inserted.element_count AS ElementCount,
        inserted.crawl_job_id AS CrawlJobId, inserted.tags AS Tags
        """;

    // Shared WHERE for the list + its count. Rules are joined only for the WCAG level / principle filters.
    private const string ListFrom =
        """
        FROM a11y_findings f
        LEFT JOIN accessibility_rules r ON r.axe_rule_id = f.axe_rule_id
        WHERE f.organization_id = @organizationId AND f.website_id = @websiteId
          AND (@crawlJobId IS NULL OR f.crawl_job_id = @crawlJobId)
          AND (@severity IS NULL OR f.severity = @severity)
          AND (@status   IS NULL OR f.status   = @status)
          AND (@needsManualReview IS NULL OR f.needs_manual_review = @needsManualReview)
          AND (@reviewType IS NULL OR f.review_type = @reviewType)
          AND (@ruleCode IS NULL OR f.platform_rule_code = @ruleCode)
          AND (@url IS NULL OR f.url LIKE '%' + @url + '%')
          AND (@wcagLevel IS NULL OR r.wcag_level = @wcagLevel OR (@wcagLevel = 'BestPractice' AND r.is_best_practice = 1))
          AND (@principle IS NULL OR r.principle = @principle)
        """;

    // Allowlisted sort keys → column (never interpolate raw client input into SQL).
    private static readonly Dictionary<string, string> SortColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["severity"] = "f.severity",
        ["url"] = "f.url",
        ["elementCount"] = "f.element_count",
        ["ruleCode"] = "f.platform_rule_code",
        ["detectedAt"] = "f.last_seen_at"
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

        if (parts.Count == 0) parts.AddRange(new[] { "f.severity DESC", "f.url ASC" });
        parts.Add("f.id ASC"); // deterministic paging
        return string.Join(", ", parts);
    }

    public async Task<(IReadOnlyList<A11yFindingRow> Items, long TotalCount)> ListPagedAsync(Guid organizationId, Guid websiteId,
        A11yFindingFilter filter, PageRequest page, CancellationToken ct = default)
    {
        var args = new
        {
            organizationId, websiteId,
            crawlJobId = filter.CrawlJobId,
            severity = (int?)filter.Severity,
            status = (int?)filter.Status,
            needsManualReview = filter.NeedsManualReview,
            reviewType = filter.ReviewType,
            ruleCode = filter.RuleCode,
            url = filter.Url,
            wcagLevel = filter.WcagLevel,
            principle = filter.Principle,
            offset = page.Offset,
            pageSize = page.PageSize
        };

        var total = await _db.QuerySingleOrDefaultAsync<int>($"SELECT COUNT(*) {ListFrom}", args, ct);
        var items = await _db.QueryAsync<A11yFindingRow>(
            $"""
             SELECT {Prefixed(SelectColumns)}
             {ListFrom}
             ORDER BY {OrderBy(filter.Sort)}
             OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
             """,
            args, ct);

        return (items, total);
    }

    // The list query aliases the table as f, so every plain column in SelectColumns needs the prefix.
    private static string Prefixed(string columns) =>
        string.Join(", ", columns.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(c => "f." + c));

    public Task<A11yFindingSummary> GetCountsAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<A11yFindingSummary>(
            """
            SELECT COUNT(*) AS Total,
                   ISNULL(SUM(CASE WHEN severity = 2 THEN 1 ELSE 0 END), 0) AS Errors,
                   ISNULL(SUM(CASE WHEN severity = 1 THEN 1 ELSE 0 END), 0) AS Warnings,
                   ISNULL(SUM(CASE WHEN severity = 0 THEN 1 ELSE 0 END), 0) AS Infos,
                   ISNULL(SUM(CASE WHEN needs_manual_review = 1 THEN 1 ELSE 0 END), 0) AS NeedsManualReview
            FROM a11y_findings
            WHERE organization_id = @organizationId AND website_id = @websiteId
              AND (@crawlJobId IS NULL OR crawl_job_id = @crawlJobId)
            """,
            new { organizationId, websiteId, crawlJobId }, ct)!;

    public async Task<A11yFindingRow?> GetByIdAsync(Guid organizationId, Guid websiteId, Guid findingId, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<A11yFindingRow>(
            $"""
             SELECT {SelectColumns}
             FROM a11y_findings
             WHERE id = @findingId AND organization_id = @organizationId AND website_id = @websiteId
             """,
            new { findingId, organizationId, websiteId }, ct);

        return rows.FirstOrDefault();
    }

    public async Task<A11yFindingRow?> GetDetailAsync(Guid organizationId, Guid websiteId, Guid findingId, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<A11yFindingRow>(
            $"""
             SELECT {SelectColumns}, evidence_json AS EvidenceJson
             FROM a11y_findings
             WHERE id = @findingId AND organization_id = @organizationId AND website_id = @websiteId
             """,
            new { findingId, organizationId, websiteId }, ct);

        return rows.FirstOrDefault();
    }

    public Task<IReadOnlyList<A11ySummaryGroupRow>> GetSummaryGroupsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId,
        CancellationToken ct = default) =>
        _db.QueryAsync<A11ySummaryGroupRow>(
            """
            SELECT f.severity AS Severity, f.review_type AS ReviewType, r.principle AS Principle, r.wcag_level AS WcagLevel,
                   CAST(ISNULL(r.is_best_practice, 0) AS BIT) AS IsBestPractice,
                   COUNT(*) AS FindingCount, ISNULL(SUM(f.element_count), 0) AS ElementCount
            FROM a11y_findings f
            LEFT JOIN accessibility_rules r ON r.axe_rule_id = f.axe_rule_id
            WHERE f.organization_id = @organizationId AND f.website_id = @websiteId AND f.crawl_job_id = @crawlJobId
            GROUP BY f.severity, f.review_type, r.principle, r.wcag_level, r.is_best_practice
            """,
            new { organizationId, websiteId, crawlJobId }, ct);

    public Task<IReadOnlyList<A11yTopRuleRow>> GetTopRulesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int take,
        CancellationToken ct = default) =>
        _db.QueryAsync<A11yTopRuleRow>(
            """
            SELECT TOP (@take) f.platform_rule_code AS PlatformRuleCode, MAX(r.title) AS Title,
                   COUNT(*) AS FindingCount, ISNULL(SUM(f.element_count), 0) AS ElementCount
            FROM a11y_findings f
            LEFT JOIN accessibility_rules r ON r.axe_rule_id = f.axe_rule_id
            WHERE f.organization_id = @organizationId AND f.website_id = @websiteId AND f.crawl_job_id = @crawlJobId
              AND f.review_type = 'Automated'
            GROUP BY f.platform_rule_code
            ORDER BY COUNT(*) DESC, f.platform_rule_code
            """,
            new { organizationId, websiteId, crawlJobId, take }, ct);

    public async Task<A11yFindingRow?> UpdateStatusAsync(Guid organizationId, Guid websiteId, Guid findingId,
        FindingStatus status, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<A11yFindingRow>(
            $"""
             UPDATE a11y_findings
             SET status = @status, regressed_at = NULL, resolution_id = NULL, updated_at = SYSDATETIMEOFFSET()
             OUTPUT {OutputColumns}
             WHERE id = @findingId AND organization_id = @organizationId AND website_id = @websiteId;

             {ResolutionSql.ReopenAfterStatusChange}
             """,
            new { findingId, organizationId, websiteId, status = (int)status }, ct);

        return rows.FirstOrDefault();
    }
}
