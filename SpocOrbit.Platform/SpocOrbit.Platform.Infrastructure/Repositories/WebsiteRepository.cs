using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Entities.Websites;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

public sealed class WebsiteRepository : IWebsiteRepository
{
    private readonly DapperDataAccess _db;
    public WebsiteRepository(DapperDataAccess db) => _db = db;

    private const string Cols =
        "id AS Id, organization_id AS OrganizationId, name AS Name, url AS Url, status AS Status, " +
        "verification_status AS VerificationStatus, render_mode AS RenderMode, created_at AS CreatedAt, updated_at AS UpdatedAt";

    public Task AddAsync(Website website, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            INSERT INTO websites (id, organization_id, name, url, status, verification_status)
            VALUES (@Id, @OrganizationId, @Name, @Url, @Status, @VerificationStatus)
            """,
            new
            {
                website.Id,
                website.OrganizationId,
                website.Name,
                website.Url,
                Status = (int)website.Status,
                VerificationStatus = (int)website.VerificationStatus
            }, ct);

    public Task<IReadOnlyList<WebsiteRow>> ListAsync(Guid organizationId, bool includeArchived, CancellationToken ct = default) =>
        _db.QueryAsync<WebsiteRow>(
            $"""
             SELECT {Cols} FROM websites
             WHERE organization_id = @organizationId
               AND (@includeArchived = 1 OR status <> 2)
             ORDER BY created_at DESC
             """,
            new { organizationId, includeArchived }, ct);

    public Task<WebsiteRow?> GetAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<WebsiteRow>(
            $"SELECT {Cols} FROM websites WHERE organization_id = @organizationId AND id = @websiteId",
            new { organizationId, websiteId }, ct);

    public async Task<bool> UrlExistsAsync(Guid organizationId, string url, Guid? excludeWebsiteId, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT COUNT(*) FROM websites
            WHERE organization_id = @organizationId
              AND url_key = HASHBYTES('SHA2_256', LOWER(@url))
              AND (@excludeWebsiteId IS NULL OR id <> @excludeWebsiteId)
            """,
            new { organizationId, url, excludeWebsiteId }, ct) > 0;

    public Task UpdateAsync(Guid organizationId, Guid websiteId, string name, string url, int status, int verificationStatus, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE websites
            SET name = @name, url = @url, status = @status, verification_status = @verificationStatus, updated_at = SYSDATETIMEOFFSET()
            WHERE organization_id = @organizationId AND id = @websiteId
            """,
            new { organizationId, websiteId, name, url, status, verificationStatus }, ct);

    public Task UpdateVerificationStatusAsync(Guid organizationId, Guid websiteId, int verificationStatus, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE websites SET verification_status = @verificationStatus, updated_at = SYSDATETIMEOFFSET()
            WHERE organization_id = @organizationId AND id = @websiteId
            """,
            new { organizationId, websiteId, verificationStatus }, ct);

    public Task UpdateRenderModeAsync(Guid organizationId, Guid websiteId, int renderMode, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE websites SET render_mode = @renderMode, updated_at = SYSDATETIMEOFFSET()
            WHERE organization_id = @organizationId AND id = @websiteId
            """,
            new { organizationId, websiteId, renderMode }, ct);

    public async Task<int> CountActiveAsync(Guid organizationId, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<int>(
            "SELECT COUNT(*) FROM websites WHERE organization_id = @organizationId AND status <> 2",
            new { organizationId }, ct);

    public Task DeleteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "DELETE FROM websites WHERE organization_id = @organizationId AND id = @websiteId",
            new { organizationId, websiteId }, ct);
}
