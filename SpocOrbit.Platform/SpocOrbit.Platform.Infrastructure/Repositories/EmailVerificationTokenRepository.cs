using Dapper;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Entities.Identity;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>AUTH-002: Dapper adapter for <c>email_verification_tokens</c> (V081). Mirrors <see cref="PasswordResetTokenRepository"/>.</summary>
public sealed class EmailVerificationTokenRepository : IEmailVerificationTokenRepository
{
    private readonly DapperDataAccess _db;
    private readonly IDbConnectionFactory _connections;

    public EmailVerificationTokenRepository(DapperDataAccess db, IDbConnectionFactory connections)
    {
        _db = db;
        _connections = connections;
    }

    // AUTH-002: created_at is written from the application clock so the cooldown/window counts compare like with like.
    public Task AddAsync(EmailVerificationToken token, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "INSERT INTO email_verification_tokens (id, user_id, token_hash, expires_at, created_at) VALUES (@Id, @UserId, @TokenHash, @ExpiresAt, @CreatedAt)",
            new { token.Id, token.UserId, token.TokenHash, token.ExpiresAt, token.CreatedAt }, ct);

    public Task<EmailVerificationToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<EmailVerificationToken>(
            "SELECT id, user_id, token_hash, expires_at, used_at, created_at FROM email_verification_tokens WHERE token_hash = @tokenHash",
            new { tokenHash }, ct);

    /// <inheritdoc />
    public Task InvalidateActiveForUserAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "UPDATE email_verification_tokens SET used_at = @now WHERE user_id = @userId AND used_at IS NULL",
            new { userId, now }, ct);

    /// <inheritdoc />
    public Task<int> CountCreatedSinceAsync(Guid userId, DateTimeOffset since, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<int>(
            "SELECT COUNT(*) FROM email_verification_tokens WHERE user_id = @userId AND created_at >= @since",
            new { userId, since }, ct);

    /// <inheritdoc />
    public async Task<bool> ConsumeAndVerifyAsync(Guid tokenId, Guid userId, DateTimeOffset now, CancellationToken ct = default)
    {
        await using var conn = await _connections.CreateOpenConnectionAsync(ct).ConfigureAwait(false);
        await using var tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        try
        {
            // AUTH-002: the conditional update is the single-use guard. A concurrent request blocks on the row lock and then
            // re-evaluates used_at IS NULL, so only one caller ever gets a row back.
            var consumed = await conn.ExecuteAsync(new CommandDefinition(
                """
                UPDATE email_verification_tokens SET used_at = @now
                WHERE id = @tokenId AND user_id = @userId AND used_at IS NULL AND expires_at > @now
                """,
                new { tokenId, userId, now }, tx, cancellationToken: ct)).ConfigureAwait(false);

            if (consumed == 0)
            {
                await tx.RollbackAsync(ct).ConfigureAwait(false);
                return false;
            }

            // Only PendingVerification -> Active; a suspended/disabled or already-verified account is left untouched.
            var verified = await conn.ExecuteAsync(new CommandDefinition(
                """
                UPDATE users SET status = @active, email_verified_at = @now, updated_at = SYSDATETIMEOFFSET()
                WHERE id = @userId AND status = @pending
                """,
                new { userId, now, active = (int)UserStatus.Active, pending = (int)UserStatus.PendingVerification }, tx, cancellationToken: ct)).ConfigureAwait(false);

            if (verified == 0)
            {
                await tx.RollbackAsync(ct).ConfigureAwait(false);
                return false;
            }

            await conn.ExecuteAsync(new CommandDefinition(
                "UPDATE email_verification_tokens SET used_at = @now WHERE user_id = @userId AND used_at IS NULL",
                new { userId, now }, tx, cancellationToken: ct)).ConfigureAwait(false);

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
