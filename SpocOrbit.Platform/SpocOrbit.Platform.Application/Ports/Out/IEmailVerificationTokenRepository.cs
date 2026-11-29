using SpocOrbit.Platform.Domain.Entities.Identity;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>AUTH-002: persistence for hashed, single-use email verification tokens.</summary>
public interface IEmailVerificationTokenRepository
{
    Task AddAsync(EmailVerificationToken token, CancellationToken ct = default);
    Task<EmailVerificationToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default);

    /// <summary>AUTH-002: marks every still-active verification token of the user as used (only the newest link works).</summary>
    Task InvalidateActiveForUserAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>AUTH-002: number of verification tokens issued to the user at or after <paramref name="since"/> (cooldown and rolling window).</summary>
    Task<int> CountCreatedSinceAsync(Guid userId, DateTimeOffset since, CancellationToken ct = default);

    /// <summary>AUTH-002: in one transaction, consumes the token only if it is still unused and unexpired, moves the user from
    /// PendingVerification to Active with <c>email_verified_at = now</c>, and invalidates the user's other tokens. Returns false
    /// (and changes nothing) when the token could not be consumed or the user is no longer pending, e.g. a concurrent request won.</summary>
    Task<bool> ConsumeAndVerifyAsync(Guid tokenId, Guid userId, DateTimeOffset now, CancellationToken ct = default);
}
