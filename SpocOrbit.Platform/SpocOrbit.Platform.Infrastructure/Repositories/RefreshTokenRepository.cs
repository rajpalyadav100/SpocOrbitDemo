using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Entities.Identity;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

public sealed class RefreshTokenRepository : IRefreshTokenRepository
{
    private readonly DapperDataAccess _db;
    public RefreshTokenRepository(DapperDataAccess db) => _db = db;

    public Task AddAsync(RefreshToken token, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            INSERT INTO refresh_tokens (id, user_id, token_hash, expires_at, created_ip)
            VALUES (@Id, @UserId, @TokenHash, @ExpiresAt, @CreatedIp)
            """,
            new { token.Id, token.UserId, token.TokenHash, token.ExpiresAt, token.CreatedIp }, ct);

    public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<RefreshToken>(
            """
            SELECT id, user_id, token_hash, expires_at, revoked_at, replaced_by, created_ip, created_at
            FROM refresh_tokens WHERE token_hash = @tokenHash
            """,
            new { tokenHash }, ct);

    public Task RevokeAsync(Guid id, Guid? replacedBy, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "UPDATE refresh_tokens SET revoked_at = SYSDATETIMEOFFSET(), replaced_by = @replacedBy WHERE id = @id AND revoked_at IS NULL",
            new { id, replacedBy }, ct);

    public Task RevokeAllForUserAsync(Guid userId, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "UPDATE refresh_tokens SET revoked_at = SYSDATETIMEOFFSET() WHERE user_id = @userId AND revoked_at IS NULL",
            new { userId }, ct);
}
