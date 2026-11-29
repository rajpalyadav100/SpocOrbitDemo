using Microsoft.Data.SqlClient;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// BE-ON-015: Dapper access for CMS connections (cms_connections). Metadata only: the table has no secret column, only an opaque credential reference.
/// Every statement filters organization_id; SQL text is constant and all values are parameters.
/// </summary>
public sealed class CmsConnectionRepository : ICmsConnectionRepository
{
    private readonly DapperDataAccess _db;
    public CmsConnectionRepository(DapperDataAccess db) => _db = db;

    private const string Columns =
        """
        id AS Id, organization_id AS OrganizationId, website_id AS WebsiteId, provider AS Provider, name AS Name, site_identifier AS SiteIdentifier,
        credential_ref AS CredentialRef, status AS Status, last_tested_at AS LastTestedAt, last_successful_at AS LastSuccessfulAt,
        last_test_message AS LastTestMessage, created_by AS CreatedBy, created_at AS CreatedAt, updated_at AS UpdatedAt
        """;

    public async Task<bool> TryInsertAsync(CmsConnectionRow row, CancellationToken ct = default)
    {
        try
        {
            await _db.ExecuteAsync(
                """
                INSERT INTO cms_connections (id, organization_id, website_id, provider, name, site_identifier, credential_ref, status, created_by, created_at, updated_at)
                VALUES (@Id, @OrganizationId, @WebsiteId, @Provider, @Name, @SiteIdentifier, @CredentialRef, @Status, @CreatedBy, @CreatedAt, @UpdatedAt)
                """, row, ct);
            return true;
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return false; // the name is already used for the website
        }
    }

    public async Task<CmsConnectionRow?> GetAsync(Guid organizationId, Guid connectionId, CancellationToken ct = default) =>
        (await _db.QueryAsync<CmsConnectionRow>($"SELECT {Columns} FROM cms_connections WHERE id = @connectionId AND organization_id = @organizationId",
            new { organizationId, connectionId }, ct)).FirstOrDefault();

    public async Task<IReadOnlyList<CmsConnectionRow>> ListAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default) =>
        await _db.QueryAsync<CmsConnectionRow>(
            $"SELECT {Columns} FROM cms_connections WHERE organization_id = @organizationId AND (@websiteId IS NULL OR website_id = @websiteId) ORDER BY created_at",
            new { organizationId, websiteId }, ct);

    public async Task<bool> TryUpdateMetadataAsync(Guid organizationId, Guid connectionId, string name, string siteIdentifier, DateTimeOffset now, CancellationToken ct = default)
    {
        try
        {
            await _db.ExecuteAsync(
                """
                UPDATE cms_connections SET name = @name, site_identifier = @siteIdentifier, status = N'Pending', updated_at = @now
                WHERE id = @connectionId AND organization_id = @organizationId
                """, new { organizationId, connectionId, name, siteIdentifier, now }, ct);
            return true;
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return false;
        }
    }

    public async Task SetTestResultAsync(Guid organizationId, Guid connectionId, string status, string? message, bool success, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE cms_connections
            SET status = @status, last_tested_at = @now, last_test_message = @message,
                last_successful_at = CASE WHEN @success = 1 THEN @now ELSE last_successful_at END, updated_at = @now
            WHERE id = @connectionId AND organization_id = @organizationId
            """, new { organizationId, connectionId, status, message, success, now }, ct);

    public async Task SetStatusAsync(Guid organizationId, Guid connectionId, string status, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync("UPDATE cms_connections SET status = @status, updated_at = @now WHERE id = @connectionId AND organization_id = @organizationId",
            new { organizationId, connectionId, status, now }, ct);
}

/// <summary>
/// BE-ON-015: Dapper access for CMS change applications (cms_change_applications). Every statement filters organization_id (the worker claim is the only
/// cross-tenant statement, and it returns whole rows that carry their organization). Status changes are compare-and-set on the expected current status,
/// so concurrent requests and workers can never publish the same change twice. The claim uses UPDLOCK, READPAST with a lease like the report worker.
/// </summary>
public sealed class CmsChangeRepository : ICmsChangeRepository
{
    private readonly DapperDataAccess _db;
    public CmsChangeRepository(DapperDataAccess db) => _db = db;

    private const string Columns =
        """
        id AS Id, organization_id AS OrganizationId, website_id AS WebsiteId, recommendation_id AS RecommendationId, connection_id AS ConnectionId,
        approval_id AS ApprovalId, resource_id AS ResourceId, page_url AS PageUrl, change_type AS ChangeType, before_value AS BeforeValue,
        proposed_value AS ProposedValue, approved_value AS ApprovedValue, change_hash AS ChangeHash, status AS Status, requested_by AS RequestedBy,
        approved_by AS ApprovedBy, approved_at AS ApprovedAt, preview_expires_at AS PreviewExpiresAt, applied_at AS AppliedAt, cms_response AS CmsResponse,
        failure_details AS FailureDetails, error_kind AS ErrorKind, idempotency_key AS IdempotencyKey, attempt_count AS AttemptCount,
        lease_expires_at AS LeaseExpiresAt, rollback_requested_at AS RollbackRequestedAt, rollback_requested_by AS RollbackRequestedBy,
        rollback_current_value AS RollbackCurrentValue, rollback_response AS RollbackResponse, rolled_back_at AS RolledBackAt,
        created_at AS CreatedAt, updated_at AS UpdatedAt
        """;

    public async Task<CmsChangeRow?> GetAsync(Guid organizationId, Guid changeId, CancellationToken ct = default) =>
        (await _db.QueryAsync<CmsChangeRow>($"SELECT {Columns} FROM cms_change_applications WHERE id = @changeId AND organization_id = @organizationId",
            new { organizationId, changeId }, ct)).FirstOrDefault();

    public async Task<CmsChangeRow?> FindOpenAsync(Guid organizationId, Guid recommendationId, string changeType, Guid connectionId, CancellationToken ct = default) =>
        (await _db.QueryAsync<CmsChangeRow>(
            $"""
            SELECT TOP (1) {Columns} FROM cms_change_applications
            WHERE organization_id = @organizationId AND recommendation_id = @recommendationId AND change_type = @changeType AND connection_id = @connectionId
              AND status IN (N'Draft', N'PendingApproval', N'Approved', N'ConflictDetected', N'Queued', N'Processing', N'RollbackPending')
            """, new { organizationId, recommendationId, changeType, connectionId }, ct)).FirstOrDefault();

    public async Task<bool> TryInsertAsync(CmsChangeRow r, CancellationToken ct = default)
    {
        try
        {
            await _db.ExecuteAsync(
                """
                INSERT INTO cms_change_applications (id, organization_id, website_id, recommendation_id, connection_id, resource_id, page_url, change_type, before_value,
                                                     proposed_value, change_hash, status, requested_by, preview_expires_at, created_at, updated_at)
                VALUES (@Id, @OrganizationId, @WebsiteId, @RecommendationId, @ConnectionId, @ResourceId, @PageUrl, @ChangeType, @BeforeValue,
                        @ProposedValue, @ChangeHash, @Status, @RequestedBy, @PreviewExpiresAt, @CreatedAt, @UpdatedAt)
                """, r, ct);
            return true;
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return false; // an open change for this recommendation, field and connection already exists
        }
    }

    public async Task<bool> RefreshPreviewAsync(CmsChangeRow r, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE cms_change_applications
            SET resource_id = @ResourceId, page_url = @PageUrl, before_value = @BeforeValue, proposed_value = @ProposedValue, change_hash = @ChangeHash,
                approved_value = NULL, approval_id = NULL, approved_by = NULL, approved_at = NULL, failure_details = NULL, error_kind = NULL,
                status = N'PendingApproval', requested_by = @RequestedBy, preview_expires_at = @PreviewExpiresAt, updated_at = @UpdatedAt
            WHERE id = @Id AND organization_id = @OrganizationId AND status IN (N'Draft', N'PendingApproval', N'Approved', N'ConflictDetected')
            """, r, ct) > 0;

    public async Task<bool> TryApproveAsync(Guid organizationId, Guid changeId, string expectedHash, Guid approvalId, string approvedValue, Guid approvedBy, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE cms_change_applications
            SET status = N'Approved', approval_id = @approvalId, approved_value = @approvedValue, approved_by = @approvedBy, approved_at = @now, updated_at = @now
            WHERE id = @changeId AND organization_id = @organizationId AND status = N'PendingApproval' AND change_hash = @expectedHash
            """, new { organizationId, changeId, expectedHash, approvalId, approvedValue, approvedBy, now }, ct) > 0;

    public async Task<bool> TryQueueAsync(Guid organizationId, Guid changeId, Guid approvalId, string? idempotencyKey, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE cms_change_applications
            SET status = N'Queued', idempotency_key = @idempotencyKey, attempt_count = 0, failure_details = NULL, error_kind = NULL, updated_at = @now
            WHERE id = @changeId AND organization_id = @organizationId AND status = N'Approved' AND approval_id = @approvalId
            """, new { organizationId, changeId, approvalId, idempotencyKey, now }, ct) > 0;

    public async Task<bool> TryRequeueFailedAsync(Guid organizationId, Guid changeId, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE cms_change_applications
            SET status = N'Queued', attempt_count = 0, failure_details = NULL, error_kind = NULL, updated_at = @now
            WHERE id = @changeId AND organization_id = @organizationId AND status = N'Failed' AND approved_value IS NOT NULL
            """, new { organizationId, changeId, now }, ct) > 0;

    public async Task<CmsChangeRow?> TryClaimNextAsync(DateTimeOffset now, TimeSpan lease, int maxAttempts, CancellationToken ct = default)
    {
        var claimedId = await _db.QuerySingleOrDefaultAsync<Guid?>(
            """
            UPDATE cms_change_applications
            SET status = N'Processing', lease_expires_at = @leaseUntil, attempt_count = attempt_count + 1, updated_at = @now
            OUTPUT inserted.id
            WHERE id = (
                SELECT TOP (1) id FROM cms_change_applications WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE status = N'Queued'
                   OR (status = N'Processing' AND lease_expires_at < @now AND attempt_count < @maxAttempts)
                ORDER BY updated_at, id)
            """, new { now, leaseUntil = now + lease, maxAttempts }, ct);
        if (claimedId is not { } id) return null;

        return (await _db.QueryAsync<CmsChangeRow>($"SELECT {Columns} FROM cms_change_applications WHERE id = @id", new { id }, ct)).FirstOrDefault();
    }

    public async Task<bool> CompleteAsync(Guid changeId, string fromStatus, string toStatus, DateTimeOffset? appliedAt, string? cmsResponse, string? failure, string? errorKind, bool clearApproval, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE cms_change_applications
            SET status = @toStatus, applied_at = COALESCE(@appliedAt, applied_at), cms_response = COALESCE(@cmsResponse, cms_response),
                failure_details = @failure, error_kind = @errorKind, lease_expires_at = NULL,
                approved_value = CASE WHEN @clearApproval = 1 THEN NULL ELSE approved_value END,
                approval_id = CASE WHEN @clearApproval = 1 THEN NULL ELSE approval_id END,
                updated_at = @now
            WHERE id = @changeId AND status = @fromStatus
            """, new { changeId, fromStatus, toStatus, appliedAt, cmsResponse, failure, errorKind, clearApproval, now }, ct) > 0;

    public async Task<bool> MarkConflictAsync(Guid organizationId, Guid changeId, string fromStatus, string? failure, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE cms_change_applications
            SET status = N'ConflictDetected', failure_details = @failure, approved_value = NULL, approval_id = NULL, updated_at = @now
            WHERE id = @changeId AND organization_id = @organizationId AND status = @fromStatus
            """, new { organizationId, changeId, fromStatus, failure, now }, ct) > 0;

    public async Task<bool> TryBeginRollbackAsync(Guid organizationId, Guid changeId, Guid requestedBy, string currentValue, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE cms_change_applications
            SET status = N'RollbackPending', rollback_requested_at = @now, rollback_requested_by = @requestedBy, rollback_current_value = @currentValue, updated_at = @now
            WHERE id = @changeId AND organization_id = @organizationId AND status = N'Applied'
            """, new { organizationId, changeId, requestedBy, currentValue, now }, ct) > 0;

    public async Task<bool> FinishRollbackAsync(Guid organizationId, Guid changeId, string toStatus, string? response, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE cms_change_applications
            SET status = @toStatus, rollback_response = @response,
                rolled_back_at = CASE WHEN @toStatus = N'RolledBack' THEN @now ELSE rolled_back_at END, updated_at = @now
            WHERE id = @changeId AND organization_id = @organizationId AND status = N'RollbackPending'
            """, new { organizationId, changeId, toStatus, response, now }, ct) > 0;

    public async Task<(IReadOnlyList<CmsChangeRow> Items, long Total)> ListAsync(Guid organizationId, CmsChangeFilter filter, CancellationToken ct = default)
    {
        var status = string.IsNullOrWhiteSpace(filter.Status) || filter.Status.Equals("All", StringComparison.OrdinalIgnoreCase) ? null : filter.Status;
        var args = new { organizationId, websiteId = filter.WebsiteId, status, offset = (filter.Page - 1) * filter.PageSize, size = filter.PageSize };

        var total = await _db.QuerySingleOrDefaultAsync<long>(
            "SELECT COUNT_BIG(*) FROM cms_change_applications WHERE organization_id = @organizationId AND website_id = @websiteId AND (@status IS NULL OR status = @status)", args, ct);
        var items = await _db.QueryAsync<CmsChangeRow>(
            $"""
            SELECT {Columns} FROM cms_change_applications
            WHERE organization_id = @organizationId AND website_id = @websiteId AND (@status IS NULL OR status = @status)
            ORDER BY created_at DESC, id OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY
            """, args, ct);
        return (items, total);
    }

    public async Task<IReadOnlyList<CmsChangeRow>> ListByApprovalAsync(Guid organizationId, Guid approvalId, CancellationToken ct = default) =>
        await _db.QueryAsync<CmsChangeRow>(
            $"SELECT {Columns} FROM cms_change_applications WHERE organization_id = @organizationId AND approval_id = @approvalId ORDER BY created_at, id",
            new { organizationId, approvalId }, ct);

    public async Task<IReadOnlyList<CmsChangeRow>> ListByIdempotencyKeyAsync(Guid organizationId, Guid requestedBy, string idempotencyKey, CancellationToken ct = default) =>
        await _db.QueryAsync<CmsChangeRow>(
            $"SELECT {Columns} FROM cms_change_applications WHERE organization_id = @organizationId AND requested_by = @requestedBy AND idempotency_key = @idempotencyKey ORDER BY created_at, id",
            new { organizationId, requestedBy, idempotencyKey }, ct);

    public async Task<int> CountUnfinishedForRecommendationAsync(Guid organizationId, Guid recommendationId, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT COUNT(*) FROM (
                SELECT change_type FROM cms_change_applications
                WHERE organization_id = @organizationId AND recommendation_id = @recommendationId
                GROUP BY change_type
                HAVING SUM(CASE WHEN status = N'Applied' THEN 1 ELSE 0 END) = 0
                   AND SUM(CASE WHEN status IN (N'Cancelled', N'RolledBack') THEN 1 ELSE 0 END) < COUNT(*)
            ) unfinished
            """, new { organizationId, recommendationId }, ct);
}

/// <summary>
/// BE-ON-015: append-only CMS audit trail (cms_audit_events). Intentionally exposes insert and read only: audit rows are immutable.
/// </summary>
public sealed class CmsAuditRepository : ICmsAuditRepository
{
    private readonly DapperDataAccess _db;
    public CmsAuditRepository(DapperDataAccess db) => _db = db;

    public async Task AddAsync(NewCmsAudit e, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            INSERT INTO cms_audit_events (id, organization_id, website_id, connection_id, change_id, recommendation_id, action, before_value, after_value, user_id, result, cms_response, occurred_at)
            VALUES (@Id, @OrganizationId, @WebsiteId, @ConnectionId, @ChangeId, @RecommendationId, @Action, @BeforeValue, @AfterValue, @UserId, @Result, @CmsResponse, @OccurredAt)
            """,
            new { Id = Guid.NewGuid(), e.OrganizationId, e.WebsiteId, e.ConnectionId, e.ChangeId, e.RecommendationId, e.Action, e.BeforeValue, e.AfterValue, e.UserId, e.Result, e.CmsResponse, e.OccurredAt }, ct);

    public async Task<(IReadOnlyList<CmsAuditEntryDto> Items, long Total)> ListAsync(Guid organizationId, Guid websiteId, Guid? changeId, string? action, int page, int pageSize, CancellationToken ct = default)
    {
        var args = new { organizationId, websiteId, changeId, action, offset = (page - 1) * pageSize, size = pageSize };
        const string where = "organization_id = @organizationId AND website_id = @websiteId AND (@changeId IS NULL OR change_id = @changeId) AND (@action IS NULL OR action = @action)";

        var total = await _db.QuerySingleOrDefaultAsync<long>($"SELECT COUNT_BIG(*) FROM cms_audit_events WHERE {where}", args, ct);
        var items = await _db.QueryAsync<CmsAuditEntryDto>(
            $"""
            SELECT id AS Id, website_id AS WebsiteId, connection_id AS ConnectionId, change_id AS ChangeId, recommendation_id AS RecommendationId, action AS Action,
                   before_value AS BeforeValue, after_value AS AfterValue, user_id AS UserId, result AS Result, cms_response AS CmsResponse, occurred_at AS OccurredAt
            FROM cms_audit_events WHERE {where}
            ORDER BY occurred_at DESC, id OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY
            """, args, ct);
        return (items, total);
    }
}
