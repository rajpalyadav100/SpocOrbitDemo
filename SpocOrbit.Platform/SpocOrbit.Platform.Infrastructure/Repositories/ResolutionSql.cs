namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>BE-FIX-002: T-SQL shared by the finding repositories. When a finding leaves workflow <c>Resolved</c> (a scan found it
/// again, or a user reopened or ignored it) its resolution row is marked <c>Reopened</c> and a <c>ProblemReopened</c> audit event is
/// written. Idempotent: it only touches Active resolutions that no finding points at any more.</summary>
internal static class ResolutionSql
{
    /// <summary>Statement(s) to run after a finding was upserted. Needs <c>@websiteId</c> and <c>@fingerprint</c>.</summary>
    public const string ReopenAfterScan =
        """
        IF EXISTS (SELECT 1 FROM problem_resolutions WHERE website_id = @websiteId AND fingerprint = @fingerprint AND state = N'Active')
        BEGIN
            DECLARE @reopened TABLE (organization_id UNIQUEIDENTIFIER, finding_id UNIQUEIDENTIFIER);
            UPDATE problem_resolutions
            SET state = N'Reopened', reopened_at = SYSDATETIMEOFFSET(), reopen_reason = N'Regressed'
            OUTPUT inserted.organization_id, inserted.finding_id INTO @reopened
            WHERE website_id = @websiteId AND fingerprint = @fingerprint AND state = N'Active'
              AND NOT EXISTS (SELECT 1 FROM seo_findings f WHERE f.resolution_id = problem_resolutions.id)
              AND NOT EXISTS (SELECT 1 FROM a11y_findings f WHERE f.resolution_id = problem_resolutions.id);
            INSERT INTO fix_audit_events
                (id, organization_id, website_id, fingerprint, finding_id, recommendation_id, action, actor_user_id, details)
            SELECT NEWID(), organization_id, @websiteId, @fingerprint, finding_id, NULL, N'ProblemReopened', NULL, N'{"reason":"Regressed"}'
            FROM @reopened;
        END
        """;

    /// <summary>Same, for a status change by id. Needs <c>@findingId</c> and <c>@organizationId</c>.</summary>
    public const string ReopenAfterStatusChange =
        """
        DECLARE @reopenedByUser TABLE (organization_id UNIQUEIDENTIFIER, website_id UNIQUEIDENTIFIER, fingerprint NVARCHAR(128),
                                       finding_id UNIQUEIDENTIFIER);
        UPDATE problem_resolutions
        SET state = N'Reopened', reopened_at = SYSDATETIMEOFFSET(), reopen_reason = N'StatusChanged'
        OUTPUT inserted.organization_id, inserted.website_id, inserted.fingerprint, inserted.finding_id INTO @reopenedByUser
        WHERE finding_id = @findingId AND organization_id = @organizationId AND state = N'Active'
          AND NOT EXISTS (SELECT 1 FROM seo_findings f WHERE f.resolution_id = problem_resolutions.id)
          AND NOT EXISTS (SELECT 1 FROM a11y_findings f WHERE f.resolution_id = problem_resolutions.id);
        INSERT INTO fix_audit_events
            (id, organization_id, website_id, fingerprint, finding_id, recommendation_id, action, actor_user_id, details)
        SELECT NEWID(), organization_id, website_id, fingerprint, finding_id, NULL, N'ProblemReopened', NULL, N'{"reason":"StatusChanged"}'
        FROM @reopenedByUser;
        """;
}
