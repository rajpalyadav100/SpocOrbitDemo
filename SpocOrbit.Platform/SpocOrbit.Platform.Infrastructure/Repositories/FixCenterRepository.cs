using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>BE-FIX-001: recommendations cache, review marks, append-only audit and Fix Center aggregates (Dapper, T-SQL).
/// Every query filters by organization_id; a cross-tenant lookup simply finds nothing.</summary>
public sealed class FixCenterRepository : IFixCenterRepository
{
    private readonly DapperDataAccess _db;
    public FixCenterRepository(DapperDataAccess db) => _db = db;

    // ---------------- Recommendations ----------------

    private const string RecommendationColumns =
        """
        id AS Id, website_id AS WebsiteId, source AS Source, finding_id AS FindingId, rule_code AS RuleCode,
        fix_kind AS FixKind, confidence AS Confidence, requires_manual_review AS RequiresManualReview,
        guidance AS Guidance, code_before AS CodeBefore, code_after AS CodeAfter, generated_by AS GeneratedBy,
        status AS Status, generated_at AS GeneratedAt, updated_at AS UpdatedAt,
        fingerprint AS Fingerprint, category AS Category, template_key AS TemplateKey, template_version AS TemplateVersion,
        evidence_hash AS EvidenceHash, fix_type AS FixType, confidence_score AS ConfidenceScore, confidence_band AS ConfidenceBand,
        confidence_factors AS ConfidenceFactors, review_requirement AS ReviewRequirement, review_reasons AS ReviewReasons,
        impact AS Impact, steps AS Steps, code_examples AS CodeExamples, before_after_metadata AS BeforeAfterMetadata,
        references_json AS ReferencesJson, other_elements AS OtherElements
        """;

    public async Task<FixRecommendationRow?> GetByKeyAsync(Guid organizationId, Guid websiteId, string fingerprint,
        string templateKey, int templateVersion, string evidenceHash, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<FixRecommendationRow>(
            $"""
             SELECT {RecommendationColumns}
             FROM fix_recommendations
             WHERE organization_id = @organizationId AND website_id = @websiteId AND fingerprint = @fingerprint
               AND template_key = @templateKey AND template_version = @templateVersion AND evidence_hash = @evidenceHash
             """,
            new { organizationId, websiteId, fingerprint, templateKey, templateVersion, evidenceHash }, ct);

        return rows.FirstOrDefault();
    }

    public async Task<FixRecommendationRow> AddRecommendationAsync(Guid organizationId, NewFixRecommendation r, CancellationToken ct = default)
    {
        // The unique cache-key index makes a concurrent duplicate insert impossible; this guard keeps it from erroring.
        await _db.ExecuteAsync(
            """
            IF NOT EXISTS (SELECT 1 FROM fix_recommendations
                           WHERE website_id = @websiteId AND fingerprint = @fingerprint AND template_key = @templateKey
                             AND template_version = @templateVersion AND evidence_hash = @evidenceHash)
            INSERT INTO fix_recommendations
                (id, organization_id, website_id, source, finding_id, rule_code, fix_kind, confidence, requires_manual_review,
                 guidance, code_before, code_after, generated_by, status,
                 fingerprint, category, template_key, template_version, evidence_hash, fix_type, confidence_score, confidence_band,
                 confidence_factors, review_requirement, review_reasons, impact, steps, code_examples, before_after_metadata,
                 references_json, other_elements)
            VALUES
                (@id, @organizationId, @websiteId, @source, @findingId, @ruleCode, @fixKind, @confidence, @requiresManualReview,
                 @guidance, @codeBefore, @codeAfter, N'system', 0,
                 @fingerprint, @category, @templateKey, @templateVersion, @evidenceHash, @fixType, @confidenceScore, @confidenceBand,
                 @confidenceFactors, @reviewRequirement, @reviewReasons, @impact, @steps, @codeExamples, @beforeAfterMetadata,
                 @referencesJson, @otherElements)
            """,
            new
            {
                id = Guid.NewGuid(), organizationId, websiteId = r.WebsiteId, source = r.Source, findingId = r.FindingId,
                ruleCode = r.RuleCode, fixKind = r.LegacyFixKind, confidence = r.LegacyConfidence,
                requiresManualReview = r.RequiresManualReview, guidance = r.Guidance, codeBefore = r.CodeBefore,
                codeAfter = r.CodeAfter, fingerprint = r.Fingerprint, category = r.Category, templateKey = r.TemplateKey,
                templateVersion = r.TemplateVersion, evidenceHash = r.EvidenceHash, fixType = r.FixType,
                confidenceScore = r.ConfidenceScore, confidenceBand = r.ConfidenceBand,
                confidenceFactors = r.ConfidenceFactorsJson, reviewRequirement = r.ReviewRequirement,
                reviewReasons = r.ReviewReasonsJson, impact = r.Impact, steps = r.StepsJson, codeExamples = r.CodeExamplesJson,
                beforeAfterMetadata = r.BeforeAfterMetadataJson, referencesJson = r.ReferencesJson, otherElements = r.OtherElementsJson
            }, ct);

        return (await GetByKeyAsync(organizationId, r.WebsiteId, r.Fingerprint, r.TemplateKey, r.TemplateVersion, r.EvidenceHash, ct))!;
    }

    // ---------------- Review marks ----------------

    private const string MarkSelect =
        """
        SELECT m.id AS Id, m.organization_id AS OrganizationId, m.website_id AS WebsiteId, m.fingerprint AS Fingerprint,
               m.rule_code AS RuleCode, m.state AS State, m.note AS Note,
               m.assignee_user_id AS AssigneeUserId, COALESCE(au.display_name, au.email) AS AssigneeName,
               m.marked_by_user_id AS MarkedByUserId, COALESCE(mu.display_name, mu.email) AS MarkedByName,
               m.marked_at AS MarkedAt, m.cleared_by_user_id AS ClearedByUserId, COALESCE(cu.display_name, cu.email) AS ClearedByName,
               m.cleared_at AS ClearedAt, m.row_version AS RowVersion
        FROM fix_review_marks m
        JOIN users mu ON mu.id = m.marked_by_user_id
        LEFT JOIN users au ON au.id = m.assignee_user_id
        LEFT JOIN users cu ON cu.id = m.cleared_by_user_id
        """;

    public async Task<ReviewMarkRow?> GetActiveMarkAsync(Guid organizationId, Guid websiteId, string fingerprint, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<ReviewMarkRow>(
            $"""
             {MarkSelect}
             WHERE m.organization_id = @organizationId AND m.website_id = @websiteId AND m.fingerprint = @fingerprint
               AND m.state = N'MarkedForReview'
             """,
            new { organizationId, websiteId, fingerprint }, ct);

        return rows.FirstOrDefault();
    }

    public async Task<ReviewMarkRow?> GetMarkByIdAsync(Guid organizationId, Guid markId, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<ReviewMarkRow>(
            $"{MarkSelect} WHERE m.organization_id = @organizationId AND m.id = @markId",
            new { organizationId, markId }, ct);

        return rows.FirstOrDefault();
    }

    public async Task<ReviewMarkRow> AddMarkAsync(Guid organizationId, Guid websiteId, string fingerprint, string ruleCode,
        string? note, Guid? assigneeUserId, Guid markedByUserId, CancellationToken ct = default)
    {
        await _db.ExecuteAsync(
            """
            IF NOT EXISTS (SELECT 1 FROM fix_review_marks WHERE website_id = @websiteId AND fingerprint = @fingerprint AND state = N'MarkedForReview')
            INSERT INTO fix_review_marks (id, organization_id, website_id, fingerprint, rule_code, note, assignee_user_id, marked_by_user_id)
            VALUES (@id, @organizationId, @websiteId, @fingerprint, @ruleCode, @note, @assigneeUserId, @markedByUserId)
            """,
            new { id = Guid.NewGuid(), organizationId, websiteId, fingerprint, ruleCode, note, assigneeUserId, markedByUserId }, ct);

        return (await GetActiveMarkAsync(organizationId, websiteId, fingerprint, ct))!;
    }

    public Task<int> UpdateMarkAsync(Guid organizationId, Guid markId, byte[] expectedVersion, string? note, Guid? assigneeUserId,
        CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE fix_review_marks
            SET note = @note, assignee_user_id = @assigneeUserId, updated_at = SYSDATETIMEOFFSET()
            WHERE id = @markId AND organization_id = @organizationId AND state = N'MarkedForReview' AND row_version = @expectedVersion
            """,
            new { organizationId, markId, expectedVersion, note, assigneeUserId }, ct);

    public Task<int> ClearMarkAsync(Guid organizationId, Guid markId, byte[] expectedVersion, Guid clearedByUserId,
        CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE fix_review_marks
            SET state = N'Cleared', cleared_by_user_id = @clearedByUserId, cleared_at = SYSDATETIMEOFFSET(),
                updated_at = SYSDATETIMEOFFSET()
            WHERE id = @markId AND organization_id = @organizationId AND state = N'MarkedForReview' AND row_version = @expectedVersion
            """,
            new { organizationId, markId, expectedVersion, clearedByUserId }, ct);

    public async Task<(IReadOnlyList<ReviewMarkListRow> Items, long TotalCount)> ListMarksAsync(Guid organizationId, Guid? websiteId,
        Guid? assigneeUserId, string? state, PageRequest page, CancellationToken ct = default)
    {
        var args = new { organizationId, websiteId, assigneeUserId, state, offset = page.Offset, pageSize = page.PageSize };

        var total = await _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT COUNT(*) FROM fix_review_marks m
            WHERE m.organization_id = @organizationId AND (@websiteId IS NULL OR m.website_id = @websiteId)
              AND (@assigneeUserId IS NULL OR m.assignee_user_id = @assigneeUserId) AND (@state IS NULL OR m.state = @state)
            """, args, ct);

        var items = await _db.QueryAsync<ReviewMarkListRow>(
            """
            SELECT m.id AS MarkId, COALESCE(sf.id, af.id) AS FindingId,
                   CASE WHEN sf.id IS NOT NULL THEN N'Seo' ELSE N'Accessibility' END AS Source,
                   m.website_id AS WebsiteId, w.name AS WebsiteName, m.rule_code AS RuleCode,
                   COALESCE(sf.url, af.url) AS Url, COALESCE(sf.severity, af.severity, 0) AS Severity,
                   m.state AS State, m.note AS Note,
                   m.marked_by_user_id AS MarkedByUserId, COALESCE(mu.display_name, mu.email) AS MarkedByName,
                   m.assignee_user_id AS AssigneeUserId, COALESCE(au.display_name, au.email) AS AssigneeName,
                   m.marked_at AS MarkedAt
            FROM fix_review_marks m
            JOIN websites w ON w.id = m.website_id
            JOIN users mu ON mu.id = m.marked_by_user_id
            LEFT JOIN users au ON au.id = m.assignee_user_id
            LEFT JOIN seo_findings sf ON sf.website_id = m.website_id AND sf.fingerprint = m.fingerprint
            LEFT JOIN a11y_findings af ON af.website_id = m.website_id AND af.fingerprint = m.fingerprint
            WHERE m.organization_id = @organizationId AND (@websiteId IS NULL OR m.website_id = @websiteId)
              AND (@assigneeUserId IS NULL OR m.assignee_user_id = @assigneeUserId) AND (@state IS NULL OR m.state = @state)
            ORDER BY m.marked_at DESC, m.id
            OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
            """, args, ct);

        return (items, total);
    }

    // ---------------- Audit ----------------

    public async Task<bool> AddAuditEventAsync(NewFixAuditEvent e, CancellationToken ct = default)
    {
        var rows = await _db.ExecuteAsync(
            """
            IF @dedupeKey IS NULL OR NOT EXISTS (SELECT 1 FROM fix_audit_events WHERE dedupe_key = @dedupeKey)
            INSERT INTO fix_audit_events
                (id, organization_id, website_id, fingerprint, finding_id, recommendation_id, action, actor_user_id, details,
                 correlation_id, dedupe_key)
            VALUES
                (@id, @organizationId, @websiteId, @fingerprint, @findingId, @recommendationId, @action, @actorUserId, @details,
                 @correlationId, @dedupeKey)
            """,
            new
            {
                id = Guid.NewGuid(), e.OrganizationId, e.WebsiteId, e.Fingerprint, e.FindingId, e.RecommendationId, e.Action,
                e.ActorUserId, details = e.DetailsJson, e.CorrelationId, e.DedupeKey
            }, ct);

        return rows > 0;
    }

    public async Task<(IReadOnlyList<FixAuditEventRow> Items, long TotalCount)> ListAuditEventsAsync(Guid organizationId,
        Guid websiteId, string fingerprint, PageRequest page, CancellationToken ct = default)
    {
        var args = new { organizationId, websiteId, fingerprint, offset = page.Offset, pageSize = page.PageSize };

        var total = await _db.QuerySingleOrDefaultAsync<int>(
            "SELECT COUNT(*) FROM fix_audit_events WHERE organization_id = @organizationId AND website_id = @websiteId AND fingerprint = @fingerprint",
            args, ct);

        var items = await _db.QueryAsync<FixAuditEventRow>(
            """
            SELECT e.id AS Id, e.action AS Action, e.actor_user_id AS ActorUserId, COALESCE(u.display_name, u.email) AS ActorName,
                   e.details AS Details, e.occurred_at AS OccurredAt
            FROM fix_audit_events e
            LEFT JOIN users u ON u.id = e.actor_user_id
            WHERE e.organization_id = @organizationId AND e.website_id = @websiteId AND e.fingerprint = @fingerprint
            ORDER BY e.occurred_at DESC, e.id
            OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
            """, args, ct);

        return (items, total);
    }

    // ---------------- Fix Center aggregates ----------------

    // Current problems of non-archived websites, with the fingerprint needed to join review marks. Mirrors the
    // "current set" rule of the Problem Dashboard (classified-current, or not classified yet), minus Resolved.
    // GAP-05: superseded (duplicate) SEO rule codes are excluded, so each check forms one group under its owner code.
    private static readonly string CurrentProblemsCte =
        $"""
        WITH problems AS (
            SELECT N'Seo' AS source, sf.id, sf.website_id, w.name AS website_name, sf.rule_code, sf.severity, sf.url,
                   sf.change_status, sf.fingerprint, CAST(1 AS INT) AS occurrences
            FROM seo_findings sf JOIN websites w ON w.id = sf.website_id
            WHERE sf.organization_id = @organizationId AND (sf.is_current = 1 OR sf.change_status IS NULL) AND w.status <> 2
              AND {SeoRuleOwnershipSql.NotSuperseded("sf.rule_code")}
            UNION ALL
            SELECT N'Accessibility', af.id, af.website_id, w.name, af.platform_rule_code, af.severity, af.url,
                   af.change_status, af.fingerprint, ISNULL(af.element_count, 1)
            FROM a11y_findings af JOIN websites w ON w.id = af.website_id
            WHERE af.organization_id = @organizationId AND (af.is_current = 1 OR af.change_status IS NULL) AND w.status <> 2
        )
        """;

    public Task<IReadOnlyList<FixGroupRow>> ListGroupsAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default) =>
        _db.QueryAsync<FixGroupRow>(
            $"""
             {CurrentProblemsCte}
             SELECT p.rule_code AS RuleCode, MIN(p.source) AS Source, MAX(p.severity) AS HighestSeverity,
                    COUNT(*) AS ProblemCount, SUM(p.occurrences) AS AffectedElements, COUNT(DISTINCT p.website_id) AS WebsiteCount,
                    SUM(CASE WHEN m.id IS NOT NULL THEN 1 ELSE 0 END) AS MarkedForReviewCount
             FROM problems p
             LEFT JOIN fix_review_marks m
                    ON m.website_id = p.website_id AND m.fingerprint = p.fingerprint AND m.state = N'MarkedForReview'
             WHERE (@websiteId IS NULL OR p.website_id = @websiteId)
               AND (p.change_status IS NULL OR p.change_status <> N'Resolved')
             GROUP BY p.rule_code
             """,
            new { organizationId, websiteId }, ct);

    public async Task<(IReadOnlyList<FixGroupProblemRow> Items, long TotalCount)> ListGroupProblemsAsync(Guid organizationId,
        string ruleCode, Guid? websiteId, PageRequest page, CancellationToken ct = default)
    {
        var args = new { organizationId, ruleCode, websiteId, offset = page.Offset, pageSize = page.PageSize };

        var total = await _db.QuerySingleOrDefaultAsync<int>(
            $"""
             {CurrentProblemsCte}
             SELECT COUNT(*) FROM problems p
             WHERE p.rule_code = @ruleCode AND (@websiteId IS NULL OR p.website_id = @websiteId)
               AND (p.change_status IS NULL OR p.change_status <> N'Resolved')
             """, args, ct);

        var items = await _db.QueryAsync<FixGroupProblemRow>(
            $"""
             {CurrentProblemsCte}
             SELECT p.id AS FindingId, p.source AS Source, p.website_id AS WebsiteId, p.website_name AS WebsiteName, p.url AS Url,
                    p.severity AS Severity, p.change_status AS ChangeStatus, p.occurrences AS Occurrences,
                    CAST(CASE WHEN m.id IS NULL THEN 0 ELSE 1 END AS BIT) AS MarkedForReview
             FROM problems p
             LEFT JOIN fix_review_marks m
                    ON m.website_id = p.website_id AND m.fingerprint = p.fingerprint AND m.state = N'MarkedForReview'
             WHERE p.rule_code = @ruleCode AND (@websiteId IS NULL OR p.website_id = @websiteId)
               AND (p.change_status IS NULL OR p.change_status <> N'Resolved')
             ORDER BY p.severity DESC, p.url, p.id
             OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
             """, args, ct);

        return (items, total);
    }

    public async Task<FixMarkCountsRow> GetMarkCountsAsync(Guid organizationId, Guid? websiteId, Guid userId, CancellationToken ct = default)
    {
        var row = await _db.QuerySingleOrDefaultAsync<FixMarkCountsRow>(
            """
            SELECT COUNT(*) AS MarkedForReview,
                   ISNULL(SUM(CASE WHEN m.assignee_user_id = @userId THEN 1 ELSE 0 END), 0) AS AssignedToMe
            FROM fix_review_marks m
            WHERE m.organization_id = @organizationId AND m.state = N'MarkedForReview'
              AND (@websiteId IS NULL OR m.website_id = @websiteId)
            """,
            new { organizationId, websiteId, userId }, ct);

        return row ?? new FixMarkCountsRow();
    }
}
