using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// GAP-18: Dapper access to the unified issue status on <c>seo_issue_lifecycle_state</c> (master copy), its <c>seo_issue_lifecycle_events</c> history and the
/// <c>seo_findings.status</c> mirror. Every statement filters organization and website; all input is a parameter. Writes are set-based and run in one
/// transaction so the two stores never drift.
/// </summary>
public sealed class IssueStatusRepository : IIssueStatusRepository
{
    // Target filters: one finding (lifecycle rows carry the latest finding id of the fingerprint) or every row of a rule code.
    private const string FindingTarget = "((@findingId IS NOT NULL AND f.id = @findingId) OR (@findingId IS NULL AND f.rule_code = @ruleCode))";
    private const string StateTarget = "((@findingId IS NOT NULL AND s.finding_id = @findingId) OR (@findingId IS NULL AND s.rule_code = @ruleCode))";

    private readonly DapperDataAccess _db;
    public IssueStatusRepository(DapperDataAccess db) => _db = db;

    public async Task<IssueStatusTargetCountsRow> GetTargetCountsAsync(Guid organizationId, Guid websiteId, IssueStatusTarget target, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<IssueStatusTargetCountsRow>(
            $"""
             SELECT
                 (SELECT COUNT(*) FROM seo_findings f WHERE f.organization_id = @organizationId AND f.website_id = @websiteId AND f.status = 0 AND {FindingTarget}) AS OpenFindings,
                 (SELECT COUNT(*) FROM seo_findings f WHERE f.organization_id = @organizationId AND f.website_id = @websiteId AND f.status = 1 AND {FindingTarget}) AS ResolvedFindings,
                 (SELECT COUNT(*) FROM seo_findings f WHERE f.organization_id = @organizationId AND f.website_id = @websiteId AND f.status = 2 AND {FindingTarget}) AS IgnoredFindings,
                 (SELECT COUNT(*) FROM seo_issue_lifecycle_state s WHERE s.organization_id = @organizationId AND s.website_id = @websiteId AND {StateTarget}) AS Issues
             """,
            new { organizationId, websiteId, findingId = target.FindingId, ruleCode = target.RuleCode }, ct)
        ?? new IssueStatusTargetCountsRow();

    public async Task<IssueStatusApplyRow> ApplyAsync(Guid organizationId, Guid websiteId, IssueStatusTarget target, string status, int findingStatus, Guid userId,
        DateTimeOffset now, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<IssueStatusApplyRow>(
            $"""
             SET NOCOUNT ON;
             SET XACT_ABORT ON;
             DECLARE @changed TABLE (fingerprint NVARCHAR(128) NOT NULL PRIMARY KEY, previous_review_status NVARCHAR(20) NOT NULL);
             DECLARE @findings INT = 0;
             BEGIN TRY
                 BEGIN TRAN;

                 -- 1. Master copy: only states whose status differs (a repeat is a no-op and records no event).
                 UPDATE s
                 SET s.review_status = @status, s.updated_at = @now
                 OUTPUT inserted.fingerprint, deleted.review_status INTO @changed (fingerprint, previous_review_status)
                 FROM dbo.seo_issue_lifecycle_state s
                 WHERE s.organization_id = @organizationId AND s.website_id = @websiteId AND s.review_status <> @status AND {StateTarget};

                 -- 2. History: one event per changed issue; the lifecycle classification is unchanged and the actor is recorded.
                 INSERT INTO dbo.seo_issue_lifecycle_events
                     (organization_id, website_id, fingerprint, finding_id, rule_code, page_url, previous_classification, new_classification,
                      previous_review_status, new_review_status, first_detected_at, last_detected_at, resolved_at, reappeared_at,
                      crawl_job_id, changed_by, created_at)
                 SELECT s.organization_id, s.website_id, s.fingerprint, s.finding_id, s.rule_code, s.page_url, s.classification, s.classification,
                        c.previous_review_status, s.review_status, s.first_detected_at, s.last_detected_at, s.resolved_at, s.reappeared_at,
                        NULL, @userId, @now
                 FROM @changed c
                 INNER JOIN dbo.seo_issue_lifecycle_state s
                     ON s.organization_id = @organizationId AND s.website_id = @websiteId AND s.fingerprint = c.fingerprint;

                 -- 3. Mirror for the module tabs and reports: open or ignored findings only, so a verified Resolved (1) is never overwritten.
                 UPDATE f
                 SET f.status = @findingStatus, f.regressed_at = NULL, f.updated_at = SYSDATETIMEOFFSET()
                 FROM dbo.seo_findings f
                 WHERE f.organization_id = @organizationId AND f.website_id = @websiteId AND f.status IN (0, 2) AND f.status <> @findingStatus
                   AND {FindingTarget};
                 SET @findings = @@ROWCOUNT;

                 COMMIT;
             END TRY
             BEGIN CATCH
                 IF @@TRANCOUNT > 0 ROLLBACK;
                 THROW;
             END CATCH;

             SELECT @findings AS Findings, (SELECT COUNT(*) FROM @changed) AS Issues;
             """,
            new { organizationId, websiteId, findingId = target.FindingId, ruleCode = target.RuleCode, status, findingStatus, userId, now }, ct)
        ?? new IssueStatusApplyRow();
}
