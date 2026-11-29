using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

public sealed class WebsiteVerificationRepository : IWebsiteVerificationRepository
{
    private readonly DapperDataAccess _db;
    public WebsiteVerificationRepository(DapperDataAccess db) => _db = db;

    public Task<WebsiteVerificationRow?> GetAsync(Guid websiteId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<WebsiteVerificationRow>(
            """
            SELECT website_id AS WebsiteId, organization_id AS OrganizationId, method AS Method,
                   token_hash AS TokenHash, status AS Status, attempts AS Attempts,
                   expires_at AS ExpiresAt, verified_at AS VerifiedAt
            FROM website_verifications WHERE website_id = @websiteId
            """, new { websiteId }, ct);

    public Task UpsertAsync(Guid websiteId, Guid organizationId, int method, string tokenHash, int status, DateTimeOffset expiresAt, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            MERGE website_verifications WITH (HOLDLOCK) AS t
            USING (SELECT @websiteId AS website_id) AS s
                ON t.website_id = s.website_id
            WHEN MATCHED THEN
                UPDATE SET organization_id = @organizationId,
                    method = @method,
                    token_hash = @tokenHash,
                    status = @status,
                    attempts = 0,
                    expires_at = @expiresAt,
                    verified_at = NULL,
                    last_attempt_at = NULL,
                    updated_at = SYSDATETIMEOFFSET()
            WHEN NOT MATCHED THEN
                INSERT (website_id, organization_id, method, token_hash, status, attempts, expires_at)
                VALUES (@websiteId, @organizationId, @method, @tokenHash, @status, 0, @expiresAt);
            """,
            new { websiteId, organizationId, method, tokenHash, status, expiresAt }, ct);

    public Task SetStatusAsync(Guid websiteId, int status, DateTimeOffset? verifiedAt, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE website_verifications
            SET status = @status, verified_at = @verifiedAt, updated_at = SYSDATETIMEOFFSET()
            WHERE website_id = @websiteId
            """,
            new { websiteId, status, verifiedAt }, ct);

    public Task IncrementAttemptAsync(Guid websiteId, DateTimeOffset attemptedAt, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE website_verifications
            SET attempts = attempts + 1, last_attempt_at = @attemptedAt, updated_at = SYSDATETIMEOFFSET()
            WHERE website_id = @websiteId
            """,
            new { websiteId, attemptedAt }, ct);

    public Task AddAuditAsync(Guid websiteId, Guid organizationId, int outcome, string? detail, Guid? actorUserId, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            INSERT INTO website_verification_attempts (id, website_id, organization_id, outcome, detail, actor_user_id)
            VALUES (@id, @websiteId, @organizationId, @outcome, @detail, @actorUserId)
            """,
            new { id = Guid.NewGuid(), websiteId, organizationId, outcome, detail, actorUserId }, ct);
}
