using SpocOrbit.Platform.Domain.Entities.Identity;

namespace SpocOrbit.Platform.Application.Ports.Out;

public interface IPasswordResetTokenRepository
{
    Task AddAsync(PasswordResetToken token, CancellationToken ct = default);
    Task<PasswordResetToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default);

    /// <summary>UTH-001: marks every still-active reset token of the user as used (a newer request supersedes them).</summary>
    Task InvalidateActiveForUserAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>UTH-001: number of reset tokens issued to the user at or after <paramref name="since"/> (per-account cooldown).</summary>
    Task<int> CountCreatedSinceAsync(Guid userId, DateTimeOffset since, CancellationToken ct = default);

    /// <summary>UTH-001: in one transaction, consumes the token only if it is still unused and unexpired, sets the user's password hash,
    /// invalidates the user's other reset tokens and revokes all refresh tokens. Returns false (and changes nothing) when the token
    /// could not be consumed, e.g. a concurrent request already used it.</summary>
    Task<bool> ConsumeAndSetPasswordAsync(Guid tokenId, Guid userId, string passwordHash, DateTimeOffset now, CancellationToken ct = default);
}
