using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>GAP-10: Dapper access to <c>seo_audit_issue_run_status</c>. Every statement filters organization and website; all input is a parameter.</summary>
public sealed class AuditIssueRunStatusRepository : IAuditIssueRunStatusRepository
{
    private readonly DapperDataAccess _db;
    public AuditIssueRunStatusRepository(DapperDataAccess db) => _db = db;

    public Task<int> UpsertAsync(Guid organizationId, Guid websiteId, Guid auditId, string module, string ruleCode, string status, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            MERGE seo_audit_issue_run_status WITH (HOLDLOCK) AS t
            USING (SELECT @organizationId AS organization_id, @websiteId AS website_id, @auditId AS audit_id, @module AS module, @ruleCode AS rule_code) AS s
                ON t.organization_id = s.organization_id AND t.audit_id = s.audit_id AND t.module = s.module AND t.rule_code = s.rule_code
            WHEN MATCHED AND t.website_id = @websiteId THEN
                UPDATE SET status = @status, updated_at = SYSDATETIMEOFFSET()
            WHEN NOT MATCHED THEN
                INSERT (organization_id, website_id, audit_id, module, rule_code, status)
                VALUES (@organizationId, @websiteId, @auditId, @module, @ruleCode, @status);
            """, new { organizationId, websiteId, auditId, module, ruleCode, status }, ct);

    public Task<int> DeleteAsync(Guid organizationId, Guid websiteId, Guid auditId, string module, string ruleCode, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            DELETE FROM seo_audit_issue_run_status
            WHERE organization_id = @organizationId AND website_id = @websiteId AND audit_id = @auditId AND module = @module AND rule_code = @ruleCode
            """, new { organizationId, websiteId, auditId, module, ruleCode }, ct);

    public async Task<IReadOnlyList<AuditIssueRunStatusRow>> ListForAuditsAsync(Guid organizationId, Guid websiteId, string module,
        IReadOnlyCollection<Guid> auditIds, CancellationToken ct = default)
    {
        if (auditIds.Count == 0) return Array.Empty<AuditIssueRunStatusRow>();
        return await _db.QueryAsync<AuditIssueRunStatusRow>(
            """
            SELECT audit_id AS AuditId, rule_code AS RuleCode, status AS Status
            FROM seo_audit_issue_run_status
            WHERE organization_id = @organizationId AND website_id = @websiteId AND module = @module AND audit_id IN @auditIds
            """, new { organizationId, websiteId, module, auditIds = auditIds.ToArray() }, ct);
    }
}
