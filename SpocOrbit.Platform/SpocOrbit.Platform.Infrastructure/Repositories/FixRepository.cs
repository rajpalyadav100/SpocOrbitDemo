using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>DG-FIX-001 v1 access: lookups of the stored recommendation by finding or id, the legacy review status and the
/// legacy audit log. Generation, review marks and the new audit live in <see cref="FixCenterRepository"/>.</summary>
public sealed class FixRepository : IFixRepository
{
    private readonly DapperDataAccess _db;
    public FixRepository(DapperDataAccess db) => _db = db;

    private const string SelectColumns =
        """
        id AS Id, website_id AS WebsiteId, source AS Source, finding_id AS FindingId, rule_code AS RuleCode,
        fix_kind AS FixKind, confidence AS Confidence, requires_manual_review AS RequiresManualReview,
        guidance AS Guidance, code_before AS CodeBefore, code_after AS CodeAfter, generated_by AS GeneratedBy,
        status AS Status, generated_at AS GeneratedAt, updated_at AS UpdatedAt
        """;

    // T-SQL OUTPUT needs the inserted. prefix on every column (UPDATE ... OUTPUT replaces RETURNING).
    private const string OutputColumns =
        """
        inserted.id AS Id, inserted.website_id AS WebsiteId, inserted.source AS Source, inserted.finding_id AS FindingId,
        inserted.rule_code AS RuleCode, inserted.fix_kind AS FixKind, inserted.confidence AS Confidence,
        inserted.requires_manual_review AS RequiresManualReview, inserted.guidance AS Guidance,
        inserted.code_before AS CodeBefore, inserted.code_after AS CodeAfter, inserted.generated_by AS GeneratedBy,
        inserted.status AS Status, inserted.generated_at AS GeneratedAt, inserted.updated_at AS UpdatedAt
        """;

    public async Task<FixRecommendationRow?> GetAsync(Guid organizationId, Guid websiteId, string source, Guid findingId,
        CancellationToken ct = default)
    {
        // Several rows can exist for one finding (a new template version or changed evidence adds one); the latest wins.
        var rows = await _db.QueryAsync<FixRecommendationRow>(
            $"""
             SELECT TOP (1) {SelectColumns}
             FROM fix_recommendations
             WHERE organization_id = @organizationId AND website_id = @websiteId AND source = @source AND finding_id = @findingId
             ORDER BY generated_at DESC
             """,
            new { organizationId, websiteId, source, findingId }, ct);

        return rows.FirstOrDefault();
    }

    public async Task<FixRecommendationRow?> GetByIdAsync(Guid organizationId, Guid fixId, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<FixRecommendationRow>(
            $"""
             SELECT {SelectColumns}
             FROM fix_recommendations
             WHERE id = @fixId AND organization_id = @organizationId
             """,
            new { fixId, organizationId }, ct);

        return rows.FirstOrDefault();
    }

    public async Task<FixRecommendationRow?> UpdateStatusAsync(Guid organizationId, Guid fixId, FixReviewStatus status,
        CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<FixRecommendationRow>(
            $"""
             UPDATE fix_recommendations
             SET status = @status, updated_at = SYSDATETIMEOFFSET()
             OUTPUT {OutputColumns}
             WHERE id = @fixId AND organization_id = @organizationId
             """,
            new { fixId, organizationId, status = (int)status }, ct);

        return rows.FirstOrDefault();
    }

    public Task RecordAuditAsync(Guid organizationId, Guid? userId, Guid fixId, FixAuditAction action,
        string? metadata, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            INSERT INTO fix_audit_log (id, organization_id, user_id, fix_id, action, metadata)
            VALUES (@id, @organizationId, @userId, @fixId, @action, @metadata)
            """,
            new { id = Guid.NewGuid(), organizationId, userId, fixId, action = (int)action, metadata }, ct);
}
