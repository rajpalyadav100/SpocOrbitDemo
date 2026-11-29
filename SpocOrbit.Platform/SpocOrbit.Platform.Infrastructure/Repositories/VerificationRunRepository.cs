using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Verification;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;
using Microsoft.Data.SqlClient;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>BE-FIX-002: <c>verification_runs</c> (request log and work queue) and the atomic "finish a run" statement.
/// <c>verification_runs</c> has an AFTER UPDATE trigger (final runs are immutable), so no statement here uses a bare
/// OUTPUT clause on it — claims and expiries use OUTPUT ... INTO a table variable instead.</summary>
public sealed class VerificationRunRepository : IVerificationRunRepository
{
    private const int UniqueViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    private const string Columns =
        """
        id AS Id, organization_id AS OrganizationId, website_id AS WebsiteId, source AS Source, finding_id AS FindingId,
        fingerprint AS Fingerprint, rule_code AS RuleCode, strategy AS Strategy, rule_version AS RuleVersion, url AS Url,
        status AS Status, phase AS Phase, outcome AS Outcome, reason AS Reason, message AS Message,
        requested_by_user_id AS RequestedByUserId, idempotency_key AS IdempotencyKey, attempt AS Attempt,
        max_attempts AS MaxAttempts, locked_until AS LockedUntil, before_snapshot AS BeforeSnapshot,
        after_snapshot AS AfterSnapshot, cache_hint AS CacheHint, created_at AS CreatedAt, started_at AS StartedAt,
        completed_at AS CompletedAt, expires_at AS ExpiresAt
        """;

    private readonly DapperDataAccess _db;
    public VerificationRunRepository(DapperDataAccess db) => _db = db;

    public async Task<VerificationRunRow?> GetByIdAsync(Guid organizationId, Guid runId, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<VerificationRunRow>(
            $"SELECT {Columns} FROM verification_runs WHERE id = @runId AND organization_id = @organizationId",
            new { runId, organizationId }, ct);
        return rows.FirstOrDefault();
    }

    public async Task<VerificationRunRow?> GetByIdempotencyKeyAsync(Guid organizationId, Guid userId, string key, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<VerificationRunRow>(
            $"""
             SELECT {Columns} FROM verification_runs
             WHERE organization_id = @organizationId AND requested_by_user_id = @userId AND idempotency_key = @key
             """,
            new { organizationId, userId, key }, ct);
        return rows.FirstOrDefault();
    }

    public async Task<VerificationRunRow?> GetActiveAsync(Guid organizationId, Guid websiteId, string fingerprint, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<VerificationRunRow>(
            $"""
             SELECT {Columns} FROM verification_runs
             WHERE organization_id = @organizationId AND website_id = @websiteId AND fingerprint = @fingerprint
               AND status IN (N'Queued', N'Running')
             """,
            new { organizationId, websiteId, fingerprint }, ct);
        return rows.FirstOrDefault();
    }

    public async Task<VerificationRunRow?> TryCreateAsync(NewVerificationRun run, CancellationToken ct = default)
    {
        var id = Guid.NewGuid();
        var auditDetails = $"{{\"runId\":\"{id}\",\"strategy\":\"{run.Strategy}\",\"ruleVersion\":\"{run.RuleVersion}\"}}";
        try
        {
            await _db.ExecuteAsync(
                """
                SET XACT_ABORT ON;
                BEGIN TRAN;

                INSERT INTO verification_runs
                    (id, organization_id, website_id, source, finding_id, fingerprint, rule_code, strategy, rule_version, url,
                     requested_by_user_id, idempotency_key, max_attempts, before_snapshot, expires_at)
                VALUES
                    (@id, @organizationId, @websiteId, @source, @findingId, @fingerprint, @ruleCode, @strategy, @ruleVersion, @url,
                     @requestedByUserId, @idempotencyKey, @maxAttempts, @beforeSnapshot, @expiresAt);

                INSERT INTO fix_audit_events
                    (id, organization_id, website_id, fingerprint, finding_id, recommendation_id, action, actor_user_id, details)
                VALUES
                    (NEWID(), @organizationId, @websiteId, @fingerprint, @findingId, NULL, N'VerificationRequested',
                     @requestedByUserId, @auditDetails);

                COMMIT;
                """,
                new
                {
                    id, run.OrganizationId, run.WebsiteId, run.Source, run.FindingId, run.Fingerprint, run.RuleCode, run.Strategy,
                    run.RuleVersion, run.Url, run.RequestedByUserId, idempotencyKey = run.IdempotencyKey, run.MaxAttempts,
                    beforeSnapshot = run.BeforeSnapshotJson, run.ExpiresAt, auditDetails
                }, ct);
        }
        catch (SqlException ex) when (ex.Number is UniqueViolation or UniqueConstraintViolation)
        {
            return null; // another request created the active run or used this key first
        }

        return await GetByIdAsync(run.OrganizationId, id, ct);
    }

    public async Task<(IReadOnlyList<VerificationRunRow> Items, long TotalCount)> ListForProblemAsync(Guid organizationId,
        Guid websiteId, string fingerprint, PageRequest page, CancellationToken ct = default)
    {
        var args = new { organizationId, websiteId, fingerprint, offset = page.Offset, pageSize = page.PageSize };

        var total = await _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT COUNT(*) FROM verification_runs
            WHERE organization_id = @organizationId AND website_id = @websiteId AND fingerprint = @fingerprint
            """, args, ct);

        var items = await _db.QueryAsync<VerificationRunRow>(
            $"""
             SELECT {Columns} FROM verification_runs
             WHERE organization_id = @organizationId AND website_id = @websiteId AND fingerprint = @fingerprint
             ORDER BY created_at DESC, id
             OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
             """, args, ct);

        return (items, total);
    }

    public Task<int> CountRequestsAsync(Guid organizationId, Guid? websiteId, DateTimeOffset since, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT COUNT(*) FROM verification_runs
            WHERE organization_id = @organizationId AND (@websiteId IS NULL OR website_id = @websiteId) AND created_at >= @since
            """,
            new { organizationId, websiteId, since }, ct);

    // ---------------- worker side ----------------

    public Task<int> ExpireOverdueAsync(DateTimeOffset now, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<int>(
            """
            SET XACT_ABORT ON;
            BEGIN TRAN;

            DECLARE @expired TABLE (id UNIQUEIDENTIFIER, organization_id UNIQUEIDENTIFIER, website_id UNIQUEIDENTIFIER,
                                    fingerprint NVARCHAR(128), finding_id UNIQUEIDENTIFIER, requested_by UNIQUEIDENTIFIER);

            UPDATE verification_runs
            SET status = N'Expired', phase = N'Completed', outcome = N'Inconclusive', reason = N'TIMEOUT',
                message = N'The verification did not finish in time.', locked_until = NULL, completed_at = @now
            OUTPUT inserted.id, inserted.organization_id, inserted.website_id, inserted.fingerprint, inserted.finding_id,
                   inserted.requested_by_user_id
            INTO @expired
            WHERE status IN (N'Queued', N'Running')
              AND (expires_at < @now OR (status = N'Running' AND locked_until < @now AND attempt >= max_attempts));

            INSERT INTO fix_audit_events
                (id, organization_id, website_id, fingerprint, finding_id, recommendation_id, action, actor_user_id, details)
            SELECT NEWID(), organization_id, website_id, fingerprint, finding_id, NULL, N'VerificationInconclusive', requested_by,
                   N'{"reason":"TIMEOUT","expired":true}'
            FROM @expired;

            DECLARE @count INT = (SELECT COUNT(*) FROM @expired);
            COMMIT;
            SELECT @count;
            """,
            new { now }, ct);

    public async Task<VerificationRunRow?> ClaimNextAsync(DateTimeOffset now, TimeSpan lease, CancellationToken ct = default)
    {
        // UPDLOCK + READPAST lets several workers claim distinct runs without blocking each other.
        var rows = await _db.QueryAsync<VerificationRunRow>(
            $"""
             DECLARE @claimed TABLE (id UNIQUEIDENTIFIER);

             WITH next_run AS (
                 SELECT TOP (1) *
                 FROM verification_runs WITH (UPDLOCK, READPAST, ROWLOCK)
                 WHERE (status = N'Queued' AND (locked_until IS NULL OR locked_until < @now))
                    OR (status = N'Running' AND locked_until < @now AND attempt < max_attempts)
                 ORDER BY created_at
             )
             UPDATE next_run
             SET status = N'Running', phase = N'FetchingPage', attempt = attempt + 1, locked_until = @leaseUntil,
                 started_at = COALESCE(started_at, @now)
             OUTPUT inserted.id INTO @claimed;

             SELECT {Columns} FROM verification_runs WHERE id IN (SELECT id FROM @claimed);
             """,
            new { now, leaseUntil = now.Add(lease) }, ct);

        return rows.FirstOrDefault();
    }

    public async Task<bool> UpdatePhaseAsync(Guid runId, int attempt, string phase, TimeSpan lease, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE verification_runs SET phase = @phase, locked_until = @leaseUntil
            WHERE id = @runId AND status = N'Running' AND attempt = @attempt
            """,
            new { runId, attempt, phase, leaseUntil = now.Add(lease) }, ct) > 0;

    public async Task<bool> RequeueAsync(Guid runId, int attempt, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE verification_runs
            SET status = N'Queued', phase = N'Queued', locked_until = DATEADD(SECOND, 5, SYSDATETIMEOFFSET())
            WHERE id = @runId AND status = N'Running' AND attempt = @attempt AND attempt < max_attempts
            """,
            new { runId, attempt }, ct) > 0;

    public async Task<ResolutionEffect> CompleteAsync(RunCompletion c, CancellationToken ct = default)
    {
        var auditDetails = $"{{\"runId\":\"{c.RunId}\",\"outcome\":\"{c.Outcome}\",\"reason\":{(c.Reason is null ? "null" : $"\"{c.Reason}\"")}}}";
        var message = c.Message is { Length: > 500 } ? c.Message[..500] : c.Message;

        // One transaction: run -> Completed, resolution row, finding status, review mark and audit all happen or none do.
        // The guarded first UPDATE makes a second completion of the same attempt (or of a final run) a no-op.
        var effect = await _db.QuerySingleOrDefaultAsync<int>(
            """
            SET XACT_ABORT ON;
            BEGIN TRAN;

            UPDATE verification_runs
            SET status = N'Completed', phase = N'Completed', outcome = @outcome, reason = @reason, message = @message,
                after_snapshot = @afterSnapshot, cache_hint = @cacheHint, locked_until = NULL, completed_at = SYSDATETIMEOFFSET()
            WHERE id = @runId AND organization_id = @organizationId AND status = N'Running' AND attempt = @attempt;

            IF @@ROWCOUNT = 0
            BEGIN
                ROLLBACK;
                SELECT 0;
                RETURN;
            END

            DECLARE @websiteId UNIQUEIDENTIFIER, @source NVARCHAR(20), @findingId UNIQUEIDENTIFIER, @fingerprint NVARCHAR(128),
                    @ruleCode NVARCHAR(100), @actor UNIQUEIDENTIFIER;
            SELECT @websiteId = website_id, @source = source, @findingId = finding_id, @fingerprint = fingerprint,
                   @ruleCode = rule_code, @actor = requested_by_user_id
            FROM verification_runs WHERE id = @runId;

            DECLARE @effect INT = 1;   -- 1 = no change to the problem, 2 = resolved, 3 = reopened
            DECLARE @changed INT = 0;

            INSERT INTO fix_audit_events
                (id, organization_id, website_id, fingerprint, finding_id, recommendation_id, action, actor_user_id, details)
            VALUES
                (NEWID(), @organizationId, @websiteId, @fingerprint, @findingId, NULL,
                 CASE @outcome WHEN N'Passed' THEN N'VerificationPassed' WHEN N'Failed' THEN N'VerificationFailed'
                               ELSE N'VerificationInconclusive' END,
                 @actor, @auditDetails);

            IF @outcome = N'Passed'
            BEGIN
                DECLARE @resolutionId UNIQUEIDENTIFIER =
                    (SELECT id FROM problem_resolutions WHERE website_id = @websiteId AND fingerprint = @fingerprint AND state = N'Active');
                IF @resolutionId IS NULL
                BEGIN
                    SET @resolutionId = NEWID();
                    INSERT INTO problem_resolutions
                        (id, organization_id, website_id, source, finding_id, fingerprint, rule_code, verification_run_id, resolved_by_user_id)
                    VALUES
                        (@resolutionId, @organizationId, @websiteId, @source, @findingId, @fingerprint, @ruleCode, @runId, @actor);
                END

                IF @source = N'Seo'
                    UPDATE seo_findings
                    SET status = 1, resolution_id = @resolutionId, regressed_at = NULL, updated_at = SYSDATETIMEOFFSET()
                    WHERE id = @findingId AND organization_id = @organizationId AND website_id = @websiteId
                      AND NOT (status = 1 AND resolution_id = @resolutionId);
                ELSE
                    UPDATE a11y_findings
                    SET status = 1, resolution_id = @resolutionId, regressed_at = NULL, updated_at = SYSDATETIMEOFFSET()
                    WHERE id = @findingId AND organization_id = @organizationId AND website_id = @websiteId
                      AND NOT (status = 1 AND resolution_id = @resolutionId);
                SET @changed = @@ROWCOUNT;

                IF @changed > 0
                BEGIN
                    SET @effect = 2;
                    INSERT INTO fix_audit_events
                        (id, organization_id, website_id, fingerprint, finding_id, recommendation_id, action, actor_user_id, details)
                    VALUES (NEWID(), @organizationId, @websiteId, @fingerprint, @findingId, NULL, N'ProblemResolved', @actor, @auditDetails);

                    -- a verified fix needs no more human review
                    UPDATE fix_review_marks
                    SET state = N'Cleared', cleared_by_user_id = @actor, cleared_at = SYSDATETIMEOFFSET(), updated_at = SYSDATETIMEOFFSET()
                    WHERE organization_id = @organizationId AND website_id = @websiteId AND fingerprint = @fingerprint
                      AND state = N'MarkedForReview';
                    IF @@ROWCOUNT > 0
                        INSERT INTO fix_audit_events
                            (id, organization_id, website_id, fingerprint, finding_id, recommendation_id, action, actor_user_id, details)
                        VALUES (NEWID(), @organizationId, @websiteId, @fingerprint, @findingId, NULL, N'ReviewCleared', @actor,
                                N'{"reason":"Verified"}');
                END
            END
            ELSE IF @outcome = N'Failed'
            BEGIN
                -- a problem that was Resolved and now fails its re-check is reopened
                IF @source = N'Seo'
                    UPDATE seo_findings
                    SET status = 0, resolution_id = NULL, regressed_at = SYSDATETIMEOFFSET(), updated_at = SYSDATETIMEOFFSET()
                    WHERE id = @findingId AND organization_id = @organizationId AND website_id = @websiteId AND status = 1;
                ELSE
                    UPDATE a11y_findings
                    SET status = 0, resolution_id = NULL, regressed_at = SYSDATETIMEOFFSET(), updated_at = SYSDATETIMEOFFSET()
                    WHERE id = @findingId AND organization_id = @organizationId AND website_id = @websiteId AND status = 1;
                SET @changed = @@ROWCOUNT;

                IF @changed > 0
                BEGIN
                    SET @effect = 3;
                    UPDATE problem_resolutions
                    SET state = N'Reopened', reopened_at = SYSDATETIMEOFFSET(), reopen_reason = N'VerificationFailed'
                    WHERE website_id = @websiteId AND fingerprint = @fingerprint AND state = N'Active';
                    INSERT INTO fix_audit_events
                        (id, organization_id, website_id, fingerprint, finding_id, recommendation_id, action, actor_user_id, details)
                    VALUES (NEWID(), @organizationId, @websiteId, @fingerprint, @findingId, NULL, N'ProblemReopened', @actor, @auditDetails);
                END
            END

            COMMIT;
            SELECT @effect;
            """,
            new { c.OrganizationId, c.RunId, c.Attempt, c.Outcome, c.Reason, message, afterSnapshot = c.AfterSnapshotJson, c.CacheHint, auditDetails }, ct);

        return effect switch
        {
            2 => ResolutionEffect.Resolved,
            3 => ResolutionEffect.Reopened,
            1 => ResolutionEffect.None,
            _ => ResolutionEffect.NotApplied
        };
    }
}
