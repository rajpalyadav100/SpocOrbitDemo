using Dapper;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Entities.Identity;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

public sealed class PasswordResetTokenRepository : IPasswordResetTokenRepository
{
    private readonly DapperDataAccess _db;
    private readonly IDbConnectionFactory _connections;

    public PasswordResetTokenRepository(DapperDataAccess db, IDbConnectionFactory connections)
    {
        _db = db;
        _connections = connections;
    }

    // UTH-001: created_at is written from the application clock so the per-account cooldown compares like with like.
    public Task AddAsync(PasswordResetToken token, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "INSERT INTO password_reset_tokens (id, user_id, token_hash, expires_at, created_at) VALUES (@Id, @UserId, @TokenHash, @ExpiresAt, @CreatedAt)",
            new { token.Id, token.UserId, token.TokenHash, token.ExpiresAt, token.CreatedAt }, ct);

    public Task<PasswordResetToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<PasswordResetToken>(
            "SELECT id, user_id, token_hash, expires_at, used_at, created_at FROM password_reset_tokens WHERE token_hash = @tokenHash",
            new { tokenHash }, ct);

    /// <inheritdoc />
    public Task InvalidateActiveForUserAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "UPDATE password_reset_tokens SET used_at = @now WHERE user_id = @userId AND used_at IS NULL",
            new { userId, now }, ct);

    /// <inheritdoc />
    public Task<int> CountCreatedSinceAsync(Guid userId, DateTimeOffset since, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<int>(
            "SELECT COUNT(*) FROM password_reset_tokens WHERE user_id = @userId AND created_at >= @since",
            new { userId, since }, ct);

    /// <inheritdoc />
    public async Task<bool> ConsumeAndSetPasswordAsync(Guid tokenId, Guid userId, string passwordHash, DateTimeOffset now, CancellationToken ct = default)
    {
        await using var conn = await _connections.CreateOpenConnectionAsync(ct).ConfigureAwait(false);
        await using var tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        try
        {
            // UTH-001: the conditional update is the single-use guard. A concurrent request blocks on the row lock and then
            // re-evaluates used_at IS NULL, so only one caller ever gets a row back.
            var consumed = await conn.ExecuteAsync(new CommandDefinition(
                """
                UPDATE password_reset_tokens SET used_at = @now
                WHERE id = @tokenId AND user_id = @userId AND used_at IS NULL AND expires_at > @now
                """,
                new { tokenId, userId, now }, tx, cancellationToken: ct)).ConfigureAwait(false);

            if (consumed == 0)
            {
                await tx.RollbackAsync(ct).ConfigureAwait(false);
                return false;
            }

            await conn.ExecuteAsync(new CommandDefinition(
                "UPDATE users SET password_hash = @passwordHash, updated_at = SYSDATETIMEOFFSET() WHERE id = @userId",
                new { userId, passwordHash }, tx, cancellationToken: ct)).ConfigureAwait(false);

            await conn.ExecuteAsync(new CommandDefinition(
                "UPDATE password_reset_tokens SET used_at = @now WHERE user_id = @userId AND used_at IS NULL",
                new { userId, now }, tx, cancellationToken: ct)).ConfigureAwait(false);

            await conn.ExecuteAsync(new CommandDefinition(
                "UPDATE refresh_tokens SET revoked_at = SYSDATETIMEOFFSET() WHERE user_id = @userId AND revoked_at IS NULL",
                new { userId }, tx, cancellationToken: ct)).ConfigureAwait(false);

            await tx.CommitAsync(ct).ConfigureAwait(false);
            return true;
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }
}
