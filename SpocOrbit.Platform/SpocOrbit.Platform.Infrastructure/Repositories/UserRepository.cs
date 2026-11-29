using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Entities.Identity;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly DapperDataAccess _db;
    public UserRepository(DapperDataAccess db) => _db = db;

    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<User>(
            "SELECT id, email, normalized_email, password_hash, display_name, status, email_verified_at, created_at, updated_at FROM users WHERE id = @id",
            new { id }, ct);

    public Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<User>(
            "SELECT id, email, normalized_email, password_hash, display_name, status, email_verified_at, created_at, updated_at FROM users WHERE normalized_email = @normalizedEmail",
            new { normalizedEmail }, ct);

    public Task AddAsync(User user, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            INSERT INTO users (id, email, normalized_email, password_hash, display_name, status)
            VALUES (@Id, @Email, @NormalizedEmail, @PasswordHash, @DisplayName, @Status)
            """,
            new
            {
                user.Id,
                user.Email,
                user.NormalizedEmail,
                PasswordHash = string.IsNullOrEmpty(user.PasswordHash) ? null : user.PasswordHash,
                user.DisplayName,
                Status = (int)user.Status
            }, ct);

    public Task UpdatePasswordAsync(Guid userId, string passwordHash, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "UPDATE users SET password_hash = @passwordHash, updated_at = SYSDATETIMEOFFSET() WHERE id = @userId",
            new { userId, passwordHash }, ct);

    public async Task<IReadOnlyList<string>> GetRolesAsync(Guid userId, Guid organizationId, CancellationToken ct = default)
    {
        var roles = await _db.QueryAsync<int>(
            "SELECT role FROM organization_users WHERE user_id = @userId AND organization_id = @organizationId",
            new { userId, organizationId }, ct);
        return roles.Select(r => ((OrganizationRole)r).ToString()).ToList();
    }

    /// <inheritdoc />
    public async Task<bool> MarkEmailVerifiedAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE users SET status = @active, email_verified_at = @now, updated_at = SYSDATETIMEOFFSET()
            WHERE id = @userId AND status = @pending
            """,
            new { userId, now, active = (int)UserStatus.Active, pending = (int)UserStatus.PendingVerification }, ct).ConfigureAwait(false) > 0;

    public async Task<Guid> GetPrimaryOrganizationIdAsync(Guid userId, CancellationToken ct = default)
    {
        var id = await _db.QuerySingleOrDefaultAsync<Guid?>(
            "SELECT TOP (1) organization_id FROM organization_users WHERE user_id = @userId ORDER BY role DESC, created_at ASC",
            new { userId }, ct);
        return id ?? Guid.Empty;
    }
}
