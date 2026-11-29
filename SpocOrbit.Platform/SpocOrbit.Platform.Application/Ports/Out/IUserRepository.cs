using SpocOrbit.Platform.Domain.Entities.Identity;

namespace SpocOrbit.Platform.Application.Ports.Out;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken ct = default);
    Task AddAsync(User user, CancellationToken ct = default);
    Task UpdatePasswordAsync(Guid userId, string passwordHash, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetRolesAsync(Guid userId, Guid organizationId, CancellationToken ct = default);
    Task<Guid> GetPrimaryOrganizationIdAsync(Guid userId, CancellationToken ct = default);

    /// <summary>AUTH-002: moves a PendingVerification user to Active and stamps <c>email_verified_at</c>. Returns false when the user was not pending
    /// (suspended/disabled accounts are never re-activated).</summary>
    Task<bool> MarkEmailVerifiedAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default);
}
